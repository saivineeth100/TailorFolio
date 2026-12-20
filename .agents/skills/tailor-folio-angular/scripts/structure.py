"""Compare this skill's map with an explicitly selected TailorFolio Git index."""
import argparse
import hashlib
import json
import re
import subprocess
from collections import defaultdict
from pathlib import Path, PurePosixPath

SIDE = "frontend"
BASE = Path(__file__).resolve().parents[1]
START = "<!-- verified-map -->"
END = "<!-- /verified-map -->"
BANNER = "<!-- managed by scripts/structure.py -->"
IGNORED = {".git", ".angular", "node_modules", "bin", "obj", "dist", "coverage",
           "TestResults", ".vs", ".idea", ".cache", "artifacts", ".venv"}
EMPTY = "No verified " + SIDE + " projects or files yet."

def run(root, *args):
    return subprocess.check_output(["git", "-C", str(root), *args])

def tracked(root, prefix):
    paths = run(root, "ls-files", "--cached", "-z", "--", prefix).decode().split("\0")
    paths = sorted(set(p for p in paths if p and not IGNORED.intersection(PurePosixPath(p).parts)))
    for path in paths:
        if re.search(r"[\x00-\x1f`<>]|(^|/)\.env($|\.)|\.(pem|pfx|key|p12)$", path, re.I):
            raise SystemExit("Review sensitive or unsupported filenames before updating the map.")
    return paths

def projects(root, paths):
    result = {}
    for path in paths:
        p = PurePosixPath(path)
        if SIDE == "backend" and p.suffix == ".csproj":
            result.setdefault(str(p.parent), []).append(p.stem)
        if SIDE == "frontend" and p.name == "angular.json":
            cfg = json.loads(run(root, "show", ":" + path).decode("utf-8-sig"))
            for name, data in cfg.get("projects", {}).items():
                sub = PurePosixPath(data["root"])
                if sub.is_absolute() or ".." in sub.parts:
                    raise SystemExit("Review the workspace project root.")
                directory = str(p.parent / sub)
                if any(x.startswith(directory + "/") for x in paths):
                    result.setdefault(directory, []).append(name)
    return {key: ", ".join(sorted(names)) for key, names in result.items()}

def render(root, paths):
    roots = projects(root, paths)
    groups = defaultdict(list)
    for path in paths:
        owner = next((str(d) for d in PurePosixPath(path).parents if str(d) in roots), "")
        groups[owner].append(path)
    links, files = [], {}
    for owner, members in sorted(groups.items()):
        title = roots.get(owner, "Workspace files")
        if re.search(r"[^\w., @/+:-]", title):
            raise SystemExit("Review unsupported project name.")
        key = hashlib.sha256(owner.encode()).hexdigest()[:16] if owner else "workspace"
        detail = BASE / "references" / ("inventory-" + key + ".md")
        label = (title + " · " + owner) if owner else title
        links.append("- [" + title + "](references/" + detail.name + ")" +
                     (" · `" + owner + "/`" if owner else "") + " · " + str(len(members)) + " files")
        files[detail] = BANNER + "\n# " + label + "\n\n" + "".join("- `" + p + "`\n" for p in members)
    main = BASE / "SKILL.md"
    original = main.read_text()
    if original.count(START) != 1 or original.count(END) != 1:
        raise SystemExit("Invalid map markers.")
    files[main] = original.split(START)[0] + START + "\n" + ("\n".join(links) or EMPTY) + "\n" + END + original.split(END)[1]
    return files

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path, help="Absolute path to the verified application repository")
    parser.add_argument("--scope", default=SIDE, help="Verified relative folder inside the repository")
    parser.add_argument("--write", action="store_true")
    parser.add_argument("--allow-empty", action="store_true")
    args = parser.parse_args()
    root = args.root.resolve()
    scope = PurePosixPath(args.scope)
    if not args.root.is_absolute() or scope.is_absolute() or ".." in scope.parts or not scope.parts:
        parser.error("Use an absolute Git root and a relative subfolder.")
    if Path(run(root, "rev-parse", "--show-toplevel").decode().strip()).resolve() != root:
        parser.error("Select the actual Git root.")
    prefix = ":(top,literal)" + str(scope) + "/"
    if run(root, "ls-files", "-u", "--", prefix):
        parser.error("Resolve index conflicts before updating the map.")
    paths = tracked(root, prefix)
    if not paths and not args.allow_empty:
        parser.error("Empty scope. Confirm removal before using --allow-empty.")
    files = render(root, paths)
    old = {p for p in (BASE / "references").glob("inventory-*.md") if p.read_text().startswith(BANNER)}
    changes = {p: data for p, data in files.items() if not p.exists() or p.read_text() != data}
    stale = old.difference(files)
    for p in sorted(stale):
        print("Obsolete", p.name)
    for p in sorted(changes):
        if p != BASE / "SKILL.md" and p.exists() and p not in old:
            parser.error("Unexpected existing detail file.")
        print("Changed", p.name)
    if args.write:
        for p, data in changes.items():
            p.write_text(data)
        for p in stale:
            p.unlink()
    print(SIDE, len(paths), "indexed paths")
    if (changes or stale) and not args.write:
        raise SystemExit(1)

if __name__ == "__main__":
    main()
