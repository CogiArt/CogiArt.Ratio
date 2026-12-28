#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Fails unless the result file of a test run holds at least one test and every test in it passed, so that tests that ignore
# themselves (the model folder is not named) do not count as a successful step.
#
# Usage: require-all-passed.sh <result file (.trx)>

set -euo pipefail

counters="$(grep -o '<Counters [^>]*>' "${1:?result file}")"
count() { sed -E "s/.* $1=\"([0-9]+)\".*/\1/" <<< "$counters"; }
total="$(count total)"
passed="$(count passed)"
echo "tests: $total, passed: $passed"
[[ "$total" -gt 0 && "$total" -eq "$passed" ]] || { echo "Not every test with the embedding model ran and passed." >&2; exit 1; }
