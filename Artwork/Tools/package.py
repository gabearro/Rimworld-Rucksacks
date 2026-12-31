"""Package original mod textures separately from drawing tools and local review pages."""
from pathlib import Path
import os
import zipfile

root = Path(__file__).resolve().parents[1]
os.chdir(root)


def package(name, entries, prefix=""):
    with zipfile.ZipFile(name, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for relative, source in sorted(entries.items()):
            assert not relative.is_absolute() and ".." not in relative.parts
            assert source.is_file() and not source.name.startswith(".")
            z.write(source, prefix + relative.as_posix())
    with zipfile.ZipFile(name) as z:
        assert z.testzip() is None
        assert len(z.namelist()) == len(set(z.namelist())) == len(entries)
        for relative, source in entries.items():
            assert z.read(prefix + relative.as_posix()) == source.read_bytes()
        print(name, len(entries), "files", Path(name).stat().st_size, "bytes")


textures = set(Path("Textures").rglob("*.png")) | {Path("About/Preview.png")}
assert len(textures) == 47
package("Rucksacks-updated-art.zip", {path: path for path in textures})
sources = set(Path("Vectors").rglob("*.svg")) | set(Path("Extras/West").glob("*.png"))
assert len(sources) == 66
sources.update(Path("Tools", s) for s in (
    "draw.js", "render.cjs", "gear.js", "export.js", "fitting.cjs", "captures.cjs",
    "package.json", "package-lock.json", "verify.cjs", "check_art.py", "run.sh",
    "sheet.cjs", "gallery.cjs", "viewer.html", "preview.cjs", "placements.json", "package.py"
))
sources.update(f for f in Path("Preview").glob("*")
               if f.suffix in (".png", ".svg", ".tsv", ".html") and not f.name.startswith("."))
sources.update({Path("README.md"), Path("Cover.svg")})
sources.update(Path("Tools/Capture", n) for n in ("About/About.xml", "Capture.cs", "Capture.csproj", "README.md"))
bundle = {path: path for path in sources | textures}
# Preserve those composed views so labels can be edited without running the game.
for page in ("02-Rescue.png", "05-Turret-repairs-and-relay.png"):
    local = Path("Workshop/Gallery") / page
    published = Path("../docs") / page[3:]
    if local.is_file() or published.is_file():
        bundle[local] = local if local.is_file() else published
package("Rucksacks-vector-sources.zip", bundle, "Rucksacks-Art/")
