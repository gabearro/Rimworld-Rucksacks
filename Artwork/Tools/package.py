"""Write a PNG-only archive for the mod and a portable source bundle. Never modify the original backup."""
from pathlib import Path
import zipfile,os
root=Path(__file__).resolve().parents[1]
os.chdir(root)
def package(name,entries,prefix=""):
 with zipfile.ZipFile(name,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=9)as z:
  for path in sorted(entries):
   assert path.is_file()and not path.name.startswith('.')
   z.write(path,prefix+path.as_posix())
 with zipfile.ZipFile(name)as z:
  assert z.testzip() is None
  assert len(z.namelist())==len(set(z.namelist()))==len(entries)
  for path in entries:assert z.read(prefix+path.as_posix())==path.read_bytes()
  print(name,len(entries),'files',Path(name).stat().st_size,'bytes')
textures=set(Path('Textures').rglob('*.png'))|{Path('About/Preview.png')}
assert len(textures)==47
package('Rucksacks-updated-art.zip',textures)
source_files=set(Path('Vectors').rglob('*.svg'))|set(Path('Extras/West').glob('*.png'))
assert len(source_files)==66
source_files.update(Path('Tools',s)for s in ('draw.js','gear.js','export.js','fitting.cjs','package.json','package-lock.json','verify.cjs','check_art.py','run.sh','sheet.cjs','gallery.cjs','viewer.html','preview.cjs','placements.json','package.py'))
source_files.update(f for f in Path('Preview').glob('*')if f.suffix in ('.png','.svg','.tsv','.html') and not f.name.startswith('.'))
source_files.add(Path('README.md'))
package('Rucksacks-vector-sources.zip',source_files|textures,'Rucksacks-Art/')
