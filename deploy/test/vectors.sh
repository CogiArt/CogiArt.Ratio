#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Rehearsal of the delivery that gives a server pgvector, on a throwaway Ubuntu machine (CI) with PostgreSQL 19 (postgresql19.sh):
# from the release before, whose app.conf names no extension, to this one; back and forward; backup and restore with vectors, also
# on the machine after everything of Ratio is removed, as on a new server. A second database stands for the other apps of the
# server. Up to there no embedding model and no download of one: the vector the backups carry is made up. The keyword search is
# asked through a run, with the stand-in of together_llm.py as the model that answers. With a folder that holds the embedding model
# model.sh follows: the model on that installation, the search by meaning and what the unit uses.
# It creates users, databases and services and removes them again in part: never run it on a real server.
#
# Usage (as root): vectors.sh <folder with the archive of the release before> <folder with the archive of this release> [<model folder>]

set -euo pipefail

[[ $EUID -eq 0 && "${CI:-}" == true ]] || { echo "Only as root on a CI machine (CI=true)." >&2; exit 1; }
before_built="$(cd "${1:?folder with the archive of the release before}" && pwd)"
built="$(cd "${2:?folder with the built archive}" && pwd)"
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
model_cache="${3:+$(cd "$3" && pwd)}"
readonly before_built built here model_cache
readonly host=ratio.local package=postgresql-19-pgvector llm_host=llm.local llm_port=8765
work="$(mktemp -d /root/vectors.XXXXXX)"
readonly work

step() { echo; echo "######## $*"; }
fail() { echo "FAILED: $*" >&2; journalctl -u ratio -u caddy --no-pager -o cat | grep -vE '^[[:space:]]' | tail -60 >&2; exit 1; }
expect() { [[ "$1" == "$2" ]] || fail "$3: expected '$2', got '$1'"; }
# The dump a backup names in its output. Never "the newest one there": another backup may lie beside it.
written() { sed -n 's/^Backup written: \(.*\.dump\.age\) and .*/\1/p' "$1" | grep . || fail "no backup is named in $1"; }
# The timers of an app stay on, as setup starts a stopped one again, but do not come due during this run: a backup of theirs holds the
# lock of the app, and an install or a restore beside it is refused.
timers_rest() { # <app>
  local timer
  for timer in "$1-backup.timer" "$1-connections.timer"; do
    [[ -e "/etc/systemd/system/$timer" ]] || continue
    mkdir -p "/etc/systemd/system/$timer.d"
    printf '[Timer]\nOnCalendar=\nOnCalendar=2099-01-01\n' > "/etc/systemd/system/$timer.d/rest.conf"
    systemctl daemon-reload
    systemctl restart "$timer"
    [[ "$(systemctl show -p NextElapseUSecRealtime --value "$timer")" == *2099-01-01* ]] || fail "$timer comes due during this run"
  done
}
owner() { python3 -I "$here/rehearsal_client.py" "$1" "https://$host" "$work/state.json" "${@:2}" || fail "the owner's step '$*'"; }
web() { curl -sk --max-time 10 -o "$work/body" -w '%{http_code}' "https://$host$1"; }
answers() { for _ in $(seq 60); do [[ "$(web /health)" == 200 ]] && return; sleep 2; done; fail "Ratio does not answer"; }
current() { basename "$(readlink -f /opt/ratio/current)"; }
sql() { (cd / && runuser -u postgres -- psql -X -v ON_ERROR_STOP=1 -tAq -d "${2:-ratio}" -c "$1"); }
extension() { sql "SELECT extversion FROM pg_extension WHERE extname = 'vector'"; }
vectors() { sql "SELECT count(*) || ' ' || coalesce(md5(string_agg(item_id::text || embedding::text, '' ORDER BY item_id)), '') FROM memory_embeddings"; }
logged_since() { journalctl -u ratio --since "@$1" --no-pager -o cat | grep -F "$2" > /dev/null; }
started() { sql "SELECT pg_postmaster_start_time()" postgres; }
package_version() { dpkg-query -W -f='${Version}' "$1"; }
# The sources apt names for the installed version of a package.
sources_of() { apt-cache policy "$1" | awk '/^ \*\*\*/ { on = 1; next } on && /^     [0-9]/ { on = 0 } on { print }'; }
# What the other apps have: their databases' rights, their extensions and their rows.
neighbour() {
  sql "SELECT datname, pg_get_userbyid(datdba), coalesce(datacl::text, '-') FROM pg_database WHERE datname <> 'ratio' AND NOT datistemplate ORDER BY datname" postgres
  sql "SELECT extname, extversion FROM pg_extension ORDER BY extname" neighbour
  sql "SELECT note FROM kept" neighbour
}

archive_in() { ls -1 "$1"/ratio-*.tar.gz; }
# unpack <built folder> <name>: the archive and its deploy folder in a folder only root writes to.
unpack() {
  local archive
  archive="$(archive_in "$1")"
  mkdir -p "$work/$2"
  install -m 0644 "$archive" "$work/$2/"
  expect "$(sha256sum "$work/$2/$(basename "$archive")" | cut -d' ' -f1)" "$(cut -d' ' -f1 "$archive.sha256")" "the sum of the $2 release"
  tar -xzf "$work/$2/$(basename "$archive")" -C "$work/$2" --strip-components=1
}
setup() { # <before|new>
  bash "$work/$1/deploy/server/setup.sh" "$work/$1/deploy/app.conf" "$host" > "$work/setup-$1.log" 2>&1 \
    || { cat "$work/setup-$1.log" >&2; fail "setup of the $1 release"; }
  timers_rest ratio
  grep -E '^(note|change): ' "$work/setup-$1.log" || true
}
release() { # <before|new>
  local archive
  # install-release removes the archive it installed, so it gets a copy.
  mkdir -p "$work/install-$1"
  cp "$(archive_in "$work/$1")" "$work/install-$1/"
  archive="$(archive_in "$work/install-$1")"
  ratio-install-release "$archive" "$(sha256sum "$archive" | cut -d' ' -f1)" || fail "install of the $1 release"
}
allow_owner() {
  printf '@ratio_owner remote_ip 127.0.0.1/32 ::1/128\nhandle @ratio_owner {\n\timport ratio_upstream\n}\n' > /etc/caddy/ratio-allowlist.caddy
  caddy validate --config /etc/caddy/Caddyfile --adapter caddyfile > /dev/null && systemctl reload caddy
  answers
}

# Both names from the start: Ratio's unit has a hosts file of its own, which setup writes anew when the server's changes.
for name in "$host" "$llm_host"; do grep -q " $name\$" /etc/hosts || echo "127.0.0.1 $name" >> /etc/hosts; done
unpack "$before_built" before
unpack "$built" new
if [[ -n "$(ss -Hltn src 127.0.0.2:443)" ]]; then
  mkdir -p /etc/caddy/sites
  sed 's|^{$|{\n\tdefault_bind 127.0.0.1 [::1]|' "$work/new/deploy/server/templates/Caddyfile.base" > /etc/caddy/Caddyfile
fi
systemctl start postgresql

step "another database on the server, which has to stay as it is"
sql "CREATE ROLE neighbour LOGIN" postgres
sql "CREATE DATABASE neighbour OWNER neighbour" postgres
sql "REVOKE CONNECT ON DATABASE neighbour FROM PUBLIC" postgres
sql "CREATE TABLE kept (note text); INSERT INTO kept VALUES ('of the other app')" neighbour

step "the release before, without the extension"
setup before
echo "MEASURE: limit of the unit after setup of the release before: $(systemctl show ratio -p MemoryMax)"
since="$(date +%s)"
release before
allow_owner
! dpkg-query -W -f='${Status}' "$package" 2>/dev/null | grep -q 'ok installed' || fail "pgvector is there already"
expect "$(extension)" "" "the extension before"
logged_since "$since" "pgvector is not installed" || fail "the release before did not say that pgvector is missing"
answer="$(ratio-owner --setup-link 2>&1)" || fail "the owner command"
link="$(sed -n "s|\r\$||; \|^https://$host/.*#code=|p" <<< "$answer" | head -1)"
[[ -n "$link" ]] || fail "no setup link"
owner setup "$link"
readonly memory="The rehearsal remembers this sentence."
sql "INSERT INTO memory_items (id, owner_id, kind, text, origin_quote, origin, status, created_utc, changed_utc, review_utc)
  SELECT gen_random_uuid(), id, 'Rule', '$memory', '$memory', 'OwnerCommand', 'Active', now(), now(), now() + interval '1 year'
  FROM owner_account" > /dev/null
owner remembered "$memory"
owner vectors ExtensionNotInstalled

step "a) from the release before to this one"
neighbour > "$work/neighbour.before"
postmaster="$(started)"
server_package="$(package_version postgresql-19)"
echo "What apt would do for the package:"
apt-get update -qq
apt-get -s install --no-install-recommends "$package" | grep -E '^(Inst|Remv) '
setup new
echo "MEASURE: limit of the unit after setup of this release: $(systemctl show ratio -p MemoryMax)"
grep -q "^change: install packages: .*$package" "$work/setup-new.log" || fail "setup did not install the package"
grep -q '^change: extension vector' "$work/setup-new.log" || fail "setup did not create the extension"
[[ -n "$(extension)" ]] || fail "no extension after setup"
since="$(date +%s)"
release new
answers
owner session
owner vectors Ready
logged_since "$since" "no embedding model; memories are found by keywords only" || fail "no message about the missing model"
expect "$(vectors)" "0 " "vectors without a model"
echo "RESULT: upgrade done; pgvector $(extension), keywords only, the log says so."

step "e) without an embedding model the sentence is found by its keyword"
python3 -I "$here/together_llm.py" "$llm_port" > "$work/llm.log" 2>&1 &
llm=$!
trap 'kill "$llm" 2>/dev/null || true' EXIT
printf '\nRatio__Hosting__AllowedPrivateEndpoints__0=%s:443\n' "$llm_host" >> /etc/ratio/ratio.env
printf '%s {\n\treverse_proxy 127.0.0.1:%s\n}\n' "$llm_host" "$llm_port" > /etc/caddy/sites/llm.caddy
caddy validate --config /etc/caddy/Caddyfile --adapter caddyfile > /dev/null && systemctl reload caddy
# The proxy's certificate of the rehearsal has to be one the machine trusts, or .NET refuses the call.
install -m 0644 /var/lib/caddy/.local/share/caddy/pki/authorities/local/root.crt /usr/local/share/ca-certificates/rehearsal-caddy.crt
update-ca-certificates > /dev/null
for _ in $(seq 60); do curl -s --max-time 10 -o /dev/null -X POST -d '{}' "https://$llm_host/v1/chat/completions" && break; sleep 1; done
systemctl restart ratio
answers
owner login
owner stand-in
readonly project="The rehearsal project is called Lighthouse."
sql "INSERT INTO memory_items (id, owner_id, kind, text, origin_quote, origin, status, keywords, created_utc, changed_utc, review_utc)
  SELECT gen_random_uuid(), id, 'Project', '$project', '$project', 'OwnerCommand', 'Active', ARRAY['Lighthouse'], now(), now(), now() + interval '1 year'
  FROM owner_account" > /dev/null
# Up to twenty entries all go along with every question: only a larger memory shows what the keyword search alone selects.
sql "INSERT INTO memory_items (id, owner_id, kind, text, origin_quote, origin, status, keywords, created_utc, changed_utc, review_utc)
  SELECT gen_random_uuid(), id, 'Project', 'Another project number ' || n || '.', 'another project', 'OwnerCommand', 'Active', ARRAY['unnamed' || n], now(), now(), now() + interval '1 year'
  FROM owner_account, generate_series(1, 20) n" > /dev/null
owner recall Lighthouse "$project"
sql "DELETE FROM memory_items WHERE kind = 'Project'" > /dev/null
echo "RESULT: the keyword search finds the sentence on the server."

step "d) the other databases and PostgreSQL itself"
neighbour > "$work/neighbour.after"
diff "$work/neighbour.before" "$work/neighbour.after" || fail "setup changed something of the other databases"
if [[ "$(started)" == "$postmaster" ]]; then echo "RESULT: PostgreSQL was not restarted."; else echo "RESULT: PostgreSQL WAS restarted."; fi
echo "RESULT: postgresql-19 $server_package before, $(package_version postgresql-19) after."
setup new
! grep -q '^change: ' "$work/setup-new.log" || fail "a second setup changed something"

step "f) both packages come from the same source"
for name in postgresql-19 "$package"; do
  echo "$name $(package_version "$name")"
  sources_of "$name"
  sources_of "$name" | grep -q 'apt\.postgresql\.org' || fail "$name is not from apt.postgresql.org"
done

step "c) a vector in the database, backup and restore"
sql "INSERT INTO memory_embeddings (item_id, model_id, text_hash, embedding, created_utc)
  SELECT id, 'rehearsal-model', 'made-up', (SELECT array_agg(g / 1000.0) FROM generate_series(1, 384) g)::vector, now() FROM memory_items" > /dev/null
of_backup="$(vectors)"
readonly of_backup
expect "${of_backup%% *}" 1 "the made-up vector"
ratio-backup nightly 2>&1 | tee "$work/backup.log" || fail "backup"
dump="$(written "$work/backup.log")"
sql "DELETE FROM memory_embeddings" > /dev/null
ratio-restore "$dump" --identity /root/ratio-backup-identity.txt --files || fail "restore"
answers
expect "$(vectors)" "$of_backup" "the vectors after the restore"
owner login
owner vectors Ready
echo "RESULT: the restore brought the vector back."

step "b) back to the release before, the extension stays"
ratio-install-release --rollback || fail "rollback"
answers
owner login
owner vectors Ready
[[ -n "$(extension)" ]] || fail "the extension is gone"
expect "$(vectors)" "$of_backup" "the vectors under the release before"
ratio-backup nightly || fail "backup under the release before"
ratio-install-release --rollback || fail "forward again"
answers
owner login
expect "$(vectors)" "$of_backup" "the vectors after going forward again"
echo "RESULT: the release before runs with the extension, backups go on, forward again works."

step "c) a new server: everything of Ratio and the package are gone"
mkdir -m 0700 "$work/kept"
ratio-backup nightly 2>&1 | tee "$work/last-backup.log" || fail "backup"
# Every file of the backups keeps its name: a restore finds what belongs to a dump by it.
cp /var/backups/kc/ratio/ratio-nightly-* "$work/kept/"
kept_dump="$(written "$work/last-backup.log")"
kept_dump="$work/kept/${kept_dump##*/}"
cp /root/ratio-backup-identity.txt /etc/ratio/ratio.env /etc/ratio/keyring-certificate.pfx "$work/kept/"
systemctl disable --now ratio ratio-backup.timer ratio-connections.timer > /dev/null 2>&1 || true
rm -rf /etc/systemd/system/ratio.service /etc/systemd/system/ratio-* /etc/systemd/system/ratio.service.d
systemctl daemon-reload
rm -rf /etc/ratio /var/lib/ratio /opt/ratio /var/backups/kc/ratio /usr/local/lib/kc-server/ratio /usr/local/sbin/ratio-* \
  /etc/caddy/sites/ratio.caddy /etc/caddy/ratio-allowlist.caddy /root/ratio-backup-identity.txt
sql "DROP DATABASE ratio" postgres
for name in $(sql "SELECT datname FROM pg_database WHERE datname LIKE 'ratio\_%'" postgres); do sql "DROP DATABASE \"$name\"" postgres; done
sql "DROP ROLE ratio" postgres
userdel ratio
for name in ratio ratio-proxy; do ! getent group "$name" > /dev/null || groupdel "$name"; done
apt-get purge -y -qq "$package" > /dev/null
systemctl reload caddy
setup new
grep -q '^change: database ratio with the extension vector' "$work/setup-new.log" || fail "the new server's database has no extension"
install -o root -g ratio -m 0640 "$work/kept/keyring-certificate.pfx" /etc/ratio/keyring-certificate.pfx
install -o root -g ratio -m 0640 "$work/kept/ratio.env" /etc/ratio/ratio.env
release new
allow_owner
ratio-restore "$kept_dump" --identity "$work/kept/ratio-backup-identity.txt" --files || fail "restore on the new server"
answers
expect "$(vectors)" "$of_backup" "the vectors on the new server"
owner login
owner vectors Ready
echo "RESULT: restored on a new server, vector and memory are back."

step "d) the other database, at the end"
sql "SELECT note FROM kept" neighbour
expect "$(sql 'SELECT note FROM kept' neighbour)" "of the other app" "the other app's row"

if [[ -n "$model_cache" ]]; then
  # shellcheck source=model.sh
  source "$here/model.sh"
fi

echo
echo "All checks passed."
