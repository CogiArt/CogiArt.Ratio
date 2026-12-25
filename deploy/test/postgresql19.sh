#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Replaces the PostgreSQL of a throwaway CI runner with PostgreSQL 19 from the PostgreSQL project's package source, as the servers
# have it: app.conf names the pgvector package of that major version. It removes the runner's cluster: never run it on a real server.
#
# Usage (as root): postgresql19.sh

set -euo pipefail

[[ $EUID -eq 0 && "${CI:-}" == true ]] || { echo "Only as root on a CI machine (CI=true)." >&2; exit 1; }
export DEBIAN_FRONTEND=noninteractive NEEDRESTART_MODE=l

apt-get update -qq
apt-get install -y -qq postgresql-common > /dev/null
grep -rqs 'apt\.postgresql\.org' /etc/apt/sources.list /etc/apt/sources.list.d \
  || /usr/share/postgresql-common/pgdg/apt.postgresql.org.sh -y > /dev/null
apt-get update -qq
while read -r version cluster _; do
  pg_dropcluster --stop "$version" "$cluster"
done < <(pg_lsclusters -h)
installed="$(dpkg-query -W -f='${Package} ${db:Status-Status}\n' 'postgresql-[0-9]*' 2>/dev/null | awk '$2 == "installed" { print $1 }')"
# shellcheck disable=SC2086
[[ -z "$installed" ]] || apt-get purge -y -qq $installed > /dev/null
apt-get install -y -qq postgresql-19 > /dev/null
systemctl stop postgresql
pg_lsclusters
[[ "$(pg_lsclusters -h | awk '{ print $1 ":" $3 }')" == 19:5432 ]] || { echo "Not exactly one cluster 19 on port 5432." >&2; exit 1; }
