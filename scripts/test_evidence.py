"""Exercise fixture isolation and the output privacy checks used by CI."""

import json
from pathlib import Path
import tempfile
import unittest

from evidence import check_output, load_fixture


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
