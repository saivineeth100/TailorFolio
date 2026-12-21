"""Check the acceptance plan and fixture contracts independently of product qualification."""

from datetime import datetime, timezone
import re
import unittest

from evidence import FIELDS, ROOT, check_output, load_fixture

DOCS = ROOT / "docs"
REQUIREMENTS = {f"PR-{number:02}" for number in range(1, 21)}
SCENARIOS = {f"T{number:02}" for number in range(1, 17)}
REGRESSIONS = {f"R{number:02}" for number in range(1, 6)}


def scenario_rows(document):
    for line in document.splitlines():
        if re.match(r"^\|\s*T\d+", line):
            yield [cell.strip() for cell in line.strip("|").split("|")]


class AcceptancePlanTests(unittest.TestCase):
    def setUp(self):
        self.product = (DOCS / "01-PRODUCT.md").read_text(encoding="utf-8")
        self.architecture = (DOCS / "02-ARCHITECTURE.md").read_text(encoding="utf-8")
        self.roadmap = (DOCS / "05-ROADMAP.md").read_text(encoding="utf-8")
        self.tasks = set(re.findall(r"^\| ([BEIWQ]\d+) -", self.roadmap, re.MULTILINE))

    def test_requirement_definitions_and_coverage(self):
        headings = re.findall(r"^### (PR-\d+)\. .+", self.product, re.MULTILINE)
        self.assertCountEqual(headings, REQUIREMENTS)
        covered = {req.strip() for _, refs, _ in scenario_rows(self.product) for req in refs.split(",")}
        self.assertEqual(covered, REQUIREMENTS)

    def matrix(self, document, *, roadmap=False):
        mapping = {}
        for row in scenario_rows(document):
            self.assertEqual(len(row), 4 if roadmap else 3)
            name, refs = row[:2]
            case, title = name.split(" - ", 1)
            self.assertTrue(title and row[-1], case)
            self.assertNotIn(case, mapping)
            requirements = [ref.strip() for ref in refs.split(",")]
            self.assertEqual(len(requirements), len(set(requirements)), case)
            self.assertLessEqual(set(requirements), REQUIREMENTS, case)
            if roadmap:
                owners = {task.strip() for task in row[2].split(",")}
                self.assertLessEqual(owners, self.tasks, case)
            mapping[case] = (title, set(requirements))
        self.assertEqual(mapping.keys(), SCENARIOS)
        return mapping

    def test_scenario_mappings_and_owners(self):
        product = self.matrix(self.product)
        self.assertEqual(self.matrix(self.architecture), product)
        self.assertEqual(self.matrix(self.roadmap, roadmap=True), product)
        evidence = {row[0]: row[-1] for row in scenario_rows(self.roadmap)}
        for case, _, result in scenario_rows(self.product):
            self.assertTrue(evidence[case].startswith(result + ". "), case)

    def test_rejects_missing_duplicate_and_unowned_scenarios(self):
        first, second, *others = scenario_rows(self.roadmap)
        unowned = [first[0], first[1], "Z99", first[3]]
        for rows in ([first], [first, first], [unowned, second]):
            document = "\n".join("| " + " | ".join(row) + " |" for row in [*rows, *others])
            with self.subTest(first_rows=rows), self.assertRaises(AssertionError):
                self.matrix(document, roadmap=True)

    def test_regression_seeds_and_verification_tasks(self):
        sections = re.findall(r"^### 4\.\d+ (R\d+) - .+", self.roadmap, re.MULTILINE)
        self.assertCountEqual(sections, REGRESSIONS)
        cases = load_fixture()["regressions"]
        self.assertCountEqual([case["id"] for case in cases], REGRESSIONS)
        for case in cases:
            with self.subTest(regression=case["id"]):
                section = self.roadmap.split(f' {case["id"]} - ', 1)[1].split("\n### ", 1)[0]
                verification = re.search(r"Verify in ([^.]+)\.", section)
                self.assertIsNotNone(verification)
                self.assertLessEqual(set(re.split(", | and ", verification[1])), self.tasks)
                self.assertTrue(case["input"] and case["expect"].strip())
                self.assertTrue(case["scenarios"])
                self.assertLessEqual(set(case["scenarios"]), SCENARIOS)


class WorkspaceTests(unittest.TestCase):
    def setUp(self):
        self.fixture = load_fixture()
        self.spaces = self.fixture["workspaces"]

    def test_reproducible_independent_workspaces(self):
        self.assertEqual(self.fixture["revision"], "v1")
        clock = datetime.fromisoformat(self.fixture["clock"].replace("Z", "+00:00"))
        self.assertEqual(clock.tzinfo, timezone.utc)
        self.assertEqual(self.fixture["locale"], "en-IN")
        self.assertEqual(self.fixture["timeZone"], "Asia/Kolkata")
        self.assertEqual(self.fixture["vocabularyVersion"], 1)
        first, second = self.spaces
        self.assertEqual(first["projectName"], second["projectName"])
        for key in ("id", "ownerId", "displayName", "projectId"):
            self.assertTrue(first[key] and second[key] and first[key] != second[key], key)
        markers = set()
        for space in self.spaces:
            self.assertEqual(space["markers"].keys(), FIELDS)
            for marker in space["markers"].values():
                self.assertTrue(marker.strip() and marker.casefold() not in markers)
                markers.add(marker.casefold())
        first["markers"].clear()
        self.assertEqual(load_fixture()["workspaces"][0]["markers"].keys(), FIELDS)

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
            ("owner", FIELDS),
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
