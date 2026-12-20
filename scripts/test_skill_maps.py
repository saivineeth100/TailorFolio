"""Regression checks for the checked-in guides and the skill entry points."""

import re
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from urllib.parse import unquote

ROOT = Path(__file__).resolve().parents[1]
SKILLS = Path(".agents/skills")


class NavigationTests(unittest.TestCase):
    def test_relative_links_and_anchors(self):
        pages = [ROOT / "AGENTS.md", ROOT / "README.md", ROOT / "docs/CODEMAP.md"]
        pages.extend((ROOT / SKILLS).rglob("*.md"))
        for page in pages:
            for link in re.findall(r"\]\(([^)]+)\)", page.read_text()):
                if "://" in link:
                    continue
                path, _, anchor = link.partition("#")
                target = (page.parent / unquote(path)).resolve() if path else page
                with self.subTest(page=page.name, link=link):
                    self.assertTrue(target.is_relative_to(ROOT) and target.is_file())
                    if anchor:
                        headings = re.findall(r"^#+ (.+)$", target.read_text(), re.M)
                        self.assertIn(anchor, [h.lower().replace(" ", "-") for h in headings])

    def test_every_indexed_file_has_one_description(self):
        for name, scope in (("tailor-folio", "backend"), ("tailor-folio-angular", "frontend")):
            directory = ROOT / SKILLS / name / "references/tree"
            files = []
            for page in directory.rglob("*.md"):
                for link, note in re.findall(r"\]\(([^)]+)\) — (.+)", page.read_text()):
                    target = (page.parent / unquote(link)).resolve()
                    self.assertNotIn(note.casefold(), ("todo", target.name.casefold()))
                    files.append(target.relative_to(ROOT).as_posix())
            expected = subprocess.check_output(["git", "ls-files", "-z", "--", scope], cwd=ROOT)
            self.assertCountEqual(files, expected.decode().split("\0")[:-1])


class UpdateTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory(dir=ROOT)
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.git("init", "-q")
        self.put("scripts/skill_maps.py", (ROOT / "scripts/skill_maps.py").read_text())
        self.skill = self.root / SKILLS / "tailor-folio"
        self.put(self.skill / "SKILL.md", "# Fixture\n\n<!-- verified-map -->\n<!-- /verified-map -->\n")
        script = SKILLS / "tailor-folio/scripts/structure.py"
        (self.root / script.parent).mkdir()
        shutil.copy(ROOT / script, self.root / script)
        self.guide = self.skill / "references/tree/src/Example.md"
        self.project = Path("backend/src/Example")
        self.put(self.project / "Example.csproj", "<Project/>")
        self.put(self.project / "Catalog/Read.cs", "class Read {}")
        self.git("add", "backend")

    def put(self, name, text):
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text)

    def git(self, *args):
        subprocess.run(["git", *args], cwd=self.root, check=True)

    def check(self, *args, expected=0):
        result = subprocess.run(
            [sys.executable, "-B", self.skill / "scripts/structure.py", self.root, *args],
            cwd=self.root, capture_output=True, text=True,
        )
        self.assertEqual(result.returncode, expected, result.stdout + result.stderr)
        return result.stdout

    def test_staged_rename_addition_and_deletion(self):
        self.check(expected=1)
        self.assertFalse(self.guide.exists())
        self.check("--write", expected=1)
        self.check(expected=1)
        body = self.guide.read_text()
        self.assertIn("- `Catalog/`\n  - [`Read.cs`]", body)
        for note in ("Handles catalog queries.", "Reads the permitted catalog.", "Builds the catalog library."):
            body = body.replace("TODO", note, 1)
        self.guide.write_text(body)
        self.check("--write")
        self.check()
        self.assertEqual(self.guide.read_text(), body)
        self.git("-c", "user.name=Fixture", "-c", "user.email=test@example.invalid", "commit", "-qm", "fixture")
        self.git("mv", self.project / "Catalog/Read.cs", self.project / "List (v1).cs")
        self.check("--write")
        self.assertIn("List%20%28v1%29.cs) — Reads the permitted catalog.", self.guide.read_text())
        self.put(self.project / "New.cs", "class New {}")
        self.check()
        self.git("add", "backend")
        self.assertIn("New.cs", self.check("--write", expected=1))
        self.git("rm", "--cached", "-q", self.project / "New.cs")
        self.check("--write")
        self.assertNotIn("New.cs", self.guide.read_text())
        self.check()

    def test_protects_unrecognized_notes_and_empty_scope(self):
        self.put(self.guide, "Handwritten notes")
        self.check("--write", expected=2)
        self.git("rm", "-qr", "--cached", "backend")
        self.check("--write", expected=2)
        self.assertEqual(self.guide.read_text(), "Handwritten notes")

    def test_rejects_sensitive_files_before_writing(self):
        self.put(self.project / ".env.local", "")
        self.git("add", "-f", self.project / ".env.local")
        self.check("--write", expected=2)
        self.assertFalse(self.guide.exists())


if __name__ == "__main__":
    unittest.main()
