# shellcheck shell=bash disable=SC2154
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Last part of vectors.sh, run only when it is given a folder with the embedding model: Ratio with the model, installed, on the
# existing installation that vectors.sh leaves behind (its ratio.env comes from the release before and has no line of the model). It
# follows the upgrade steps of docs/server.md as written, lets the background job compute vectors of invented memories with the real
# model, asks questions that share no keyword with them, prints what the unit uses (lines starting with "MEASURE:") and then only
# observes what a lower memory limit does. It is sourced, not run: it uses the functions and variables of vectors.sh.
#
# Needs: $model_cache (the folder deploy/fetch-embedding-model.sh filled), $work, $host, step, fail, sql, owner, answers, timers_rest.

readonly model_dir=/opt/ratio/models/granite-embedding-97m-multilingual-r2
readonly invoices="The Lighthouse project sends its invoices on the last Friday of every month."
readonly piano="For the Orion move the old piano goes to the music school."

measure() { echo "MEASURE: $*"; }
property() { systemctl show -p "$1" --value ratio; }
megabytes() { if [[ "$1" =~ ^[0-9]+$ ]]; then echo "$(($1 / 1048576)) MB"; else echo "${1:-unknown}"; fi; }
cgroup_file() { echo "/sys/fs/cgroup$(property ControlGroup)/$1"; }
# The unit's property, or the file of its control group where this systemd does not show the property.
of_unit() { # <property> <control group file>
  local value
  value="$(property "$1")"
  [[ "$value" =~ ^[0-9]+$ ]] || value="$(cat "$(cgroup_file "$2")" 2> /dev/null)"
  megabytes "$value"
}
stat_of() { megabytes "$(awk -v key="$1" '$1 == key { print $2 }' "$(cgroup_file memory.stat)" 2> /dev/null)"; }
# Current and peak count the page cache the unit is charged for too: anon is what the process holds itself, file the cache.
used() { # <when>
  measure "$1: MemoryCurrent=$(of_unit MemoryCurrent memory.current) MemoryPeak=$(of_unit MemoryPeak memory.peak) anon=$(stat_of anon) file=$(stat_of file) MemoryMax=$(megabytes "$(property MemoryMax)")"
}
model_vectors() { sql "SELECT count(*) FROM memory_embeddings WHERE model_id LIKE 'granite-embedding-97m-multilingual-r2:%'"; }
remember() { # <keyword> <sentence>
  sql "INSERT INTO memory_items (id, owner_id, kind, text, origin_quote, origin, status, keywords, created_utc, changed_utc, review_utc)
    SELECT gen_random_uuid(), id, 'Project', '$2', '$2', 'OwnerCommand', 'Active', ARRAY['$1'], now(), now(), now() + interval '1 year'
    FROM owner_account" > /dev/null
}

step "g) the embedding model, by the steps of docs/server.md for an existing installation"
! grep -q '^Memory__Embedding__ModelDirectory=' /etc/ratio/ratio.env || fail "not an existing installation: ratio.env names a model"
# The files of the cache are put there first, so that the script finds them with the right sums and downloads nothing again.
mkdir -p "$(dirname "$model_dir")"
cp -r "$model_cache" "$model_dir"
chown -R root:root "$model_dir"
bash /opt/ratio/current/deploy/fetch-embedding-model.sh "$model_dir" || fail "step 1, fetch"
! runuser -u ratio -- test -w "$model_dir/onnx/model.onnx" || fail "the service can write the model"
runuser -u ratio -- test -r "$model_dir/onnx/model.onnx" || fail "the service cannot read the model"
printf '\nMemory__Embedding__ModelDirectory=%s\nORT_DISABLE_TELEMETRY=1\n' "$model_dir" >> /etc/ratio/ratio.env
bash /opt/ratio/current/deploy/server/setup.sh /opt/ratio/current/deploy/app.conf "$host" > "$work/setup-model.log" 2>&1 \
  || { cat "$work/setup-model.log" >&2; fail "step 3, setup"; }
timers_rest ratio
expect "$(systemctl show ratio -p MemoryMax)" "MemoryMax=1610612736" "step 4, the limit of the unit"
# Without an entry the background job has nothing to compute, so the start loads no model.
sql "DELETE FROM memory_items" > /dev/null
systemctl restart ratio
answers
owner model-vectors
sleep 5
expect "$(model_vectors)" 0 "vectors before anything is remembered"
used "1 before the first load of the model"

remember Lighthouse "$invoices"
remember Orion "$piano"
remember Meadow "In the Meadow project the garden gets gravel paths and a lavender hedge."
remember Falcon "The Falcon team meets the supplier of the coffee beans in Bern."
remember Harbour "For Project Harbour the website is written in French and Italian."
owner ask "How do I bake sourdough bread?"
sleep 5
used "2 after the first question (model loaded, $(model_vectors) of 5 vectors computed)"
for _ in $(seq 60); do [[ "$(model_vectors)" == 5 ]] && break; sleep 2; done
expect "$(model_vectors)" 5 "the vectors of the background job"
used "3 after the background job computed the vectors"
owner unrelated "How do I bake sourdough bread?"
owner meaning "When do we bill the customer?" "$invoices"
owner meaning "Where does the musical instrument end up when we relocate?" "$piano"
owner unrelated "Who won the football match yesterday?"
# A question close to the longest the search takes, so that the peak holds a long input too.
owner ask "$(printf 'Please tell me how to bake bread. %.0s' $(seq 58))"
used "4 after questions by meaning"
measure "5 after the idle release: not measured, the ten idle minutes have no way to be shortened from outside"
journalctl -u ratio --no-pager -o cat --since "-3 min" | grep -E "embedding model|meaning search|vector" | tail -10 || true
echo "RESULT: the installed Ratio finds a memory by its meaning with the real model."

# From here on nothing fails the run: what happens when the model does not fit into the unit's limit is only written down.
# A limit set at run time lies above the unit's and is gone with the drop-in; the shipped files stay as they are.
limited() { # <MemoryMax> <MemorySwapMax>
  local since restarts=0 computed=0 kills peak
  systemctl stop ratio
  systemctl set-property --runtime ratio.service "MemoryMax=$1" "MemorySwapMax=$2"
  systemctl reset-failed ratio 2> /dev/null
  sql "DELETE FROM memory_embeddings" > /dev/null
  since="$(date +%s)"
  systemctl start ratio
  for _ in $(seq 45); do
    sleep 2
    restarts="$(property NRestarts)"
    computed="$(model_vectors)"
    if [[ "$restarts" -ge 2 || "$computed" == 5 ]]; then break; fi
  done
  kills="$(journalctl -k --since "@$since" --no-pager -o cat | grep -c 'oom-kill:.*ratio.service')"
  peak="$(of_unit MemoryPeak memory.peak)"
  measure "limit $1 swap $2: vectors=$computed/5 restarts=$restarts kernel_oom_kills=$kills ActiveState=$(property ActiveState) Result=$(property Result) health=$(web /health) MemoryCurrent=$(of_unit MemoryCurrent memory.current) MemoryPeak=$peak swap_used=$(of_unit MemorySwapCurrent memory.swap.current)"
  # Without a kill this tells a model that did not load from one that was still busy.
  journalctl -u ratio --since "@$since" --no-pager -o cat | grep -E 'embedding model|No vector|memory vectors' | head -3 | sed 's/^/MEASURE: Ratio: /'
  if [[ "$kills" != 0 ]]; then
    journalctl -k --since "@$since" --no-pager -o cat | grep -E 'Out of memory|oom-kill:' | head -2 | sed 's/^/MEASURE: kernel: /'
    journalctl -u ratio --since "@$since" --no-pager -o cat | grep -E 'Main process exited|Failed with result|Scheduled restart|OOM' | head -4 | sed 's/^/MEASURE: systemd: /'
    return 1
  fi
}

step "h) observation: the unit with less memory than the model wants"
(
  set +e
  measure "swap of this machine: $(swapon --show=SIZE,USED --noheadings | tr -s ' \n' ' ')"
  limited 1G infinity
  for limit in 1G 768M 640M 512M 448M 384M; do
    limited "$limit" 0 || break
  done
  systemctl stop ratio
  rm -rf /run/systemd/system.control/ratio.service.d
  systemctl daemon-reload
  systemctl reset-failed ratio 2> /dev/null
  systemctl start ratio
  measure "limit of the unit again: $(megabytes "$(property MemoryMax)")"
) || measure "the observation did not finish"
answers
