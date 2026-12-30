"""Enforce the project graph and central version policy from roadmap section 2."""

import re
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
        if name in {"Api.IntegrationTests", "Mcp.IntegrationTests"}:
            allowed = {"Api", "AppHost"}
        elif name == "AppHost":
            allowed = {"Api"}
        require(target in allowed, f"Forbidden reference: {name} -> {target}")
    for ref in project.iter("PackageReference"):
        if ref.get("Include", "").lower().startswith("aspire.hosting"):
            require(name == "AppHost" or name.endswith(".IntegrationTests"),
                    f"Development hosting dependency in {name}")
        for attr in ("Version", "VersionOverride"):
            require(attr not in ref.attrib and ref.find(attr) is None, f"Local {attr} in {name}")
    require(project.find(".//PackageVersion") is None, f"Local package version in {name}")
    require(project.find(".//ManagePackageVersionsCentrally") is None, f"Local CPM policy in {name}")


def negative_checks():
    for name, entry in (
        ("Api", '<ProjectReference Include="../../dev/TailorFolio.AppHost/TailorFolio.AppHost.csproj"/>'),
        ("Api", '<PackageReference Include="Aspire.Hosting.PostgreSQL"/>'),
        ("Domain", '<ProjectReference Include="../TailorFolio.Persistence/TailorFolio.Persistence.csproj"/>'),
        ("Domain", '<PackageReference Include="Example" Version="1.0.0"/>'),
        ("Domain", '<PackageReference Include="Example"><VersionOverride>1.0.0</VersionOverride></PackageReference>'),
    ):
        try:
            verify_project(name, ET.fromstring(f"<Project><ItemGroup>{entry}</ItemGroup></Project>"))
        except ValueError:
            continue
        raise AssertionError(f"Accepted forbidden fixture {entry}")


def check_data_access():
    source = ROOT / "src"
    provider = source / "TailorFolio.Persistence"
    # Keep the provider-specific operations visible even inside the two legacy boundaries.
    limits = {
        provider / "Operations/PostgresOperations.cs": 4,
        # Include creation and removal of the restricted homepage function.
        provider / "Identity/WorkspacePolicies.cs": 8,
    }
    commands = re.compile(
        r"\b(?:FromSql|ExecuteSql|SqlQuery)(?:Raw|Interpolated)?(?:Async)?\b"
        r"|\b(?:NpgsqlCommand|SqlOperation|CreateCommand)\b|\.Sql\s*\("
    )
    for path in source.rglob("*.cs"):
        if {"obj", "bin"}.intersection(path.parts):
            continue
        count = len(commands.findall(path.read_text()))
        require(count <= limits.get(path, 0), f"Use EF Core instead of SQL in {path}")


def main():
    check_data_access()
    negative_checks()
    props = ET.parse(ROOT / "Directory.Build.props")
    packages = ET.parse(ROOT / "Directory.Packages.props")
    require(packages.findtext(".//ManagePackageVersionsCentrally") == "true", "CPM disabled")
    for flag in ("RestorePackagesWithLockFile", "EnableNETAnalyzers", "TreatWarningsAsErrors", "Deterministic"):
        require(props.findtext(f".//{flag}") == "true", f"Missing policy: {flag}")

    expected = set(ALLOWED) | {name + ".UnitTests" for name in ALLOWED}
    expected.update({"Api.IntegrationTests", "Mcp.IntegrationTests", "AppHost"})
    solution = ET.parse(ROOT / "TailorFolio.slnx")
    paths = {ROOT / item.get("Path") for item in solution.iter("Project")}
    require(paths == set(ROOT.glob("*/*/*.csproj")), "Solution membership differs from disk")
    require({p.stem.removeprefix("TailorFolio.") for p in paths} == expected, "Unexpected project set")
    for path in paths:
        name = path.stem.removeprefix("TailorFolio.")
        require(path.with_name("packages.lock.json").is_file(), f"Missing lockfile in {name}")
        project = ET.parse(path)
        if name == "AppHost":
            require(path.parent.parent == ROOT / "dev", "AppHost must stay under dev")
            require(project.findtext(".//IsPublishable") == "false", "AppHost must not be published")
        verify_project(name, project)
    print(f"Verified {len(paths)} projects, central policy and negative fixtures.")


if __name__ == "__main__":
    main()
