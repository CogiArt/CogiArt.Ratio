#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Builds one Ratio release from this checkout with the build script of the pinned CogiArt.Common commit, which says what goes in.
#
# Usage: deploy/build-release.sh <out-folder>

set -euo pipefail

src="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
exec bash "$src/common/CogiArt.Common/deploy/server/build-release.sh" "$src" "${1:?output folder}"
