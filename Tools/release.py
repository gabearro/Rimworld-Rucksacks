"""Build both supported releases, validate their packaged XML/DLLs, and stage only runtime files."""
from pathlib import Path
import argparse
import os
import shutil
import subprocess
import tempfile
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("output", nargs="?", type=Path, default=ROOT / "dist/Rucksacks")
parser.add_argument("--offline", action="store_true", help="Resolve all .NET dependencies from the local NuGet cache.")
args = parser.parse_args()
output = args.output.resolve()
if output.exists():
    raise SystemExit(f"Select a new output directory. {output} already exists.")
output.parent.mkdir(parents=True, exist_ok=True)

def build(project):
    cmd = ["dotnet", "build", project, "-c", "Release", "--nologo", "--no-incremental",
           "-p:DebugType=None", "-p:DebugSymbols=false", "-p:UseAppHost=false", "-p:Deterministic=true"]
    if args.offline:
        cache = os.getenv("NUGET_PACKAGES") or str(Path.home() / ".nuget/packages")
        cmd += ["-p:RestoreSources=" + cache, "-p:NuGetAudit=false"]
    subprocess.run(cmd, check=True, cwd=ROOT)

for proj in [".vscode/mod.csproj", "Rucksacks.1.7.csproj", "Tests/Rucksacks.RegressionTests.csproj"]:
    build(proj)

with tempfile.TemporaryDirectory(prefix=".release-", dir=output.parent) as tmp:
    stage = Path(tmp) / "Rucksacks"
    def include(relative):
        original = ROOT / relative
        target = stage / relative
        target.parent.mkdir(parents=True, exist_ok=True)
        if original.suffix == ".xml":
            ET.parse(original)
        shutil.copyfile(original, target)

    def content(relative, extension):
        items = [p for p in (ROOT / relative).rglob("*" + extension)
                 if p.is_file() and all(not x.startswith(".") for x in p.relative_to(ROOT).parts)]
        if not items:
            raise RuntimeError(f"No {extension} files in {relative}")
        for p in sorted(items):
            include(p.relative_to(ROOT))

    for item in ["About/About.xml", "About/Preview.png", "LoadFolders.xml"]:
        include(item)
    if (ROOT / "About/PublishedFileId.txt").is_file():
        include("About/PublishedFileId.txt")
    content("Textures", ".png")
    for version in ["1.6", "1.7"]:
        include(version + "/Assemblies/Rucksacks.dll")
        for folder in ["Defs", "Languages", "Patches"]:
            content(Path(version) / folder, ".xml")
    subprocess.run(["dotnet", "Tests/bin/Release/net10.0/Rucksacks.RegressionTests.dll",
                    "--check-package", str(stage)], check=True, cwd=ROOT)
    stage.rename(output)
print(f"Verified package at {output}")
