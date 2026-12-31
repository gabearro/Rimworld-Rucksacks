"""Validate shared vector components and the mod's requested texture paths, without writing the game."""
from pathlib import Path
import xml.etree.ElementTree as ET
import sys, re, json, os, struct, base64

root=Path(__file__).resolve().parents[1]
def normalize(e):
 attrs=tuple(sorted((k,v)for k,v in e.attrib.items()if k!='id'))
 return e.tag,attrs,tuple(normalize(i)for i in e)
def part(svg,key):
 nodes=[el for el in svg.iter() if re.fullmatch(re.escape(key)+r'-\d+',el.get('id',''))]
 if len(nodes)!=1:raise ValueError((key,len(nodes)))
 return nodes[0]
def painted(node,doc):
 ids=set(re.findall(r'url\(#([\w-]+)\)',ET.tostring(node,encoding='unicode')))
 paints=tuple(sorted((el.get('id'),normalize(el))for el in doc.iter()if el.get('id')in ids))
 return normalize(node),paints
def front(k,v):
 n=k+'Rucksack'
 if v=='item':return root/'Vectors'/'Things'/'Rucksacks'/(n+'.svg')
 return root/'Vectors'/'Things'/'Pawn'/'Humanlike'/'Apparel'/'Rucksacks'/n/(n+'_'+v+'.svg')
def item(n):return root/'Vectors'/'Things'/'Rucksacks'/(n+'.svg')
def family(k,name,piece):
 target=ET.parse(item(name))
 for pose in ['north','item']:
  source=ET.parse(front(k,pose))
  assert painted(part(source,piece),source)==painted(part(target,piece),target),(k,name,piece)
 print(k,'matches',name,'on',piece)
def validate():
 # The back panel faces the pawn. Only the exposed faces carry medical markings.
 for k in ('MedicalCarry','Triage'):
  markers=[front(k,v) for v in ('north','east','item')]+[root/'Vectors'/'West'/(k+'Rucksack_west.svg')]
  for svg in markers:
   assert svg.read_text().count('fill="#24758c"')==1,('Check the blue medical cross',svg)
  assert '#24758c' not in front(k,'south').read_text()
 print('Medical carry and triage use the same blue cross in each marked view')
 for k,name,piece in [
  ('Breaching','BreachingCharge','shaped-charge'),
  ('Breaching','DeployedBreachingCharge','shaped-charge'),
  ('Decoy','DeployedDecoy','receiver'),('Decoy','DeployedDecoy','emitter'),
  ('PortableShield','DeployedPortableShield','folding-armor'),
  ('Drone','DroneRucksackReloadPod','three-drone-rack')]:
  family(k,name,piece)
 drone=ET.parse(item('KamikazeDrone'))
 for pose in ['north','item']:
  carrier=ET.parse(front('Drone',pose))
  tubes=[e for e in carrier.iter()if re.fullmatch(r'drone-\d+',e.get('id',''))]
  assert len(tubes)==3 and painted(tubes[1],carrier)==painted(part(drone,'drone'),drone)
  latch=list(part(carrier,'three-drone-rack'))[-2:]
  assert [normalize(n) for n in latch]==[normalize(n)for n in list(part(drone,'restraint'))[-2:]]
 print('Drone matches KamikazeDrone on center tube and latch')
 for svg in list((root/'Vectors').rglob('*.svg'))+list((root/'Preview').glob('*.svg')):
  tree=ET.parse(svg);seen=set();refs=set()
  for e in tree.iter():
   tag=e.tag.split('}')[-1]
   if tag=='image':
    assert svg.parent==root/'Preview' and svg.stem in ('On-pawn','At-64px','Deployment','Mod-preview')
    uri=e.get('{http://www.w3.org/1999/xlink}href','')
    assert uri.startswith('data:image/png;base64,')
    graphic=base64.b64decode(uri.split(',',1)[1],validate=True)
    expected=(256,256)
    if svg.stem=='Mod-preview':
     expected={'Background':(1672,941),'RimWorldCapture':(2560,1440)}[e.get('id')]
    assert graphic[:8]==bytes.fromhex('89504e470d0a1a0a') and struct.unpack_from('>II',graphic,16)==expected
    continue
   assert tag in {'svg','title','g','path','circle','rect','ellipse','stop','defs','linearGradient','radialGradient','text'},(svg,tag)
   if 'Vectors' in svg.parts:assert tag!='text' and tree.getroot().get('viewBox')=='0 0 256 256'
   if e.get('id'):
    assert e.get('id') not in seen,(svg,e.get('id'))
    seen.add(e.get('id'))
   for attr in e.attrib.values():
    assert 'NaN' not in attr and 'Infinity' not in attr
    refs.update(re.findall(r'url\(#([\w-]+)\)',attr))
  assert refs<=seen,(svg,refs-seen)
  if 'Vectors' in svg.parts:assert {'Equipment','Silhouette'}<=seen
 cover=(root/'About'/'Preview.png').read_bytes()
 assert cover==(root/'Preview'/'Mod-preview.png').read_bytes()
 assert struct.unpack_from('>II',cover,16)==(1600,900) and len(cover)<1000000
 assert (root/'Preview'/'Mod-preview.svg').read_bytes()==(root/'Cover.svg').read_bytes()
 print('The rescue cover matches the master and renders at 1600 × 900')
 pngs={p.relative_to(root) for p in (root/'Textures').rglob('*.png')}
 assert len(pngs)==46 and len(list((root/'Vectors').rglob('*.svg')))==56
 return pngs
def checkmod(base,pngs):
 for v in ['1.6','1.7']:
  xml=ET.parse(base/v/'Defs'/'RucksackDefs.xml');requested=set()
  for d in xml.findall('ThingDef'):
   path=d.findtext('apparel/wornGraphicPath','')
   if '/Rucksacks/' in path:
    requested.update(Path('Textures')/(path+'_'+side+'.png') for side in ['east','north','south'])
   for tex in ('graphicData/texPath','uiIconPath'):
    f=d.findtext(tex,'')
    if f.startswith('Things/Rucksacks/'):requested.add(Path('Textures')/(f+'.png'))
   if d.findtext('defName')=='Rucksack_DeployedPortableShield':
    assert d.findtext('size','').replace(' ','')=='(3,1)'and d.findtext('graphicData/drawSize','').replace(' ','')=='(3,3)'
  assert requested<=pngs, requested-pngs
  assert pngs-requested<={Path('Textures/Things/Rucksacks/BreachingCharge.png')},pngs-requested
  print(v,len(requested),'paths in definitions,',len(pngs-requested),'additional images')
 for rel in pngs | {Path('About/Preview.png')}:
  assert (base/rel).read_bytes()==(root/rel).read_bytes(),rel
 assert {p.relative_to(base)for p in (base/'Textures').rglob('*.png')}==pngs
 print(base,'matches all 47 files')
if __name__=='__main__':
 pngs=validate()
 for directory in sys.argv[1:]:checkmod(Path(directory),pngs)
