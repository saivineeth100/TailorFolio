"""Check fresh TRX or JUnit reports and publish a summary without test payloads."""

import argparse
from collections import Counter
import json
import os
from pathlib import Path
import sys
from xml.etree import ElementTree as ET


def backend_results(results):
    expected = {p.stem for p in Path("tests").glob("*/*.csproj")}
    counts = Counter()
    for report in results.glob("*.trx"):
        root = ET.parse(report)
        methods = {
            test.get("id"): Path(test.find("{*}TestMethod").get("codeBase")).stem
            for test in root.iterfind(".//{*}UnitTest")
        }
        for result in root.iterfind(".//{*}UnitTestResult"):
            if result.get("outcome") != "Passed":
                sys.exit(f"Did not pass: {result.get('testName')}")
            counts[methods[result.get("testId")]] += 1
    if not expected or set(counts) != expected:
        sys.exit(f"Unexpected or missing test results: {sorted(expected ^ set(counts))}")
    return counts, {"Backend": results / "coverage.xml"}


def angular_results(results):
    projects = json.loads(Path("angular.json").read_text())["projects"]
    counts = {}
    coverage = {}
    for name in projects:
        report = results / f"{name}.xml"
        if not report.is_file():
            sys.exit(f"Missing Angular test report for {name}")
        cases = ET.parse(report).findall(".//testcase")
        if not cases:
            sys.exit(f"No tests discovered for {name}")
        for case in cases:
            if any(case.find(tag) is not None for tag in ("skipped", "failure", "error")):
                sys.exit(f"Did not pass: {name} / {case.get('name')}")
        counts[name] = len(cases)
        coverage[name] = Path("coverage") / name / "cobertura-coverage.xml"
    return counts, coverage


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("results", type=Path)
    parser.add_argument("--angular", action="store_true")
    args = parser.parse_args()
    read_results = angular_results if args.angular else backend_results
    counts, coverage = read_results(args.results)
    lines = [f"### {sum(counts.values())} tests passed across {len(counts)} projects", ""]
    lines.extend(f"- {name} — {count}" for name, count in sorted(counts.items()))
    lines.extend(["", "### Line coverage", ""])
    for name, report in coverage.items():
        root = ET.parse(report).getroot()
        covered = int(root.attrib["lines-covered"])
        total = int(root.attrib["lines-valid"])
        if not total:
            sys.exit(f"Empty coverage report for {name}")
        lines.append(f"- {name} — {covered / total:.1%} ({covered}/{total})")
    summary = "\n".join(lines)
    print(summary)
    if path := os.getenv("GITHUB_STEP_SUMMARY"):
        with open(path, "a", encoding="utf-8") as stream:
            print(summary, file=stream)


if __name__ == "__main__":
    main()
