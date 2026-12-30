#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Prints the filter of one part of the .NET tests. The parts run at the same time, each on a machine and a database of its own,
# because one test at a time took over half an hour. Parts 1 and 2 name what they take, part 3 takes everything else: a new area
# of tests always runs. The areas are spread by how long they take (see "Where the time went" in the log of a run).
#
# Usage: test-part.sh <1|2|3>

set -euo pipefail

name='FullyQualifiedName'
root='CogiArt.Ratio.Tests'
first_letters=(A B C D)

early=''
not_early=''
for letter in "${first_letters[@]}"; do
  early+="$name~$root.Orchestration.$letter|"
  not_early+="&$name!~$root.Orchestration.$letter"
done

case "${1:?part}" in
  1) echo "(${early}$name~$root.Reading.)" ;;
  2) echo "(($name~$root.Orchestration.$not_early)|$name~$root.Promises.)" ;;
  3) echo "($name!~$root.Orchestration.&$name!~$root.Reading.&$name!~$root.Promises.)" ;;
  *) echo "There is no part $1." >&2; exit 1 ;;
esac
