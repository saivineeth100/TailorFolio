"""Load fresh Q01 seeds and check synthetic field markers before sharing test output."""

import json
from pathlib import Path
import sys
from xml.etree import ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
FIXTURE = ROOT / "fixtures/evidence-v1.json"
FIELDS = {"selected", "ownerNote", "manualOnly", "hidden", "unselected"}


def load_fixture(path=FIXTURE):
    # Each case gets its own mutable copy, including nested preferences and event sequences.
    fixture = json.loads(path.read_text(encoding="utf-8"))
    # A missing field or workspace would silently reduce the report scanner's coverage.
    spaces = fixture.get("workspaces", [])
    ids = [space.get("id") for space in spaces]
    if len(ids) != 2 or not all(ids) or ids[0] == ids[1]:
        raise ValueError("Expected two distinct workspaces")
    seen = set()
    for space in spaces:
        markers = space.get("markers", {})
        if not isinstance(markers, dict) or markers.keys() != FIELDS:
            raise ValueError("Incomplete fixture markers")
        for marker in markers.values():
            if not isinstance(marker, str) or not marker.strip() or marker.casefold() in seen:
                raise ValueError("Expected distinct nonempty fixture markers")
            seen.add(marker.casefold())
    return fixture


def check_output(text, workspaces, *, workspace_id=None, audience="report", include_manual=False):
    """Reject forbidden markers. The assistant request in this fixture grants only selected text."""
    allowed = {
        "owner": FIELDS,
        "assistant": {"selected"},
        "recipient": {"selected", "manualOnly"} if include_manual else {"selected"},
        "report": set(),
    }[audience]
    if audience != "report" and workspace_id not in {space["id"] for space in workspaces}:
        raise ValueError("Expected a known workspace")
    normalized = text.casefold()
    for space in workspaces:
        for field, marker in space["markers"].items():
            if space["id"] == workspace_id and field in allowed:
                continue
            if marker.casefold() in normalized:
                raise ValueError(f"Forbidden fixture field in {audience} output")


def check_reports(directories):
    """Scan every XML artifact, including reports from runs that failed before summarization."""
    workspaces = load_fixture()["workspaces"]
    scanned = 0
    for directory in directories:
        for path in directory.rglob("*"):
            if path.suffix not in {".trx", ".xml"} or not path.is_file():
                continue
            check_output(str(path.relative_to(directory)), workspaces)
            # Check the original and the parsed text so XML character references cannot hide a marker.
            raw = path.read_text(encoding="utf-8-sig")
            check_output(raw, workspaces)
            root = ET.fromstring(raw)
            check_output("".join(root.itertext()), workspaces)
            attributes = (value for element in root.iter() for value in element.attrib.values())
            check_output("\n".join(attributes), workspaces)
            scanned += 1
    if not scanned:
        sys.exit("No XML test artifacts found")
    print(f"Checked {scanned} XML artifacts for fixture markers.")


if __name__ == "__main__":
    if len(sys.argv) == 1:
        sys.exit("Supply one or more report directories")
    try:
        check_reports(map(Path, sys.argv[1:]))
    except (OSError, ValueError, ET.ParseError):
        sys.exit("Unsafe or unreadable test report. Withholding artifacts.")
