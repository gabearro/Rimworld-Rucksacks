// Run after the artwork build. All layout coordinates use a 1600 × 900 grid.
// The SVG's output dimensions give a native 2× render including type and linework.
'use strict';
const fs = require('node:fs'), path = require('node:path');
const assert = require('node:assert/strict');
const kit = path.basename(__dirname)==='Source';
const artRoot = process.env.RUCKSACKS_ART || path.resolve(__dirname, kit ? '../../Rucksacks-Complete' : '..');
const out = process.env.RUCKSACKS_GALLERY || path.resolve(__dirname, kit ? '..' : '../Workshop');
const tools = path.join(artRoot, 'Tools');
const {Resvg} = require(path.join(tools, 'node_modules/@resvg/resvg-js'));
const art = require(path.join(tools, 'symbols.json'));
const {sprite,model} = require(path.join(tools, 'fitting.cjs'))(art, require(path.join(tools, 'placements.json')));
const cover = fs.readFileSync(path.join(artRoot, 'Preview/Mod-preview.svg'), 'utf8');
const title = cover.match(/<g id="Wordmark"[^>]*>([\s\S]*?)<\/g>/)[1];
const ridge = cover.split('\n').filter(line=>line.startsWith('<path d="M0 ') && line.includes('V716H0Z')).join('\n');
assert.equal((ridge.match(/<path /g)||[]).length,5,'Cover landscape changed');
assert.equal((cover.match(/fill="#24758c"/g)||[]).length,1,'Check the cover cross');
const C = {ink:'#203539', sep:'#d6cdb6', paper:'#f6f1e4',gold:'#e9bf70', light:'#fff1cd'};
const name = {MedicalCarry:'Medical carry',Triage:'Triage',CryoStasis:'Cryo',PortableShield:'Portable shield',Breaching:'Breaching',Drone:'Drone',Decoy:'Decoy',AutoTurret:'Auto-turret',Mending:'Nanomender',Relay:'Relay'};
const rows = [['MedicalCarry','Triage','CryoStasis','Mending','Relay'],['PortableShield','Breaching','Drone','Decoy','AutoTurret']];
let buf='',serial=0;
function add(t){buf+=t+'\n'}
function rect(x,y,w,h,fill){add('<rect x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'" fill="'+fill+'"/>')}
function group(x,y,s,inner,scaleY=s){add('<g transform="translate('+x+' '+y+') scale('+s+' '+scaleY+')">'+inner+'</g>')}
function text(x,y,label,size,weight=600,anchor='middle',fill=C.ink,font='Avenir Next',space=0){
  add('<text x="'+x+'" y="'+y+'" fill="'+fill+'" font-family="'+font+', Helvetica Neue, Arial, sans-serif" font-size="'+size+'" text-anchor="'+anchor+'" font-weight="'+weight+'" letter-spacing="'+space+'">'+label.replaceAll('&','&amp;').replaceAll('<','&lt;')+'</text>');
}
function lines(x,y,labels,size=48,step=58){labels.forEach((s,i)=>text(x,y+step*i,s,size,600,'middle',C.ink,'Avenir Next'))}
function pack(k,x,y,w,side,body='Male'){
  const id='sym'+(++serial);
  group(x-w/2,y-w/2,w/128,side?model(k,side,body,id):sprite(k,'item',1,id));
}
function gear(k,x,y,w){
  const prefix='item'+(++serial)+'-';
  group(x-w/2,y-w/2,w/256,art[k].replaceAll('id="','id="'+prefix).replaceAll('url(#','url(#'+prefix));
}
function shadow(x,y,rx,h=14){add('<ellipse cx="'+x+'" cy="'+y+'" rx="'+rx+'" ry="'+h+'" fill="#1e302b" opacity=".22"/>')}
function chevrons(x,y,scale,fill=C.gold){group(x,y,scale,'<path d="M0 -34L34 0L0 34M34 -34L68 0L34 34" stroke-linecap="square" stroke-width="15" stroke-linejoin="miter" fill="none" stroke="'+fill+'"/>')}
function header(head){
  rect(0,0,1600,900,C.paper);
  rect(0,0,1600,142,C.ink);
  group(55,40,.61,title);
  chevrons(531,70,.51);
  text(1543,94,head,61,700,'end',C.light);
}
function footer(note){
  rect(0,790,1600,110,C.ink);
  text(800,862,note,47,600,'middle',C.light);
}
function save(file,head,draw){
  buf='';serial=0;header(head);draw();
  const svg='<svg xmlns="http://www.w3.org/2000/svg" width="3200" height="1800" viewBox="0 0 1600 900" stroke-linecap="round" stroke-linejoin="round">\n'+buf+'</svg>\n';
  const expectedCrosses = [2,4,0,0,0,2][Number(file.slice(0,2))-1];
  assert.equal((svg.match(/fill="#24758c"/g)||[]).length,expectedCrosses,file+' medical markings');
  assert.ok(!/<image[ >]/.test(svg),file+' must contain vector art only');
  fs.mkdirSync(path.join(out,'Source/Vectors'),{recursive:true});
  fs.mkdirSync(path.join(out,'Gallery'),{recursive:true});
  fs.writeFileSync(path.join(out,'Source/Vectors',file+'.svg'),svg);
  const png=new Resvg(svg,{font:{loadSystemFonts:true},shapeRendering:2,textRendering:2}).render().asPng();
  assert.equal(png.readUInt32BE(16),3200);
  assert.equal(png.readUInt32BE(20),1800);
  assert.ok(png.length<1024*1024,file+' is over the image size budget');
  fs.writeFileSync(path.join(out,'Gallery',file+'.png'),png);
  console.log(file, Math.round(png.length/1024)+' KiB');
}
save('01-All-ten-rucksacks','All ten rucksacks',()=>{
  rows.forEach((row,i)=>{
    const y=298+i*368;
    row.forEach((k,j)=>{
      const x=194+303*j;
      shadow(x,y+102,102,12);
      pack(k,x,y,265);
      text(x,y+177,name[k],48,700,'middle',C.ink,'Avenir Next Condensed',0.35);
    });
  });
  rect(58,516,1484,3,C.sep);
});
function scene(){
  rect(0,141,1600,346,C.ink);
  group(0,45,1.25,ridge,.65);
  rect(0,510,1600,390,C.paper);
}
function three(file,head,notes,end){
  save(file,head,()=>{
    scene();
    notes.forEach(([k,copy,dir,body],i)=>{
      const x=270+530*i;
      if(i) rect(x-265,556,3,200,C.sep);
      pack(k,x+(dir==='east'?139:120),336,300,dir,body);
      shadow(x-111,457,94,12);
      pack(k,x-111,351,263);
      text(x,588,name[k],57,700);
      lines(x,662,copy,48,58);
    });
    footer(end);
  });
}
three('02-Rescue','Getting your pawns home',[
  ['MedicalCarry',['Carry a pawn.','Keep shooting.'],'east','Male'],
  ['Triage',['Stabilize allies','within 7 tiles.'],'north','Female'],
  ['CryoStasis',['Freeze a pawn','to stop bleeding.'],'east','Thin']
], 'Draft a passenger who can still fight and they can shoot too.');
function pair(file,head,info,render,note){
  save(file,head,()=>{
    scene();
    render();
    rect(798,554,4,202,C.sep);
    info.forEach(([k,copy],i)=>{
      const x=400+800*i;
      const deployed = {PortableShield:'Portable shield', Decoy:'Target decoy', Breaching:'Breaching charge', Drone:'Kamikaze drone'};
      text(x,588,deployed[k],57,700);
      lines(x,662,copy,48,58);
    });
    footer(note);
  });
}
pair('03-Shield-and-decoy','Cover and decoys',[
 ['PortableShield',['Unfold three tiles of cover.','Right-click to pack it up.']],
 ['Decoy',['Launch it to draw fire.','Dismiss it or let it expire.']]
],()=>{
  shadow(158,443,108);pack('PortableShield',158,325,289);
  chevrons(318,326,.49,C.light);
  shadow(564,401,188);gear('DeployedPortableShield',564,333,429);
  shadow(991,443,113);pack('Decoy',991,325,296);
  chevrons(1176,326,.49,C.light);
  shadow(1374,456,110);gear('DeployedDecoy',1374,320,312);
},'Folded up, the shield still protects your back.');
pair('04-Charges-and-drones','Charges and drones',[
 ['Breaching',['Stick it on a wall or door.','Arm it or pack it back up.']],
 ['Drone',['It explodes on impact','or if it gets shot down.']]
],()=>{
  shadow(152,435,104);pack('Breaching',152,316,282);
  chevrons(313,327,.45,C.light);
  shadow(447,425,65);gear('BreachingCharge',447,327,208);
  shadow(655,435,91);gear('DeployedBreachingCharge',655,325,244);
  shadow(966,435,105);pack('Drone',966,316,286);
  chevrons(1124,327,.45,C.light);
  shadow(1251,422,60);gear('DroneRucksackReloadPod',1251,322,211);
  shadow(1459,431,84);gear('KamikazeDrone',1459,298,246);
},'The fuse lasts 5 seconds. Each pod holds 3 drones.');
three('05-Turret-repairs-and-relay','Guns, repairs and a radio',[
 ['AutoTurret',['Mount a gun.','It fires on its own.'],'east','Male'],
 ['Mending',['Use steel and fabric','to repair worn gear.'],'north','Female'],
 ['Relay',['Aim faster.','Shoot straighter.'],'east','Female']
],'Keep your shooters within 12 tiles of the relay.');
save('06-Crafting','Where do I make them?',()=>{
  const data=[
    ['Complex clothing','Either tailoring bench',['MedicalCarry','Triage']],
    ['Machining','Machining table',['PortableShield','Drone','Decoy','AutoTurret','DroneRucksackReloadPod']],
    ['IEDs','Machining table',['Breaching']],
    ['Microelectronics','Machining table',['Mending','Relay']],
    ['Cryptosleep casket','Fabrication bench',['CryoStasis']]
  ];
  rect(0,142,1600,85,'#dcd3b9');
  for(const [x,txt] of [[51,'Research'],[533,'Workbench'],[1023,'Rucksacks and supplies']]) text(x,201,txt,43,700,'start',C.ink);
  data.forEach(([tech,bench,parts],i)=>{
    const y=294+134*i;
    if(i>0)rect(55,y-68,1490,2,C.sep);
    text(51,y+16,tech,44,700,'start');
    text(533,y+16,bench,44,600,'start');
    parts.forEach((k,j)=>k.endsWith('Pod')?gear(k,1072+j*109,y,108):pack(k,1072+j*109,y,115));
  });
});
fs.copyFileSync(path.join(artRoot,'Preview/Mod-preview.png'),path.join(out,'Cover.png'));
