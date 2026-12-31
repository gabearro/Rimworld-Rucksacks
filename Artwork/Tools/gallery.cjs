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
const {PNG} = require(path.join(tools,'node_modules/pngjs'));
const {execFileSync} = require('node:child_process');
const shots = process.env.RUCKSACKS_SHOTS;
const art = require(path.join(tools, 'symbols.json'));
const {sprite} = require(path.join(tools, 'fitting.cjs'))(art);
const cover = fs.readFileSync(path.join(artRoot, 'Preview/Mod-preview.svg'), 'utf8');
const title = cover.match(/<g id="Wordmark"[^>]*>([\s\S]*?)<\/g>/)[1];
// The original ridge belongs to the six guide illustrations.
const ridge = `<path d="M0 200L145 232L217 209L363 249L492 222L701 248L894 193L1006 229L1100 189L1280 228V716H0Z" fill="#43594f"/>
<path d="M0 280L183 246L414 321L538 295L719 324L900 265L1046 289L1280 245V716H0Z" fill="#708269"/>
<path d="M0 383L112 331L222 314L400 363L581 338L719 385L902 335L1073 318L1280 382V716H0Z" fill="#9c9f79"/>
<path d="M0 500L274 488L595 511L980 495L1280 507V716H0Z" fill="#b5ac87"/>
<path d="M0 607L267 596L501 612L655 607L1069 595L1280 631V716H0Z" fill="#958e6b"/>`;
const C = {ink:'#203539', sep:'#d6cdb6', paper:'#f6f1e4',gold:'#e9bf70', light:'#fff1cd'};
const name = {MedicalCarry:'Medical carry',Triage:'Triage',CryoStasis:'Cryo',PortableShield:'Portable shield',Breaching:'Breaching',Drone:'Drone',Decoy:'Decoy',AutoTurret:'Auto-turret',Mending:'Nanomender',Relay:'Relay'};
// Keep the index in the same left-to-right order as the four illustrated pages.
const rows = [['MedicalCarry','Triage','CryoStasis','PortableShield','Decoy'],['Breaching','Drone','AutoTurret','Mending','Relay']];
let buf='',serial=0,topic=null,explainer=false;
function add(t){buf+=t+'\n'}
function rect(x,y,w,h,fill){add('<rect x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'" fill="'+fill+'"/>')}
function group(x,y,s,inner,scaleY=s){add('<g transform="translate('+x+' '+y+') scale('+s+' '+scaleY+')">'+inner+'</g>')}
function text(x,y,label,size,weight=600,anchor='middle',fill=C.ink,font='Avenir Next',space=0){
  if(explainer && y>142){
    assert.ok(topic,'Gameplay copy must belong to a single rucksack: '+label);
    const owner=[
      [/passenger|carry a pawn/i,'MedicalCarry'],
      [/allies within 7 tiles|6 charges/i,'Triage'],
      [/frostbite|freeze a pawn/i,'CryoStasis'],
      [/folded shield|3 tiles of cover/i,'PortableShield'],
      [/decoy|30 seconds/i,'Decoy'],
      [/after (?:arming|you arm)|fuse|breaching charge|5 seconds/i,'Breaching'],
      [/reload pod|drone|shot down|pod holds/i,'Drone'],
      [/spare gun|gun back/i,'AutoTurret'],
      [/steel and fabric|clothes and armour/i,'Mending'],
      [/12 tiles|aim faster/i,'Relay']
    ];
    for(const [phrase,key] of owner) if(phrase.test(label))assert.equal(topic,key,label);
  }
  add('<text x="'+x+'" y="'+y+'" fill="'+fill+'" font-family="'+font+', Helvetica Neue, Arial, sans-serif" font-size="'+size+'" text-anchor="'+anchor+'" font-weight="'+weight+'" letter-spacing="'+space+'">'+label.replaceAll('&','&amp;').replaceAll('<','&lt;')+'</text>');
}
function lines(x,y,labels,size=48,step=58){labels.forEach((s,i)=>text(x,y+step*i,s,size,600,'middle',C.ink,'Avenir Next'))}
function pack(k,x,y,w){
  const id='sym'+(++serial);
  group(x-w/2,y-w/2,w/128,sprite(k,'item',1,id));
}
// The only raster layers are clothed pawns captured in RimWorld with the actual
// rucksacks equipped. Position every pixel on the 2x output grid.
function shot(data,x,y,w,h,tag){
  add('<image xmlns:xlink="http://www.w3.org/1999/xlink" id="'+tag+'" x="'+x/2+'" y="'+y/2+'" width="'+w/2+'" height="'+h/2+'" xlink:href="data:image/png;base64,'+data.toString('base64')+'"/>');
}
function equipped(file,k,dir,body,x){
  const key=k+'_'+body+'_'+dir;
  if(!shots){
    // Reuse the equipped pawn and its backdrop from the composed gallery.
    // This lets contributors edit labels without distributing game assets.
    const name=kit ? file : file.slice(3);
    const saved=kit ? path.resolve(__dirname,'../Gallery',name+'.png')
      : [path.resolve(artRoot,'../docs',name+'.png'),path.join(artRoot,'Workshop/Gallery',file+'.png')]
        .find(p=>fs.existsSync(p));
    assert.ok(saved && fs.existsSync(saved),'Supply RUCKSACKS_SHOTS or the published gallery for '+file);
    const full=PNG.sync.read(fs.readFileSync(saved));
    assert.equal(full.width,3200);assert.equal(full.height,1800);
    const left=2*(x+3), top=330, width=482, height=644;
    const frame=new PNG({width,height});
    PNG.bitblt(full,frame,left,top,width,height,0,0);
    shot(PNG.sync.write(frame),left,top,width,height,'ingame-'+key);
    return;
  }
  const bytes=execFileSync(process.env.MAGICK_BIN || 'magick',[
    path.join(shots,'Gallery',key+'.png'),'-trim','+repage','-filter','Lanczos',
    '-resize','422x536>','-strip','-define','png:exclude-chunks=all','PNG32:-'
  ]);
  const {width:w,height:h,data}=PNG.sync.read(bytes);
  assert(w>240 && h>=490,'Unexpected capture bounds for '+key);
  const left=Math.round((x+122)*2-w/2),base=918;
  let min=w,max=0;
  for(let i=0;i<w;i++) if(data[4*((h-16)*w+i)+3]>127){ min=Math.min(min,i);max=Math.max(max,i); }
  assert(max>min,'Missing pawn in '+key);
  shadow((left+(min+max)/2)/2,base/2-2,Math.max(56,Math.min(83,(max-min)*.36)),12);
  shot(bytes,left,base-h,w,h,'ingame-'+key);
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
function save(file,head,draw){
  buf='';serial=0;explainer=/^0[2-5]-/.test(file);header(head);draw();
  const svg='<svg xmlns="http://www.w3.org/2000/svg" width="3200" height="1800" viewBox="0 0 1600 900" stroke-linecap="round" stroke-linejoin="round">\n'+buf+'</svg>\n';
  const expectedCrosses = [2,2,0,0,0,2][Number(file.slice(0,2))-1];
  assert.equal((svg.match(/fill="#24758c"/g)||[]).length,expectedCrosses,file+' medical markings');
  const expectedPawns=/^(02|05)-/.test(file)?3:0;
  assert.equal((svg.match(/<image /g)||[]).length,expectedPawns);
  assert.equal((svg.match(/id="ingame-/g)||[]).length,expectedPawns);
  assert.equal((svg.match(/xlink:href="data:image\/png;base64,/g)||[]).length,expectedPawns);
  fs.mkdirSync(path.join(out,'Source/Vectors'),{recursive:true});
  fs.mkdirSync(path.join(out,'Gallery'),{recursive:true});
  fs.writeFileSync(path.join(out,'Source/Vectors',file+'.svg'),svg);
  let png=new Resvg(svg,{font:{loadSystemFonts:true},shapeRendering:2,textRendering:2}).render().asPng();
  assert.equal(png.readUInt32BE(16),3200);
  assert.equal(png.readUInt32BE(20),1800);
  const rgba=explainer?PNG.sync.read(png):null;
  if(explainer){
    // Leave at least 14 logical pixels of unobstructed space around each rule.
    const splits=expectedPawns?[535,1065]:[800];
    for(const mid of splits)for(let y=1022;y<1800;y++)for(const side of [-1,1]){
      for(let dx=8;dx<34;dx++){
        const at=4*(y*3200+mid*2+side*dx);
        if(rgba.data[at]!==246||rgba.data[at+1]!==241||rgba.data[at+2]!==228)
          throw Error(file+' content is too close to a panel boundary at '+mid+', '+y/2);
      }
    }
  }
  if(expectedPawns){
    assert.ok(!rgba.data.some((v,i)=>i%4===3 && v!==255));
    const rgb=PNG.sync.write(rgba,{colorType:2,deflateLevel:9,deflateStrategy:0});
    assert.ok(PNG.sync.read(rgb).data.equals(rgba.data),'Lossless comparison failed');
    if(rgb.length<png.length)png=rgb;
  }
  assert.ok(png.length<1000000,file+' is over the image size budget');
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
// A vertical divider runs through the art and copy. No shared gameplay captions.
function panel(k,draw){
  topic=k;
  add('<g id="topic-'+k+'">');
  draw();
  add('</g>');
  topic=null;
}
function divider(x){
  rect(x-4,141,8,369,C.ink);
  rect(x-3,510,6,390,'#c7bea9');
}
function three(file,head,topics){
  save(file,head,()=>{
    scene();
    topics.forEach(([k,copy,dir,body,detail],i)=>{
      const x=270+530*i;
      panel(k,()=>{
        equipped(file,k,dir,body,x);
        shadow(x-111,457,94,12);
        pack(k,x-111,351,263);
        text(x,582,name[k],56,700);
        lines(x,646,copy,48,55);
        rect(x-55,737,110,4,'#ba9c61');
        lines(x,797,detail,47,55);
      });
    });
    divider(535);divider(1065);
  });
}
three('02-Rescue','Getting your pawns home',[
  ['MedicalCarry',['Carry a pawn and','keep shooting.'],'east','Male',['Drafted passengers','can shoot too.']],
  ['Triage',['Stabilize bleeding','allies within 7 tiles.'],'north','Female',['Refill all 6 charges','with medicine.']],
  ['CryoStasis',['Freeze a pawn to','stop the bleeding.'],'east','Thin',['You get one use.','Expect frostbite.']]
]);
function pair(file,head,topics){
  save(file,head,()=>{
    scene();
    topics.forEach(([k,title,summary,detail,draw],i)=>{
      const x=400+800*i;
      panel(k,()=>{
        draw();
        text(x,585,title,58,700);
        lines(x,651,summary,48,55);
        rect(x-60,742,120,4,'#ba9c61');
        if(k==='Drone'){
          gear('DroneRucksackReloadPod',899,818,134);
          text(1270,797,detail[0],46);
          text(1270,852,detail[1],46,700);
        }else if(k==='Breaching'){
          text(x,797,detail[0],48);
          text(x,852,detail[1],48,700);
        }else lines(x,797,detail,48,55);
      });
    });
    divider(800);
  });
}
pair('03-Shield-and-decoy','Cover and decoys',[
  ['PortableShield','Portable shield',['Unfold it for 3 tiles of cover.','Right-click to pack it up.'],['The folded shield reduces','damage from shots to the back.'],()=>{
    shadow(158,443,108);pack('PortableShield',158,325,289);
    chevrons(318,326,.49,C.light);
    shadow(564,401,188);gear('DeployedPortableShield',564,333,429);
  }],
  ['Decoy','Target decoy',['Launch a decoy to draw fire','away from your pawns.'],['The decoy lasts up to 30 seconds.','The pack recharges on its own.'],()=>{
    shadow(991,443,113);pack('Decoy',991,325,296);
    chevrons(1176,326,.49,C.light);
    shadow(1374,456,110);gear('DeployedDecoy',1374,320,312);
  }]
]);
pair('04-Charges-and-drones','Charges and drones',[
  ['Breaching','Breaching charge',['Attach a charge to a structure.','Right-click to arm or repack it.'],['The charge explodes','5 seconds after you arm it.'],()=>{
    shadow(199,446,111);pack('Breaching',199,326,300);
    chevrons(380,326,.56,C.light);
    shadow(597,452,113);gear('DeployedBreachingCharge',597,322,305);
  }],
  ['Drone','Kamikaze drone',['The drone explodes on impact','or if it’s shot down.'],['Deploy one drone at a time.','Each pod holds 3 drones.'],()=>{
    shadow(995,452,112);pack('Drone',995,322,301);
    chevrons(1181,326,.56,C.light);
    shadow(1397,450,105);gear('KamikazeDrone',1397,310,300);
  }]
]);
three('05-Turret-repairs-and-relay','Guns, repairs and a radio',[
  ['AutoTurret',['Mount a spare gun.','It fires on its own.'],'east','Male',['Take the gun back','when you need it.']],
  ['Mending',['Load the pack with','steel and fabric.'],'north','Female',['It fixes your pawn’s','clothes and armour.']],
  ['Relay',['Keep shooters within','12 tiles of the relay.'],'east','Female',['They’ll aim faster','and hit more often.']]
]);
save('06-Crafting','Where do I make them?',()=>{
  const data=[
    ['Complex clothing','Either tailoring bench',['MedicalCarry','Triage']],
    ['Machining','Machining table',['PortableShield','Drone','AutoTurret','Decoy','DroneRucksackReloadPod']],
    ['IEDs','Machining table',['Breaching']],
    ['Microelectronics','Machining table',['Mending','Relay']],
    ['Cryptosleep casket','Fabrication bench',['CryoStasis']]
  ];
  const narrow='Avenir Next Condensed';
  rect(0,142,1600,82,'#dcd3b9');
  for(const [x,txt] of [[32,'Research'],[435,'Workbench'],[877,'Rucksacks and supplies']])text(x,200,txt,45,700,'start',C.ink);
  let y=224;
  data.forEach(([tech,bench,parts],i)=>{
    const h=parts.length>2 ? 236 : 110, mid=y+h/2;
    panel(parts[0]+'Recipe',()=>{
      if(i%2===1)rect(0,y,1600,h,'#ebe5d5');
      text(32,mid+16,tech,47,700,'start',C.ink,narrow);
      text(435,mid+16,bench,46,600,'start',C.ink,narrow);
      parts.forEach((k,j)=>{
        const x=903+(j%2)*397,cy=parts.length>2?mid-76+Math.floor(j/2)*76:mid;
        const pod=k==='DroneRucksackReloadPod';
        if(pod)gear(k,x,cy,81);else pack(k,x,cy,81);
        text(x+55,cy+15,pod?'Drone reload pod':name[k],45,600,'start',C.ink,narrow);
      });
    });
    if(i>0)rect(0,y-1,1600,2,'#c7bea9');
    y+=h;
  });
  assert.equal(y,900);
  for(const x of [410,841])rect(x,142,3,758,'#c7bea9');
});
fs.copyFileSync(path.join(artRoot,'Preview/Mod-preview.png'),path.join(out,'Cover.png'));
