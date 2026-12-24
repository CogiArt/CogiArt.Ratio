#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Rehearsal of Dictor and Ratio on one throwaway Ubuntu machine (CI): both installed by their own server scripts, Ratio's
# administrator names Dictor's host, and Ratio's .NET calls Dictor over https through the hosts file of its own unit. The owner
# then has Dictor write through Ratio, with a stand-in model of fixed answers (together_llm.py) as both apps' provider. It creates
# users, databases and services and removes nothing: never run it on a real server.
#
# Usage (as root): together.sh <folder with Ratio's archive> <folder with Dictor's archive> <Dictor checkout>

set -euo pipefail

[[ $EUID -eq 0 && "${CI:-}" == true ]] || { echo "Only as root on a CI machine (CI=true)." >&2; exit 1; }
ratio_built="$(cd "${1:?folder with the archive of Ratio}" && pwd)"
dictor_built="$(cd "${2:?folder with the archive of Dictor}" && pwd)"
dictor_source="$(cd "${3:?Dictor checkout}" && pwd)"
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
readonly ratio_built dictor_built dictor_source here
# Both apps refuse *.localhost as a public address; for *.local Caddy signs the certificate itself.
readonly ratio_host=ratio.local dictor_host=dictor.local llm_host=llm.local llm_port=8765
work="$(mktemp -d /root/together.XXXXXX)"
readonly work

step() { echo; echo "######## $*"; }
fail() { echo "FAILED: $*" >&2; journalctl -u ratio -u dictor -u caddy --no-pager -o cat | grep -vE '^[[:space:]]' | tail -80 >&2; exit 1; }
expect() { [[ "$1" == "$2" ]] || fail "$3: expected '$2', got '$1'"; }
web() { curl -sk --max-time 10 -o "$work/body" -w '%{http_code}' "https://$1$2"; }
answers() { for _ in $(seq 60); do [[ "$(web "$1" /health)" == 200 ]] && return; sleep 1; done; fail "$1 does not answer"; }

for host in "$ratio_host" "$dictor_host" "$llm_host"; do grep -q " $host\$" /etc/hosts || echo "127.0.0.1 $host" >> /etc/hosts; done

# unpack <app> <folder>: the archive with the deploy folder of the same build.
unpack() {
  local name
  name="$(basename "$2/$1"-*.tar.gz .tar.gz)"
  install -m 0644 "$2/$name.tar.gz" "$work/$name.tar.gz"
  mkdir "$work/$1"
  tar -xzf "$work/$name.tar.gz" -C "$work/$1" --strip-components=1
  echo "$work/$name.tar.gz"
}
ratio_archive="$(unpack ratio "$ratio_built")"
dictor_archive="$(unpack dictor "$dictor_built")"
# Some runners have an egress proxy of their own on 127.0.0.2:443; the rehearsal's Caddy then takes its own addresses only.
if [[ -n "$(ss -Hltn src 127.0.0.2:443)" ]]; then
  mkdir -p /etc/caddy/sites
  sed 's|^{$|{\n\tdefault_bind 127.0.0.1 [::1]|' "$work/dictor/deploy/server/templates/Caddyfile.base" > /etc/caddy/Caddyfile
fi
systemctl start postgresql

# install <app> <host> <archive>: setup, release and an access list that lets this machine in.
install_app() {
  local deploy="$work/$1/deploy"
  bash "$deploy/server/setup.sh" "$deploy/app.conf" "$2" > "$work/$1-setup.log" 2>&1 || { cat "$work/$1-setup.log" >&2; fail "setup of $1"; }
  "$1-install-release" "$3" "$(sha256sum "$3" | cut -d' ' -f1)" || fail "install of $1"
  printf '@%s_owner remote_ip 127.0.0.1/32 ::1/128\nhandle @%s_owner {\n\timport %s_upstream\n}\n' "$1" "$1" "$1" > "/etc/caddy/$1-allowlist.caddy"
  caddy validate --config /etc/caddy/Caddyfile --adapter caddyfile >/dev/null && systemctl reload caddy
  answers "$2"
}

# first_owner <app> <host> <rehearsal client>
first_owner() {
  local answer link
  answer="$("$1-owner" --setup-link 2>&1)" || fail "the owner command of $1"
  link="$(sed -n "s|\r\$||; \|^https://$2/.*#code=|p" <<< "$answer" | head -1)"
  [[ -n "$link" ]] || fail "no setup link for $1"
  python3 -I "$3" setup "https://$2" "$work/$1.json" "$link" || fail "the first owner of $1"
}

python3 -I "$here/together_llm.py" "$llm_port" > "$work/llm.log" 2>&1 &
llm=$!
trap 'kill "$llm" 2>/dev/null || true' EXIT

step "Dictor, with its tool server open to this machine"
install_app dictor "$dictor_host" "$dictor_archive"
printf '\nDictor__Mcp__AllowFromSameMachine=true\n' >> /etc/dictor/dictor.env
# A provider on this server is named by the administrator, as a local AI is.
printf 'Dictor__Hosting__AllowedPrivateEndpoints__0=%s:443\n' "$llm_host" >> /etc/dictor/dictor.env
systemctl restart dictor
answers "$dictor_host"
first_owner dictor "$dictor_host" "$dictor_source/deploy/test/rehearsal_client.py"

step "Ratio, told that Dictor is on this server"
install_app ratio "$ratio_host" "$ratio_archive"
printf '%s\n' "$dictor_host" >> /etc/ratio/same-server-names
printf '\nRatio__Hosting__SameMachineHosts__0=%s\n' "$dictor_host" >> /etc/ratio/ratio.env
printf 'Ratio__Hosting__AllowedPrivateEndpoints__0=%s:443\n' "$llm_host" >> /etc/ratio/ratio.env
printf '%s {\n\treverse_proxy 127.0.0.1:%s\n}\n' "$llm_host" "$llm_port" > /etc/caddy/sites/llm.caddy
caddy validate --config /etc/caddy/Caddyfile --adapter caddyfile >/dev/null && systemctl reload caddy
bash "$work/ratio/deploy/server/setup.sh" "$work/ratio/deploy/app.conf" "$ratio_host" > "$work/names.log" 2>&1 || fail "setup with the name"
# The proxy's certificate of the rehearsal has to be one the machine trusts, or .NET refuses the call.
install -m 0644 /var/lib/caddy/.local/share/caddy/pki/authorities/local/root.crt /usr/local/share/ca-certificates/rehearsal-caddy.crt
update-ca-certificates >/dev/null
# The certificate of the stand-in's name is signed at the first request.
for _ in $(seq 60); do curl -s --max-time 10 -o /dev/null -X POST -d '{}' "https://$llm_host/v1/chat/completions" && break; sleep 1; done
# Both apps read the trusted certificates when they start.
systemctl restart ratio dictor
answers "$dictor_host"
answers "$ratio_host"
first_owner ratio "$ratio_host" "$here/rehearsal_client.py"
grep -qx 'Ratio__Hosting__Mode=Server' /etc/ratio/ratio.env || fail "Ratio is not in server mode"
grep -qx 'Dictor__Hosting__Mode=Server' /etc/dictor/dictor.env || fail "Dictor is not in server mode"
expect "$(nsenter -t "$(systemctl show -p MainPID --value ratio)" -m -- getent ahosts "$dictor_host" | awk '{ print $1 }' | sort -u)" 127.0.0.1 "Dictor's name inside Ratio's unit"

step "Ratio calls Dictor over https and has it write"
python3 -I "$here/together.py" "$here/rehearsal_client.py" "https://$ratio_host" "$work/ratio.json" \
  "$dictor_source/deploy/test/rehearsal_client.py" "https://$dictor_host" "$work/dictor.json" || fail "the connection"

echo
echo "All checks passed."
