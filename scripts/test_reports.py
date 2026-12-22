"""Exercise the same report commands as CI without publishing synthetic job summaries."""

import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

from evidence import ROOT, load_fixture

TRX = """<TestRun>
  <TestDefinitions><UnitTest id="1"><TestMethod codeBase="{project}.dll"/></UnitTest></TestDefinitions>
  <Results><UnitTestResult testId="1" outcome="Passed" testName="example(PRIVATE)"/></Results>
  <ResultSummary outcome="Completed"><Counters total="1" executed="1" passed="1"/></ResultSummary>
</TestRun>"""
JUNIT = """<testsuites tests="1"><testsuite tests="1">
  <testcase name="example(PRIVATE)"></testcase>
</testsuite></testsuites>"""
COVERAGE = '<coverage lines-valid="1" lines-covered="1"/>'


class ReportTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory(dir=ROOT)
        self.addCleanup(temporary.cleanup)
        self.folder = Path(temporary.name)

    def run_check(self, *args, ok=False, script="check-results.py"):
        result = subprocess.run(
            [sys.executable, ROOT / "scripts" / script, ".", *args],
            env={**os.environ, "GITHUB_STEP_SUMMARY": ""},
            cwd=self.folder, capture_output=True, text=True,
        )
        self.assertNotIn("PRIVATE", result.stdout + result.stderr)
        self.assertEqual(result.returncode, 0 if ok else 1)
        return result.stdout + result.stderr

    def test_backend_requires_each_unit_and_integration_report_once(self):
        (self.folder / "coverage.xml").write_text(COVERAGE)
        for area in ("src", "tests"):
            for project in (ROOT / "backend" / area).glob("*/*.csproj"):
                stub = self.folder / area / project.stem / project.name
                stub.parent.mkdir(parents=True)
                stub.touch()
                if area == "tests":
                    (self.folder / f"{project.stem}.trx").write_text(TRX.format(project=project.stem))
        reports = sorted(self.folder.glob("*.trx"))
        self.assertIn(f"{len(reports)} projects", self.run_check(ok=True))
        for report in reports:
            with self.subTest(project=report.stem):
                original = report.read_text()
                report.unlink()
                self.assertIn(report.stem, self.run_check())
                report.write_text(original)
        duplicate = self.folder / "duplicate.trx"
        duplicate.write_text(TRX.format(project="TailorFolio.Mcp.IntegrationTests"))
        self.assertIn("Duplicate", self.run_check())
        duplicate.unlink()
        report = self.folder / "TailorFolio.Api.IntegrationTests.trx"
        original = report.read_text()
        for before, after in (("Passed", "Failed"), ("Passed", "NotExecuted"), ('total="1"', 'total="2"')):
            report.write_text(original.replace(before, after))
            self.run_check()

    def test_angular_rejects_missing_empty_skipped_and_failed_reports(self):
        (self.folder / "angular.json").write_text('{"projects":{"editor":{}}}')
        coverage = self.folder / "coverage/editor"
        coverage.mkdir(parents=True)
        (coverage / "cobertura-coverage.xml").write_text(COVERAGE)
        self.assertIn("Missing", self.run_check("--angular"))
        report = self.folder / "editor.xml"
        report.write_text(JUNIT)
        summary = self.run_check("--angular", ok=True)
        self.assertIn("- editor - 1", summary.splitlines())
        self.assertIn("- editor - 100.0% (1/1)", summary.splitlines())
        (coverage / "cobertura-coverage.xml").write_text(COVERAGE.replace('valid="1"', 'valid="0"'))
        self.assertIn("Invalid coverage", self.run_check("--angular"))
        (coverage / "cobertura-coverage.xml").write_text(COVERAGE)
        for invalid in ("<testsuites/>", JUNIT.replace('tests="1"', 'tests="2"'),
                        JUNIT.replace("</testcase>", "<skipped/></testcase>"),
                        JUNIT.replace("</testcase>", "<failure/></testcase>")):
            report.write_text(invalid)
            self.run_check("--angular")

    def test_artifact_scan_withholds_private_fields_without_echoing_them(self):
        self.assertIn("No XML test artifacts", self.run_check(script="evidence.py"))
        report = self.folder / "failed.trx"
        report.write_text(TRX.format(project="Example").replace("Passed", "Failed"))
        self.run_check(script="evidence.py", ok=True)
        marker = load_fixture()["workspaces"][0]["markers"]["ownerNote"]
        unsafe_path = self.folder / f"{marker}.xml"
        unsafe_path.write_text(JUNIT)
        self.assertNotIn(marker, self.run_check(script="evidence.py"))
        unsafe_path.unlink()
        encoded = f"&#{ord(marker[0])};{marker[1:]}"
        for content in (f"<log>{marker}</log>", f'<case name="{encoded}"/>', "<broken>"):
            report.write_text(content)
            self.assertEqual(self.run_check(script="evidence.py"),
                             "Unsafe or unreadable test report. Withholding artifacts.\n")
