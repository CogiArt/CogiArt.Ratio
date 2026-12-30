# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
"""Prints where the time of a test run went.

Usage: test-times.py <results.trx>
Shows the number of tests, the sum of their durations, the time between tests (set-up of whole classes) and the slowest classes and tests.
"""
import sys
import xml.etree.ElementTree as ET
from collections import defaultdict
from datetime import datetime

SHOWN_CLASSES = 45
SHOWN_TESTS = 25
NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}


def seconds(text):
    hours, minutes, rest = text.split(":")
    return int(hours) * 3600 + int(minutes) * 60 + float(rest)


def moment(text):
    # Python takes at most six digits of a second, the results file has seven
    head, _, tail = text.partition(".")
    digits = tail[:7].rstrip("Z+-")
    zone = tail[len(digits):] or "+00:00"
    return datetime.fromisoformat(f"{head}.{digits[:6]:0<6}{zone}")


root = ET.parse(sys.argv[1]).getroot()
classes = {test.get("id"): test.find("t:TestMethod", NS).get("className") for test in root.iterfind(".//t:UnitTest", NS)}
per_class = defaultdict(lambda: [0, 0.0])
tests = []
for result in root.iterfind(".//t:UnitTestResult", NS):
    duration = seconds(result.get("duration", "0:0:0"))
    name = classes[result.get("testId")]
    per_class[name][0] += 1
    per_class[name][1] += duration
    tests.append((duration, name, result.get("testName"), moment(result.get("startTime")), moment(result.get("endTime"))))

wall = (max(t[4] for t in tests) - min(t[3] for t in tests)).total_seconds()
total = sum(t[0] for t in tests)
print(f"{len(tests)} tests, {total:.0f} s in tests, {wall:.0f} s from first start to last end")
print("\nslowest classes: seconds, tests, seconds per test")
for name, (count, spent) in sorted(per_class.items(), key=lambda item: -item[1][1])[:SHOWN_CLASSES]:
    print(f"{spent:8.1f} {count:5d} {spent / count:7.2f}  {name.removeprefix('CogiArt.Ratio.Tests.')}")
print("\nslowest tests")
for duration, name, test, *_ in sorted(tests, key=lambda t: -t[0])[:SHOWN_TESTS]:
    print(f"{duration:8.1f}  {name.rsplit('.', 1)[-1]}.{test}")
