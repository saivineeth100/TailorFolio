"""Enforce the project graph and central version policy from roadmap section 2."""

from pathlib import Path
from xml.etree import ElementTree as ET

ROOT = Path(__file__).resolve().parents[1] / "backend"
ALLOWED = {
    "Contracts": set(),
    "Domain": set(),
    "ResumeEngine": {"Domain"},
    "Application": {"Domain", "ResumeEngine"},
    "Infrastructure": {"Application", "Domain"},
    "Persistence": {"Application", "Domain"},
    "Api": {"Contracts", "Application", "Persistence", "Infrastructure", "Mcp", "Public"},
    "Mcp": {"Contracts", "Application"},
    "Public": {"Contracts", "Application"},
    "Worker": {"Application"},
    "RenderWorker": {"Contracts"},
}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def verify_project(name, project):
    for ref in project.iter("ProjectReference"):
        target = Path(ref.get("Include").replace("\\", "/")).stem.removeprefix("TailorFolio.")
        allowed = ALLOWED.get(name, {name.split(".")[0]})
        if name == "Mcp.IntegrationTests":
            allowed = {"Api"}
        require(target in allowed, f"Forbidden reference: {name} -> {target}")
    for ref in project.iter("PackageReference"):
        for attr in ("Version", "VersionOverride"):
            require(attr not in ref.attrib and ref.find(attr) is None, f"Local {attr} in {name}")
    require(project.find(".//PackageVersion") is None, f"Local package version in {name}")
    require(project.find(".//ManagePackageVersionsCentrally") is None, f"Local CPM policy in {name}")


def negative_checks():
    for entry in (
        '<ProjectReference Include="../TailorFolio.Persistence/TailorFolio.Persistence.csproj"/>',
        '<PackageReference Include="Example" Version="1.0.0"/>',
        '<PackageReference Include="Example"><VersionOverride>1.0.0</VersionOverride></PackageReference>',
    ):
        try:
            verify_project("Domain", ET.fromstring(f"<Project><ItemGroup>{entry}</ItemGroup></Project>"))
        except ValueError:
            continue
        raise AssertionError(f"Accepted forbidden fixture {entry}")


def main():
    negative_checks()
    props = ET.parse(ROOT / "Directory.Build.props")
    packages = ET.parse(ROOT / "Directory.Packages.props")
    require(packages.findtext(".//ManagePackageVersionsCentrally") == "true", "CPM disabled")
    for flag in ("RestorePackagesWithLockFile", "EnableNETAnalyzers", "TreatWarningsAsErrors", "Deterministic"):
        require(props.findtext(f".//{flag}") == "true", f"Missing policy: {flag}")

    expected = set(ALLOWED) | {name + ".UnitTests" for name in ALLOWED}
    expected.update({"Api.IntegrationTests", "Mcp.IntegrationTests"})
    solution = ET.parse(ROOT / "TailorFolio.slnx")
    paths = {ROOT / item.get("Path") for item in solution.iter("Project")}
    require(paths == set(ROOT.glob("*/*/*.csproj")), "Solution membership differs from disk")
    require({p.stem.removeprefix("TailorFolio.") for p in paths} == expected, "Unexpected project set")
    for path in paths:
        name = path.stem.removeprefix("TailorFolio.")
        require(path.with_name("packages.lock.json").is_file(), f"Missing lockfile in {name}")
        verify_project(name, ET.parse(path))
    print(f"Verified {len(paths)} projects, central policy and negative fixtures.")


if __name__ == "__main__":
    main()
