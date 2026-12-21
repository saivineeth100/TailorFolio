"""Check fresh TRX or JUnit reports and publish a summary without test payloads."""

import argparse
import json
import os
from pathlib import Path
import sys
from xml.etree import ElementTree as ET


def trx_result(report, expected):
    root = ET.parse(report)
    # VSTest emits one report per assembly. Only report known project names, never theory inputs.
    definitions = root.findall(".//{*}UnitTest")
    projects = {Path(test.find("{*}TestMethod").get("codeBase")).stem for test in definitions}
    if len(projects) != 1 or not projects <= expected:
        sys.exit("Missing or unexpected test assembly in TRX")
    project = projects.pop()
    cases = root.findall(".//{*}UnitTestResult")
    ids = {test.get("id") for test in definitions}
    if not cases or None in ids or {case.get("testId") for case in cases} != ids:
        sys.exit(f"Missing or unmatched test results for {project}")
    if any(case.get("outcome") != "Passed" for case in cases):
        sys.exit(f"Tests did not pass in {project}")
    summary = root.find("{*}ResultSummary")
    counters = root.find("{*}ResultSummary/{*}Counters")
    if (
        summary is None or summary.get("outcome") != "Completed" or counters is None
        or any(counters.get(key) != str(len(cases)) for key in ("total", "executed", "passed"))
        or any(counters.get(key, "0") != "0" for key in ("failed", "error", "notExecuted", "aborted"))
    ):
        sys.exit(f"Incomplete TRX summary for {project}")
    return project, len(cases)


def backend_results(results):
    expected = {p.stem + ".UnitTests" for p in Path("src").glob("*/*.csproj")}
    expected.update({"TailorFolio.Api.IntegrationTests", "TailorFolio.Mcp.IntegrationTests"})
    if expected != {p.stem for p in Path("tests").glob("*/*.csproj")}:
        sys.exit("The matching unit and integration test projects are required")
    counts = {}
    for report in results.glob("*.trx"):
        project, count = trx_result(report, expected)
        if project in counts:
            sys.exit(f"Duplicate TRX for {project}")
        counts[project] = count
    if set(counts) != expected:
        sys.exit(f"Missing test results: {sorted(expected - counts.keys())}")
    return counts, {"Backend": results / "coverage.xml"}


def angular_results(results):
    projects = json.loads(Path("angular.json").read_text())["projects"]
    counts = {}
    coverage = {}
    for name in projects:
        report = results / f"{name}.xml"
        if not report.is_file():
            sys.exit(f"Missing Angular test report for {name}")
        root = ET.parse(report).getroot()
        cases = root.findall(".//testcase")
        if not cases:
            sys.exit(f"No tests discovered for {name}")
        for suite in [root, *root.findall(".//testsuite")]:
            if suite.get("tests") != str(len(suite.findall(".//testcase"))) or any(
                suite.get(key, "0") != "0" for key in ("skipped", "errors", "failures")
            ):
                sys.exit(f"Incomplete JUnit summary for {name}")
        for case in cases:
            if any(case.find(tag) is not None for tag in ("skipped", "failure", "error")):
                sys.exit(f"Tests did not pass in {name}")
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
    lines.extend(f"- {name} - {count}" for name, count in sorted(counts.items()))
    lines.extend(["", "### Line coverage", ""])
    for name, report in coverage.items():
        root = ET.parse(report).getroot()
        covered = int(root.attrib["lines-covered"])
        total = int(root.attrib["lines-valid"])
        if total <= 0 or not 0 <= covered <= total:
            sys.exit(f"Invalid coverage report for {name}")
        lines.append(f"- {name} - {covered / total:.1%} ({covered}/{total})")
    summary = "\n".join(lines)
    print(summary)
    if path := os.getenv("GITHUB_STEP_SUMMARY"):
        with open(path, "a", encoding="utf-8") as stream:
            print(summary, file=stream)


if __name__ == "__main__":
    try:
        main()
    except (ET.ParseError, ValueError, KeyError, TypeError, OSError, AttributeError):
        sys.exit("Unreadable report or project metadata")
