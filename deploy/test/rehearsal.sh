#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Rehearsal of the server installation with the real Ratio on a throwaway Ubuntu machine (CI): the server scripts and app.conf out
# of the built archive, first setup of the owner through ratio-owner and the proxy, upgrade to a second archive, backup, restore
# with the data folder and --rollback. It creates users, databases and services and removes nothing: never run it on a real server.
#
# Usage (as root): rehearsal.sh <folder with the archive of deploy/build-release.sh>

set -euo pipefail

[[ $EUID -eq 0 && "${CI:-}" == true ]] || { echo "Only as root on a CI machine (CI=true)." >&2; exit 1; }
built="$(cd "${1:?folder with the built archive}" && pwd)"
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
readonly built here
# Ratio refuses *.localhost as a public address; for *.local Caddy signs the certificate itself as well.
readonly host=ratio.local
work="$(mktemp -d /root/rehearsal.XXXXXX)"
readonly work

step() { echo; echo "######## $*"; }
fail() { echo "FAILED: $*" >&2; ss -ltnp >&2; journalctl -u ratio -u caddy --no-pager | grep -vE '^[[:space:]]|Stack trace|systemd-coredump' | tail -60 >&2
  journalctl -u ratio --no-pager -o cat | grep -vE '^[[:space:]]+(#[0-9]|Module |ELF )' | head -60 >&2; exit 1; }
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
owner() { python3 -I "$here/rehearsal_client.py" "$1" "https://$host" "$work/state.json" "${@:2}" || fail "the owner's step '$1'"; }
web() { curl -sk --max-time 10 -o "$work/body" -w '%{http_code}' "https://$host$1"; }
current() { basename "$(readlink -f /opt/ratio/current)"; }
sql() { (cd / && runuser -u postgres -- psql -X -v ON_ERROR_STOP=1 -tAq -d ratio -c "$1"); }

grep -q " $host\$" /etc/hosts || echo "127.0.0.1 $host" >> /etc/hosts

# The archive in a folder only root writes to, with the sum of the build run; the second release is the same build under another name.
first="$(basename "$built"/ratio-*.tar.gz .tar.gz)"
readonly first second="$first-second"
install -m 0644 "$built/$first.tar.gz" "$work/$first.tar.gz"
mkdir "$work/unpacked"
tar -xzf "$work/$first.tar.gz" -C "$work/unpacked"
mv "$work/unpacked/$first" "$work/unpacked/$second"
tar -C "$work/unpacked" -czf "$work/$second.tar.gz" "$second"
readonly deploy="$work/unpacked/$second/deploy"
sum() { sha256sum "$work/$1.tar.gz" | cut -d' ' -f1; }
expect "$(sum "$first")" "$(cut -d' ' -f1 "$built/$first.tar.gz.sha256")" "the archive's sum"
# Some runners have an egress proxy of their own on 127.0.0.2:443; the rehearsal's Caddy then takes its own addresses only.
if [[ -n "$(ss -Hltn src 127.0.0.2:443)" ]]; then
  mkdir -p /etc/caddy/sites
  sed 's|^{$|{\n\tdefault_bind 127.0.0.1 [::1]|' "$deploy/server/templates/Caddyfile.base" > /etc/caddy/Caddyfile
fi
# The runner's PostgreSQL is installed but stopped; setup asks for it to run before it looks for foreign databases.
systemctl start postgresql

step "setup from app.conf"
bash "$deploy/server/setup.sh" "$deploy/app.conf" "$host" --check | tee "$work/check.log"
! grep -q '^change: ' "$work/check.log" || fail "check mode changed something"
bash "$deploy/server/setup.sh" "$deploy/app.conf" "$host" 2>&1 | tee "$work/setup.log" || fail "setup"
timers_rest ratio
bash "$deploy/server/setup.sh" "$deploy/app.conf" "$host" 2>&1 | tee "$work/again.log"
! grep -q '^change: ' "$work/again.log" || fail "the second setup changed something"
grep -qx "Ratio__Hosting__PublicOrigin=https://$host" /etc/ratio/ratio.env || fail "the public address in the settings"

step "first release"
ratio-install-release "$work/$first.tar.gz" "$(sum "$first")" || fail "install"
expect "$(current)" "$first" "current release"
expect "$(stat -c '%a %G' /run/ratio/api.sock)" "660 ratio-proxy" "socket"
! ss -ltnp | grep -q '"dotnet"' || fail "Ratio listens on a TCP port"

step "the proxy: closed until the owner's address is in the list"
sleep 3
expect "$(web /health)" 403 "empty allowlist"
printf '@ratio_owner remote_ip 127.0.0.1/32 ::1/128\nhandle @ratio_owner {\n\timport ratio_upstream\n}\n' > /etc/caddy/ratio-allowlist.caddy
caddy validate --config /etc/caddy/Caddyfile --adapter caddyfile >/dev/null && systemctl reload caddy
expect "$(web /health)" 200 "allowed address"
! id -nG caddy | tr ' ' '\n' | grep -qx ratio-proxy || fail "the proxy's user is in the app's group"

step "first setup of the owner"
answer="$(ratio-owner --setup-link 2>&1)" || fail "the owner command ($?): $answer"
# The owner command shows its answer, not the app's log.
! grep -qE '^(trce|dbug|info):' <<< "$answer" || fail "log lines in the owner command: $(grep -cE '^(trce|dbug|info):' <<< "$answer")"
link="$(sed -n "s|\r\$||; \|^https://$host/.*#code=|p" <<< "$answer" | head -1)"
[[ -n "$link" ]] || fail "no setup link in: ${answer//code=*/code=...}"
owner setup "$link"
# An entry of the memory, stored as the memory pass would store it (that pass needs a language model): it has to come through all below.
readonly memory="The rehearsal remembers this sentence."
sql "INSERT INTO memory_items (id, owner_id, kind, text, origin_quote, origin, status, created_utc, changed_utc, review_utc)
  SELECT gen_random_uuid(), id, 'Rule', '$memory', '$memory', 'OwnerCommand', 'Active', now(), now(), now() + interval '1 year'
  FROM owner_account" >/dev/null || fail "the memory entry"
owner remembered "$memory"
expect "$(web /health)" 200 "health after requests through the proxy"
expect "$(cat "$work/body")" Healthy "the proxy's forwarded headers are taken"

step "an app of this server, named by the administrator, resolves to loopback for Ratio alone"
printf 'dictor.example.org\n' >> /etc/ratio/same-server-names
printf '\nRatio__Hosting__SameMachineHosts__0=dictor.example.org\n' >> /etc/ratio/ratio.env
bash "$deploy/server/setup.sh" "$deploy/app.conf" "$host" > "$work/names.log" 2>&1 || fail "setup with a name"
systemctl restart ratio
for _ in $(seq 60); do [[ "$(web /health)" == 200 ]] && break; sleep 1; done
expect "$(web /health)" 200 "Ratio with a named app"
expect "$(nsenter -t "$(systemctl show -p MainPID --value ratio)" -m -- getent ahostsv4 dictor.example.org | awk 'NR==1 { print $1 }')" 127.0.0.1 "the name inside Ratio's unit"
! grep -q 'dictor.example.org' /etc/hosts || fail "the name reached the server's hosts file"

step "upgrade to the second release"
ratio-install-release "$work/$second.tar.gz" "$(sum "$second")" || fail "upgrade"
expect "$(current)" "$second" "current release"
ls /var/backups/kc/ratio/ratio-pre-deploy-*.dump.age >/dev/null || fail "no backup before the upgrade"
owner session

step "backup, the owner is removed, restore with the data folder"
echo "of the backup" > /var/lib/ratio/rehearsal-marker
chown ratio:ratio /var/lib/ratio/rehearsal-marker
ratio-backup nightly 2>&1 | tee "$work/backup.log" || fail "backup"
dump="$(written "$work/backup.log")"
# The reset runs while the service does not.
systemctl stop ratio
sql "DELETE FROM memory_items" >/dev/null || fail "removing the memory entry"
ratio-owner --reset-owner --confirm >/dev/null || fail "reset of the owner"
systemctl start ratio
rm /var/lib/ratio/rehearsal-marker
for _ in $(seq 60); do [[ "$(web /health)" == 200 ]] && break; sleep 2; done
owner no-owner
ratio-restore "$dump" --identity /root/ratio-backup-identity.txt --files || fail "restore"
expect "$(cat /var/lib/ratio/rehearsal-marker)" "of the backup" "a file of the backup"
expect "$(sql 'SELECT count(*) > 0 FROM pg_tables WHERE schemaname = current_schema()')" t "tables"
# Password and authenticator code work again: the restored key ring still opens the stored secret.
owner login

step "back to the release before"
ratio-install-release --rollback || fail "rollback"
expect "$(current)" "$first" "rollback"
expect "$(web /health)" 200 "health after rollback"
owner login
# A release before this one writes memory rows without the newer columns: the database has to fill them itself.
expect "$(sql "SELECT count(*) FROM information_schema.columns WHERE column_name = 'is_owner_fact' AND column_default = 'false'")" 2 "defaults for an older release"

echo
echo "All checks passed."
