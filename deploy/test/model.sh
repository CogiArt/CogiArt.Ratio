# shellcheck shell=bash disable=SC2154
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Last part of vectors.sh, run only when it is given a folder with the embedding model: Ratio with the model, installed, on the
# existing installation that vectors.sh leaves behind (its ratio.env comes from the release before and has no line of the model). It
# follows the upgrade steps of docs/server.md as written, lets the background job compute vectors of invented memories with the real
# model, five that are asked for and as many more as an owner can have, asks questions that share no keyword with them, times the two
# searches of a follow-up question, warm and after the idle release (ten minutes of waiting), prints what the unit uses (lines
# starting with "MEASURE:") and then only observes what a lower memory limit does. It is sourced, not run: it uses the functions and
# variables of vectors.sh. The times come from Ratio's own lines in the journal.
#
# Needs: $model_cache (the folder deploy/fetch-embedding-model.sh filled), $work, $host, step, fail, sql, owner, answers, timers_rest.

readonly model_dir=/opt/ratio/models/granite-embedding-97m-multilingual-r2
readonly invoices="The Lighthouse project sends its invoices on the last Friday of every month."
readonly piano="For the Orion move the old piano goes to the music school."
# MemoryLimits.AnchoredMaxActive: the most projects and decisions an owner can have.
readonly stored=500 remembered=5
readonly warm_questions=5
# Longer than EmbeddingModelPins.IdleUnload (ten minutes).
readonly idle_seconds=630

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
for _ in $(seq 60); do [[ "$(model_vectors)" == "$remembered" ]] && break; sleep 2; done
expect "$(model_vectors)" "$remembered" "the vectors of the background job"
used "2 after the background job loaded the model and computed $remembered vectors"

# Up to twenty entries all go along and no question is searched: only a large memory shows the search by meaning.
sql "INSERT INTO memory_items (id, owner_id, kind, text, origin_quote, origin, status, keywords, created_utc, changed_utc, review_utc)
  SELECT gen_random_uuid(), o.id, 'Project', t.text, t.text, 'OwnerCommand', 'Active', ARRAY['Filler' || g], now(), now(), now() + interval '1 year'
  FROM owner_account o, generate_series(1, $((stored - remembered))) g,
  LATERAL (SELECT format('Filler%s: %s of site %s is checked by %s every %s.', g,
    (ARRAY['the fire door', 'the roof gutter', 'the window seal', 'the boundary fence', 'the lift shaft', 'the drain cover', 'the alarm siren'])[1 + g % 7],
    g, (ARRAY['Nora', 'Tomas', 'Ines', 'Pavel', 'Sana', 'Jonas', 'Mira', 'Leon', 'Edda', 'Ruben', 'Alma'])[1 + g % 11],
    (ARRAY['spring', 'summer', 'autumn', 'winter'])[1 + g % 4]) AS text) t" > /dev/null
for _ in $(seq 150); do [[ "$(model_vectors)" == "$stored" ]] && break; sleep 2; done
expect "$(model_vectors)" "$stored" "the vectors of all stored entries"
used "3 after the background job computed the vectors ($stored entries)"

# Ratio's lines about the meaning searches and about loading the model, written since a moment.
ratio_lines() { journalctl -u ratio --since "@$1" --no-pager -o cat | grep -E 'Meaning search|embedding model' || true; }
# What one of the two searches of a run did, from its line; without a line it was not started.
search_of() { # <1|2> <lines>
  local found
  found="$(grep -oE "Meaning search $1(: [0-9]+ ms, [0-9]+ hits| gave no result after [0-9]+ ms \([A-Za-z]+\)), [0-9]+ ms since the first began" <<< "$2" | tail -1 || true)"
  echo "${found:-Meaning search $1 not started}"
}

# A follow-up question is searched twice, and both searches share one limit: the time of the second, counted from the start of the
# first, is what has to stay below it. The model has just been used by the background job.
owner converse "What should I look at this week?"
since="$(date +%s)"
for question in "And who is responsible for it?" "Which of these comes first?" "Is anything overdue there?" \
  "What did we settle about the schedule?" "Can you sum that up for me?"; do
  owner follow "$question"
done
sleep 2
lines="$(ratio_lines "$since")"
sed 's/^ */MEASURE: Ratio: /' <<< "$lines"
# Only a search that answered with hits counts: a busy or missing model answers none.
mapfile -t together < <(sed -n 's/.*Meaning search 2: [0-9]* ms, [1-9][0-9]* hits, \([0-9]*\) ms since the first began.*/\1/p' <<< "$lines")
expect "${#together[@]}" "$warm_questions" "warm questions of which both searches answered"
measure "warm search with $stored stored items: median $(printf '%s\n' "${together[@]}" | sort -n | sed -n "$((warm_questions / 2 + 1))p") ms (both searches together, $warm_questions follow-up questions, limit 2000 ms)"

# What the model finds is checked here and fails the run only at the end, so that the figures below are printed in every case.
# Whether the two meant sentences are among the closest of $stored entries has not been measured: a failure is a finding.
unmet=0
check() { python3 -I "$here/rehearsal_client.py" "$1" "https://$host" "$work/state.json" "${@:2}" || unmet=1; }
check meaning "When do we bill the customer?" "$invoices"
check meaning "Where does the musical instrument end up when we relocate?" "$piano"
check offered "Who won the football match yesterday?"
# A question close to the longest the search takes, so that the peak holds a long input too.
owner ask "$(printf 'Please tell me how to bake bread. %.0s' $(seq 58))"
used "4 after questions by meaning"

# Nothing is embedded while every entry has its vector, so the model is released during this wait.
sleep "$idle_seconds"
used "5 after the idle release"
since="$(date +%s)"
owner follow "And what was the last point again?"
# A search that was given up leaves the load running: it has to end before its line is there.
sleep 15
lines="$(ratio_lines "$since")"
measure "first question after the idle release, $(search_of 1 "$lines")"
measure "first question after the idle release, $(search_of 2 "$lines")"
loaded="$(grep -oE 'embedding model loaded in [0-9]+ ms' <<< "$lines" | tail -1 || true)"
[[ -n "$loaded" ]] || { echo "The model was not released after the idle time." >&2; unmet=1; }
measure "first question after the idle release: ${loaded:-no load line, the model had not been released}; limit of both searches together 2000 ms"
used "after the first question following the idle release, $stored vectors"
journalctl -u ratio --no-pager -o cat --since "@$since" | grep -iE "embedding model|meaning search|vector" | tail -10 || true
[[ "$unmet" != 0 ]] || echo "RESULT: the installed Ratio finds a memory by its meaning with the real model."

# The part below waits for the vectors of the five alone.
sql "DELETE FROM memory_items WHERE text LIKE 'Filler%'" > /dev/null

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
[[ "$unmet" == 0 ]] || fail "the search by meaning did not choose what was expected, see the owner's steps above"
