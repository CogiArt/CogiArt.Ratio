# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
"""Fails unless the parts of a test run together ran every test exactly once.

Usage: check-test-parts.py <folder>
The folder holds the results of the parts (part-<n>.trx) and, in all-tests.txt, the output of "dotnet test --list-tests" without a filter.
"""
import sys
import xml.etree.ElementTree as ET
from collections import Counter
from pathlib import Path

PARTS = 3
SHOWN = 20
LIST_INDENT = "    "
NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}

folder = Path(sys.argv[1])
listed = Counter(
    line.strip() for line in (folder / "all-tests.txt").read_text(encoding="utf-8-sig").splitlines() if line.startswith(LIST_INDENT))
files = sorted(folder.rglob("part-*.trx"))
ran = Counter()
where = {}
twice = []
empty = False
for file in files:
    root = ET.parse(file).getroot()
    names = {test.get("id"): test.get("name") for test in root.iterfind(".//t:UnitTest", NS)}
    print(f"{file.name}: {len(names)} tests")
    empty = empty or not names
    for identity, name in names.items():
        ran[name] += 1
        if identity in where:
            twice.append(f"{name} in {where[identity]} and {file.name}")
        where[identity] = file.name

missing = listed - ran
unknown = ran - listed
print(f"{sum(listed.values())} tests listed, {sum(ran.values())} ran")
for title, names in (("ran in no part", list(missing.elements())), ("ran but not listed", list(unknown.elements())), ("ran in two parts", twice)):
    if names:
        print(f"{len(names)} {title}:", *names[:SHOWN], sep="\n  ")
if len(files) != PARTS or empty or not listed or missing or unknown or twice:
    sys.exit("The parts do not run every test exactly once, or one of them is missing or empty.")
