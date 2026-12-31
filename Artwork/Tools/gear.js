// The same painted parts drive the pack, inventory and field versions.
function separateCharge(installed){
 group('case',()=>{
  s('M44 28H84L91 36V89L84 99H44L37 89V36Z','694b35');
  p('M44 28H84L91 36V79L85 86H43L37 79V36Z','@umber');
  p('M44 28H84L90 35H38Z','ab805a');
  pair(()=>s('M36 49H43V75H36L33 71V53Z','5f605a'));
 });
 if(installed)group('extended-clamps',()=>{
  pair(()=>{
   s('M34 43H41V82H34L29 78V47Z','545650');
   p('M34 43H41V75H29V47Z','85827a');
   box(31,56,10,12,1,'4c4a43');
  });
 });
 chargeFace();
 if(installed){
  group('status',()=>{
   oval(64,39,5.6,5.6,'393835');
   oval(64,39,3.8,3.8,'b95342');
  });
 }
}
function standingDecoy(){
 group('tripod',()=>{
  line('M64 91V138','5a5d58',8,true);
  pair(()=>{
   line('M57 94L32 133','555955',9,true);
   line('M53 102L35 128','8d8e86',5);
  });
  s('M48 86H80V98L74 104H54L48 98Z','413f34');
  p('M48 86H80V98H48Z','967851');
  p('M60 111H68V133H60Z','81837e');
 });
 receiver();
 s('M78 40L89 38V52H81Z','515449');
 decoyCore();
}
function shieldWall(){
 // Original folded plate at the centre, hinged wings reach the other two cells.
 group('support',()=>{
  s('M-51 49L-43 38H171L179 49V83L169 92H-41L-51 83Z','414634');
  p('M-51 66H179V82H-51Z','64654c');
  pair(()=>{
   s('M-39 82H-19V100H-39Z','575a46');
   p('M-39 88H-19V95H-39Z','938260');
  });
  s('M25 42L33 35H95L103 42V87L92 94H36L25 87Z','515440');
  pair(()=>p('M31 39H39V84H31Z','a08458'));
 });
 group('side-plates',()=>{
  pair(()=>{
   s('M-52 42L-43 32H15L23 38V80L16 88H-43L-52 79Z','8a887b');
   p('M-52 42L-43 32H15L23 38V74L16 80H-44L-52 74Z','@shell');
   p('M-52 42L-43 32H15L21 37H-38Z','eee7d4');
   p('M-52 61H23V67H-52Z','827e70');
   p('M-35 45H6L3 53H-35Z','56594e');
  });
 });
 group('hinges',()=>{
  pair(()=>{
   s('M17 37H29V84H17Z','41463e');
   box(17,40,12,17,1,'86867e');
   box(17,68,12,13,1,'86867e');
  });
 });
 armorFace();
}
function reloadPod(){
 group('pod-casing',()=>{
  // The carry handle and the open-sided frame stay visible when the pod is on the ground.
  line('M46 39V12Q46 8 50 8H78Q82 8 82 12V39','606359',6,true);
  line('M48 9H80','91948a',3);
  s('M38 43H90V89L85 94H43L38 89Z','41453d');
  p('M38 45H90V56H38Z','62655a');
  pair(()=>{
   s('M33 59H40V79H30V62Z','585e53');
   p('M33 59H40V68H30V62Z','8a8b81');
   p('M38 84H51V90H41L38 87Z','757872');
  });
 });
 droneRack();
}
function airborneDrone(){
 // The central tube unfolds its olive frame and four rotor arms.
 group('rotor-arms',()=>{
  for(let corner of [0,90,180,270]){
   group('arm',()=>{
    line('M55 50L34 29','44483b',12,true);
    line('M55 48L34 27','7c805c',7);
    oval(32,27,13.5,13.5,'474d47',true);
    oval(32,27,10,10,'30332f');
    p('M23 23L25 19L41 31L39 35Z','797d76');
    oval(32,27,4.5,4.5,'aaaca0');
   },'rotate('+corner+' 64 59)')
  }
 });
 group('frame',()=>{
  s('M50 41L57 32H71L78 41L82 57L78 75L70 86H58L50 75L46 57Z','454a3a');
  p('M50 41L57 32H71L78 41L82 57L76 69H52L46 57Z','@canvas');
 });
 droneTube(0);
 group('restraint',()=>{
  p('M48 63L64 67L80 63L78 74L64 79L50 74Z','75734c');
  magazineLatch();
 },'translate(0 -3)');
}
const equipment=[
 // File, display label, drawing, desired extent and ink in exported pixels.
 ['BreachingCharge','Breaching charge',()=>separateCharge(false),210,10.6],
 ['DeployedBreachingCharge','Deployed charge',()=>separateCharge(true),211,10.6],
 ['DeployedDecoy','Target decoy',standingDecoy,216,9.3],
 ['DeployedPortableShield','Portable shield',shieldWall,238,4.7],
 ['DroneRucksackReloadPod','Drone reload pod',reloadPod,213,10.8],
 ['KamikazeDrone','Deployed drone',airborneDrone,216,9.0]
];
function objectFile([name,label,draw,length,outline]){
 view='equipment';icon=false;
 function sketch(weight){
  a=u='';grad=new Map();serial=0;thick=weight;draw();
  return (grad.size?'<defs>\n'+[...grad.values()].join('\n')+'\n</defs>\n':'')+'<g id="Silhouette">\n'+u+'</g>\n<g id="Equipment">\n'+a+'</g>\n';
 }
 const probe=str=>bbox(raster(doc('',str,320,'-96 -96 320 320'),1280)).map((n,i)=>n/4-(i<2?96:0));
 const extent=([x,y,w,h])=>Math.max(w,h);
 const base=extent(probe(sketch(3)))-6;
 const shapes=sketch(outline*base/(length-2*outline));
 const [x,y,w,h]=probe(shapes),z=length/Math.max(w,h);
 const dx=128-(x+w/2)*z,dy=128-(y+h/2)*z;
 const inner='<g transform="translate('+nice(dx)+' '+nice(dy)+') scale('+nice(z)+')">\n'+shapes+'</g>\n';
 const file='Things/Rucksacks/'+name,svg=doc(label,inner),r=raster(svg,1024);
 save(path.join(out,'Vectors',file+'.svg'),svg);
 save(path.join(out,'Textures',file+'.png'),down(r));
 symbols[name]=inner;
 console.log(name,bbox(r).map(q=>q/4).join(' '));
}
for(const type of equipment)objectFile(type);
fs.writeFileSync(path.join(__dirname,'symbols.json'),JSON.stringify(symbols));
