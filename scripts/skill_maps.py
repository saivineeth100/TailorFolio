"""Build each skill's linked Markdown tree from Git, keeping explanations in Markdown."""

import argparse
import json
import os
import re
import subprocess
from collections import defaultdict
from pathlib import Path
from urllib.parse import quote, unquote

START, END = "<!-- verified-map -->", "<!-- /verified-map -->"
MARKER = "<!-- skill file map -->"
TODO = "TODO"
IGNORED = {".git", ".angular", "node_modules", "bin", "obj", "dist", "coverage",
           "TestResults", ".vs", ".idea", ".cache", "artifacts", ".venv", "__pycache__"}


def git(root, *args):
    return subprocess.check_output(["git", "-C", root, *args]).decode("utf-8-sig")


def indexed_files(root, scope):
    prefix = f":(top,literal){scope}/"
    if git(root, "ls-files", "-u", "--", prefix):
        raise ValueError("Resolve index conflicts before updating the map.")
    files = []
    for name in git(root, "ls-files", "--cached", "-z", "--", prefix).split("\0"):
        path = Path(name)
        if not name or IGNORED.intersection(path.parts):
            continue
        if re.search(r"[\x00-\x1f`<>\\]|(^|/)\.env($|\.)|\.(pem|pfx|key|p12)$", name, re.I):
            raise ValueError("Review sensitive or unsupported filenames before updating the map.")
        files.append(path)
    return files


def project_groups(root, side, paths):
    projects = set()
    for path in paths:
        if side == "backend" and path.suffix == ".csproj":
            projects.add(path.parent)
        elif side == "frontend" and path.name == "angular.json":
            config = json.loads(git(root, "show", ":" + path.as_posix()))
            for project in config["projects"].values():
                sub = Path(project["root"])
                if sub.is_absolute() or ".." in sub.parts:
                    raise ValueError("Unsafe Angular project root.")
                projects.add(path.parent / sub)

    groups = defaultdict(list)
    for path in paths:
        owner = next((folder for folder in path.parents if folder in projects), None)
        groups[owner].append(path)
    return groups


def read_guides(root, directory):
    """The link target identifies the source even when different folders share a filename."""
    summaries, notes = {}, {}
    for page in directory.rglob("*.md"):
        lines = page.read_text(encoding="utf-8").splitlines()
        if (page.resolve() != page or len(lines) < 5 or lines[0] != MARKER
                or not lines[1].startswith("# ") or lines[2]):
            raise ValueError(f"Refusing to replace an unknown page: {page}")
        summaries[page] = lines[3].strip()
        for line in lines[4:]:
            if not line or re.fullmatch(r" *- `[^`]+/`", line):
                continue
            match = re.fullmatch(r" *- \[`[^`]+`\]\(([^)]+)\) — (.*)", line)
            if not match:
                raise ValueError(f"Unexpected Markdown in {page}: {line}")
            path = Path(os.path.normpath(page.parent / unquote(match[1]))).relative_to(root)
            if path in notes:
                raise ValueError(f"Duplicate description for {path}")
            notes[path] = match[2].strip()
    return summaries, notes


def carry_renames(root, scope, notes):
    """Carry a note only when Git recognizes a move within this skill's scope."""
    changes = git(root, "diff", "--cached", "--find-renames", "--diff-filter=R",
                  "--name-status", "-z", "--", f":(top,literal){scope}/")
    fields = iter(changes.split("\0")[:-1])
    for _status, old, new in zip(fields, fields, fields, strict=True):
        if Path(old) in notes:
            notes.setdefault(Path(new), notes[Path(old)])


def tree(entries):
    """Emit one directory bullet per shared path segment, then its indented children."""
    previous = ()
    for path, text in sorted(entries):
        folders = path.parts[:-1]
        for i, folder in enumerate(folders):
            if folders[:i + 1] != previous[:i + 1]:
                yield "  " * i + f"- `{folder}/`"
        yield "  " * len(folders) + "- " + text
        previous = folders


def link(page, target, name, note):
    href = quote(Path(os.path.relpath(target, page.parent)).as_posix())
    return f"[`{name}`]({href}) — {note}"


def update(root, skill, side, scope, paths, write):
    directory = skill / "references" / "tree"
    main = skill / "SKILL.md"
    original = main.read_text(encoding="utf-8")
    if original.count(START) != 1 or original.count(END) != 1 or original.index(END) < original.index(START):
        raise ValueError("Invalid skill map markers.")
    summaries, notes = read_guides(root, directory)
    carry_renames(root, scope, notes)
    pages, index, missing = {}, [], []

    for owner, members in project_groups(root, side, paths).items():
        relative = owner.relative_to(scope) if owner else Path("workspace")
        page = directory / f"{relative.as_posix()}.md"
        if page in pages or page.resolve() != page:
            raise ValueError(f"Ambiguous or unsafe map path: {page}")
        summary = summaries.get(page) or TODO
        if summary.startswith(TODO):
            missing.append(page.relative_to(root))
        title = f"`{owner}/`" if owner else f"Shared files in `{scope}/`"
        label = f"{owner.name}/" if owner else "Shared files"
        index.append((relative, link(main, page, label, summary)))

        entries = []
        for path in members:
            note = notes.get(path) or TODO
            if note.startswith(TODO):
                missing.append(path)
            entries.append((path.relative_to(owner or scope), link(page, root / path, path.name, note)))
        pages[page] = "\n".join([MARKER, f"# {title}", "", summary, "", *tree(entries), ""])

    body = f"- `{scope}/`\n" + "\n".join("  " + row for row in tree(index))
    if not index:
        body = f"No tracked files in `{scope}/`."
    pages[main] = original.split(START)[0] + START + "\n" + body + "\n" + END + original.split(END)[1]
    stale = summaries.keys() - pages.keys()
    changes = {p: data for p, data in pages.items()
               if not p.exists() or p.read_text(encoding="utf-8") != data}
    for page in sorted(changes):
        print("Changed", page.relative_to(root))
        if write:
            page.parent.mkdir(parents=True, exist_ok=True)
            page.write_text(changes[page], encoding="utf-8")
    for page in sorted(stale):
        print("Obsolete", page.relative_to(root))
        if write:
            page.unlink()
    for path in missing:
        print("Describe", path)
    print(f"{side}: {len(paths)} indexed files, {len(index)} guides, {len(missing)} missing descriptions")
    return bool(missing or (not write and (changes or stale)))


def main(side, skill):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path, help="Absolute application repository path")
    parser.add_argument("--scope", type=Path, default=Path(side))
    parser.add_argument("--write", action="store_true")
    parser.add_argument("--allow-empty", action="store_true")
    args = parser.parse_args()
    root, scope = args.root.resolve(), args.scope
    if not args.root.is_absolute() or not scope.parts or scope.is_absolute() or ".." in scope.parts:
        parser.error("Use an absolute Git root and a relative subfolder.")
    if Path(git(root, "rev-parse", "--show-toplevel").strip()).resolve() != root:
        parser.error("Select the actual Git root.")
    if root not in skill.parents or scope.name != side:
        parser.error(f"Run the project skill in its own repository for the {side} folder.")
    try:
        paths = indexed_files(root, scope)
        if not paths and not args.allow_empty:
            parser.error("Empty scope. Confirm removal before using --allow-empty.")
        failed = update(root, skill, side, scope, paths, args.write)
    except ValueError as error:
        parser.error(str(error))
    raise SystemExit(int(failed))
