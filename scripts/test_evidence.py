"""Exercise fixture isolation and the output privacy checks used by CI."""

import json
import re
from pathlib import Path
import tempfile
import unittest

from evidence import ROOT, check_output, load_fixture


class WorkspaceTests(unittest.TestCase):
    def setUp(self):
        self.spaces = load_fixture()["workspaces"]

    def test_loading_again_discards_nested_mutations(self):
        original = self.spaces[0]["markers"].copy()
        self.spaces[0]["markers"].clear()
        self.assertEqual(load_fixture()["workspaces"][0]["markers"], original)

    def test_incomplete_or_ambiguous_privacy_markers_fail_closed(self):
        first, second = self.spaces
        markers = second["markers"]
        duplicate = first["markers"]["selected"].lower()
        invalid_cases = {
            "missing workspace": [first],
            "duplicate workspace": [first, {**second, "id": first["id"]}],
            "missing fields": [first, {**second, "markers": {}}],
            "blank marker": [first, {**second, "markers": {**markers, "hidden": " "}}],
            "duplicate marker": [first, {**second, "markers": {**markers, "hidden": duplicate}}],
        }
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "fixture.json"
            for name, spaces in invalid_cases.items():
                path.write_text(json.dumps({"workspaces": spaces}), encoding="utf-8")
                with self.subTest(case=name), self.assertRaises(ValueError):
                    load_fixture(path)

    def test_unknown_workspace_cannot_receive_owner_output(self):
        with self.assertRaisesRegex(ValueError, "known workspace"):
            check_output("public text", self.spaces, workspace_id="unknown", audience="owner")

    def test_output_permissions_in_both_directions(self):
        for space in self.spaces:
            self.check_audiences(space)
            with self.assertRaisesRegex(ValueError, "Forbidden"):
                check_output(
                    space["markers"]["manualOnly"], self.spaces,
                    workspace_id=space["id"], audience="recipient",
                )

    def check_audiences(self, space):
        for audience, allowed in (
            ("report", set()),
            ("owner", space["markers"]),
            ("assistant", {"selected"}),
            ("recipient", {"selected", "manualOnly"}),
        ):
            for source in self.spaces:
                for field, marker in source["markers"].items():
                    with self.subTest(audience=audience, field=field, own=source is space):
                        args = dict(workspace_id=space["id"], audience=audience, include_manual=True)
                        if source is space and field in allowed:
                            check_output(marker, self.spaces, **args)
                        else:
                            with self.assertRaisesRegex(ValueError, "Forbidden"):
                                check_output(marker.lower(), self.spaces, **args)


class AcceptanceCoverageTests(unittest.TestCase):
    """Check stable identifiers and relationships independently of prose and row order."""

    def setUp(self):
        docs = ROOT / "docs"
        self.documents = [(docs / name).read_text(encoding="utf-8") for name in
                          ("01-PRODUCT.md", "02-ARCHITECTURE.md", "05-ROADMAP.md")]
        self.roadmap = self.documents[-1]
        self.tasks = set(re.findall(r"^\|\s*([BEIWQ]\d{2})\b", self.roadmap, re.M))
        self.scenarios = {f"T{i:02}" for i in range(1, 17)}

    def matrix(self, document, *, require_owners=False):
        mapping = {}
        for line in document.splitlines():
            cells = [cell.strip() for cell in line.strip().strip("|").split("|")]
            match = re.match(r"(T\d+)\b", cells[0])
            if not match:
                continue
            case = match[1]
            self.assertNotIn(case, mapping)
            self.assertGreaterEqual(len(cells), 4 if require_owners else 3)
            refs = [item.strip() for item in cells[1].split(",")]
            self.assertEqual(len(refs), len(set(refs)), case)
            mapping[case] = set(refs)
            if require_owners:
                self.assertLessEqual({item.strip() for item in cells[2].split(",")}, self.tasks, case)
            self.assertTrue(cells[-1], case)
        self.assertEqual(set(mapping), self.scenarios)
        return mapping

    def test_all_requirements_have_consistent_scenarios_and_owners(self):
        product, architecture, roadmap = self.documents
        requirements = {f"PR-{i:02}" for i in range(1, 21)}
        self.assertCountEqual(re.findall(r"^###\s+(PR-\d+)\b", product, re.M), requirements)
        expected = self.matrix(product)
        self.assertEqual(set.union(*expected.values()), requirements)
        self.assertEqual(self.matrix(architecture), expected)
        self.assertEqual(self.matrix(roadmap, require_owners=True), expected)

    def test_missing_duplicate_or_unowned_scenario_fails(self):
        row = next(line for line in self.roadmap.splitlines() if line.startswith("| T01 "))
        cells = row.split("|")
        cells[3] = " "
        for replacement in ("", row + "\n" + row, "|".join(cells)):
            with self.assertRaises(AssertionError):
                self.matrix(self.roadmap.replace(row, replacement), require_owners=True)

    def test_each_regression_has_inputs_scenarios_and_verification_owners(self):
        cases = load_fixture()["regressions"]
        ids = {f"R{i:02}" for i in range(1, 6)}
        self.assertCountEqual([case["id"] for case in cases], ids)
        sections = re.split(r"^###\s+4\.\d+\s+(R\d+)\b", self.roadmap, flags=re.M)
        self.assertCountEqual(sections[1::2], ids)
        for case in cases:
            self.assertTrue(case["input"] and case["expect"].strip() and case["scenarios"])
            self.assertLessEqual(set(case["scenarios"]), self.scenarios)
            section = sections[sections.index(case["id"]) + 1]
            owners = re.search(r"Verify in ([^.]+)", section)
            self.assertIsNotNone(owners)
            self.assertLessEqual(set(re.split(r", | and ", owners[1])), self.tasks)
