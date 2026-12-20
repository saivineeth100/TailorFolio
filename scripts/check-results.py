"""Fail even when the runner returns success with zero discovered tests."""

from collections import Counter
from pathlib import Path
import sys
from xml.etree import ElementTree as ET

expected = {p.stem for p in Path("tests").glob("*/*.csproj")}
counts = Counter()
for report in Path(sys.argv[1]).glob("*.trx"):
    root = ET.parse(report)
    methods = {test.get("id"): Path(test.find("{*}TestMethod").get("codeBase")).stem
               for test in root.iterfind(".//{*}UnitTest")}
    for result in root.iterfind(".//{*}UnitTestResult"):
        if result.get("outcome") != "Passed":
            sys.exit(f"Did not pass: {result.get('testName')}")
        counts[methods[result.get("testId")]] += 1
if not expected or set(counts) != expected:
    sys.exit(f"Unexpected or missing test results: {sorted(expected ^ set(counts))}")
print(f"{sum(counts.values())} passing tests across {len(counts)} projects.")
