// Original rucksack illustrations. The working grid is 128 units across.
// Draw a black backing for each solid, then paint all the faces in a second group.
// This gives one continuous outside contour, with colour boundaries inside.
const fs=require('node:fs'),path=require('node:path');
const {Resvg}=require('@resvg/resvg-js'),{PNG}=require('pngjs');
const save=(p,v)=>{fs.mkdirSync(path.dirname(p),{recursive:true});fs.writeFileSync(p,v)};
const out=path.resolve(__dirname,'..');
const packs=[
 ['MedicalCarry','Medical carry',medical,90,81,12],
 ['Triage','Triage',triage,73,71,10],
 ['CryoStasis','Cryostasis',cryo,79,75,12],
 ['Mending','Nanomender',mending,76,71,11],
 ['Relay','Relay',relay,89,87,9],
 ['Breaching','Breaching',breach,80,74,13],
 ['PortableShield','Portable shield',shield,86,80,12],
 ['AutoTurret','Auto-turret',turret,90,84,10],
 ['Drone','Drone carrier',drone,83,78,11],
 ['Decoy','Decoy',decoy,84,81,12]
];
// Linear or radial shading is limited to broad material changes.
const inks={
 frame:['626061','a3a29d','777674'], tan:['927150','b5956f','9a7956'],
 canvas:['61634c','72745b','595c46'], brass:['916d47','aa8359','795b42'],
 darkcloth:['464b3c','5d614d','494d3f'], warmgrey:['736e62','8f897e','6b665f'],
 slate:['545957','6b6f6a','494f4c'], ceramic:['bdb39d','ded8c4','c5bda9'],
 shell:['cbc3ae','e0d9c6','d5ccb2'], tank:['558e99','92ced0','5ba7b0'],
 cell:['487a7d','66a4a7','588a8b'], steel:['797a78','a9a9a6','696a68'],
 wire:['444542','616158','46473f'], umber:['72553c','88654a','644b36'],
 clay:['926d50','a88466','805c43']
};
let a,u,grad,view,icon,thick,serial;
const colour=c=>c[0]==='@'?gradient(c.slice(1)):c==='none'?'none':'#'+c;
function gradient(k){
 const id='paint-'+k;
 if(!grad.has(k)){
  if(k==='optic'){
   grad.set(k,'<radialGradient id="'+id+'" cx="46%" cy="42%" r="62%"><stop stop-color="#bf6654"/><stop offset="1" stop-color="#723733"/></radialGradient>');
  }else{
   const colors=inks[k];if(!colors)throw Error(k);
   grad.set(k,'<linearGradient id="'+id+'" x1="0%" y1="0%" x2="100%" y2="0%">'+colors.map((c,i)=>'<stop offset="'+i/(colors.length-1)+'" stop-color="#'+c+'"/>').join('')+'</linearGradient>')
  }
 }
 return 'url(#'+id+')'
}
function group(id,fn,tx=''){
 const gs='<g'+(tx?' transform="'+tx+'"':'');
 a+=gs+' id="'+id+'-'+(++serial)+'">\n';u+=gs+'>\n';fn();a+='</g>\n';u+='</g>\n';
}
function pair(fn){fn();group('other-side',fn,'translate(128 0) scale(-1 1)')}
function el(tag,params,c,solid=false,lw=0){
 const start='<'+tag+' '+params;
 if(solid)u+=start+' fill="'+(lw?'none':'#000000')+'" stroke="#000000" stroke-width="'+(2*thick+lw)+'"/>\n';
 a+=start+(lw?' fill="none" stroke="'+colour(c)+'" stroke-width="'+lw+'"':' fill="'+colour(c)+'"')+'/>\n';
}
const p=(d,c)=>el('path','d="'+d+'"',c);                   // inside face
const s=(d,c)=>el('path','d="'+d+'"',c,true);              // outside piece
const line=(d,c,w,b=false)=>el('path','d="'+d+'"',c,b,w);
const box=(x,y,w,h,r,c,b=false)=>el('rect','x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'" rx="'+r+'"',c,b);
const oval=(x,y,rx,ry,c,b=false)=>el('ellipse','cx="'+x+'" cy="'+y+'" rx="'+rx+'" ry="'+ry+'"',c,b);
// Darker shade of the game's medical blue for contrast on unbleached cloth.
const medicalBlue='24758c';
const cross=(x,y,r)=>{const a=r/3;p('M'+(x-a)+' '+(y-r)+'h'+2*a+'v'+2*a+'h'+2*a+'v'+2*a+'h-'+2*a+'v'+2*a+'h-'+2*a+'v-'+2*a+'h-'+2*a+'v-'+2*a+'h'+2*a+'Z',medicalBlue)};
const side=()=>view==='east', back=()=>view==='south';
function medical(){
 // A folding litter. The continuous metal runners curve under the seat.
 if(side()){
  group('litter',()=>{
   s('M54 31L74 28Q79 28 79 35V91L71 97H48L45 90Z','6f563e');
   p('M54 31L73 29V76L46 84Z','@tan');
   s('M48 44L66 42V65L43 68V51Z','ded0b6');
   cross(55,55,8);
   line('M70 31V88Q70 93 64 93H46','767572',9,true);
   line('M69 31V86Q69 91 64 91H47','a5a29b',4);
   box(63,65,14,9,1,'88603c');
  });return;
 }
 group('canvas',()=>{
  s('M36 34Q38 27 47 27H81Q90 27 92 34L95 94L85 101H43L33 94Z','765938');
  p('M36 34Q38 27 47 27H81Q90 27 92 34L94 78Q64 90 34 78Z','@tan');
 });
 group('carrier-frame',()=>{
  pair(()=>{
   s('M29 33H38V89L45 97V101H34L29 94Z','@frame');
   box(28,66,12,10,1,'896545',true);
  });
  s('M39 88Q64 94 89 88L86 98Q64 106 42 98Z','85613f');
 });
 if(back()){
  p('M44 37Q64 33 84 37L88 89Q64 95 40 89Z','644e39');
  pair(()=>p('M42 28H53L49 90L38 87Z','a68660'));
 }else{
  group('rescue-flap',()=>{
   p('M39 36Q64 30 89 36L87 64Q64 73 41 64Z','896a4d');
   p('M39 33Q64 27 89 33L87 60Q64 69 41 60Z','@shell');
   cross(64,47,12);
  });
 }
}
function triage(){
 if(side()){
  s('M50 44Q53 32 67 34L78 37L80 88L74 94H46L43 88Z','55543e');
  p('M50 44Q53 32 67 34L78 37L77 74H46Z','@canvas');
  s('M46 41Q57 35 65 38L62 62L42 61Z','@shell');
  cross(54,50,8);
  s('M44 63H64V90L59 94H44Q39 92 39 85V69Z','aba690');
  p('M44 63H64V83Q49 87 39 81V69Z','dad3bf');
  box(66,52,10,23,3,'887b67');
  box(66,52,10,8,2,'a76252');return;
 }
 if(back())pair(()=>s('M36 68H62V96H39Q33 96 33 90V75Z','858374'));
 group('satchel',()=>{
  s('M33 53Q35 34 50 34H78Q93 34 95 53L98 85L91 94H37L30 85Z','@canvas');
  p('M30 74H98V85L91 94H37L30 85Z','4d503f');
  pair(()=>{
   s('M28 52H38V82H25V61Z','b9b3a5');
   box(28,48,10,10,2,'945547',true);
   p('M25 69H38V82H25Z','69634e');
  });
 });
 if(back()){
  p('M46 39Q64 35 82 39L86 88H42Z','424638');
  pair(()=>p('M41 37H51L43 85L34 82Z','8f805c'));
 }else{
  group('medical-pockets',()=>{
   pair(()=>{
    s('M36 68H62V96H39Q33 96 33 90V75Z','a29e8d');
    p('M36 68H62V85Q49 90 33 85V75Z','d2cdbd');
   });
   p('M39 39Q64 32 89 39L87 64Q64 73 41 64Z','@shell');
   cross(64,52,12);
  })
 }
}
function cryo(){
 // Insulated cylinder with a recessed coolant window. Two gas bottles sit in a saddle.
 if(side()){
  group('insulation',()=>{
   s('M52 34L56 28H76L82 35V91L74 100H50L43 92V43Z','746955');
   p('M56 28H76L82 35V83L73 91H50V43Z','a08b69');
   s('M45 37H58V89H43L38 81V46Z','454c49');
   p('M38 46L43 41H55V78L50 84H42L38 78Z','@tank');
  });
  group('gas-bottle',()=>{
   s('M61 43L68 38L76 43V89L68 94L61 89Z','@steel');
   box(59,50,19,9,1,'786349');
   box(59,79,19,9,1,'786349');
   p('M56 28H76L82 35H54Z','b5a080');
  });
  return;
 }
 group('pressure-case',()=>{
  s('M42 34L49 25H79L86 34L94 78L88 95L78 102H50L40 95L34 78Z','74654e');
  p('M42 34L49 25H79L86 34L94 78L84 86H44L34 78Z','@tan');
  pair(()=>{
   s('M30 46L36.5 40L43 46V84L36.5 90L30 84Z','@steel');
   box(28,50,16,8,1,'775f47',true);box(28,75,16,8,1,'775f47',true);
  });
 });
 if(back()){
  p('M47 29H81L85 87L78 95H50L43 87Z','554f43');
  p('M52 34H76L79 80H49Z','6a6457');
 }else{
  group('coolant',()=>{
   s('M51 25H77V34L84 42V84L76 93V100H52V93L44 84V42L51 34Z','494b47');
   p('M51 25H77V35H51ZM52 91H76V100H52Z','@frame');
   p('M49 46L55 39H73L79 46V78L73 86H55L49 78Z','@tank');
   p('M49 46L55 39H73L79 46Q64 41 49 46Z','aedcda');
   p('M49 76Q64 83 79 76L73 86H55Z','497e89');
  });
 }
}
function mending(){
 // Exposed reel with a broad diagonal return winding, in a forked repair cradle.
 if(side()){
  group('repair-unit',()=>{
   s('M53 39L72 32L82 41V87L68 94H49L43 82Z','454b46');
   p('M53 39L72 32L82 41L80 73L48 74Z','747568');
   s('M46 41H64L63 84H42L38 73V55Z','484c49');
   p('M44 50H59V76H43L40 70V57Z','@cell');
   p('M41 54L59 59V65L40 59ZM40 64L59 69V74L40 69Z','8eb4a8');
   p('M63 43L72 39V82L63 86Z','9a825d');
   s('M43 40H62V48H39ZM39 77H62V85H43Z','91928b');
  });return;
 }
 if(back())s('M38 40Q64 28 90 40V48L83 52V77L90 81V89Q64 98 38 89V81L45 77V52L38 48Z','555854');
 group('housing',()=>{
  s('M35 46L42 39H86L93 46Q104 67 95 83L85 92H43L33 83Q24 67 35 46Z','424942');
  p('M35 46L42 39H86L93 46L93 78L84 86H44L35 78Z','@slate');
  pair(()=>{
   s('M30 51L42 45V85L30 78Z','817358');
   p('M30 51L42 45V66L30 70Z','a48c63');
  })
 });
 if(back()){
  p('M39 47L48 39H80L89 47L82 86H46Z','3c433f');
  p('M46 46H82L78 69H50Z','595e59');return;
 }
 group('nanite-spool',()=>{
  s('M38 40Q64 28 90 40V48L83 52V77L90 81V89Q64 98 38 89V81L45 77V52L38 48Z','393f3d');
  p('M45 47Q64 41 83 47V80Q64 88 45 80Z','@cell');
  p('M45 51Q65 58 83 61V67Q62 64 45 57ZM45 62L83 72V77L45 68Z','92b5aa');
  p('M38 40Q64 28 90 40V47Q64 40 38 47ZM38 81Q64 90 90 81V89Q64 98 38 89Z','@steel');
  oval(64,39,12,2.8,'545a55');
 });
}
function relay(){
 const flip=back()?'translate(128 0) scale(-1 1)':'';
 group('antenna',()=>{
  if(side()){
   line('M63 47L62 22','4d524e',6,true);
   box(58,21,8,8,2,'797d75',true);
  }else{
   line('M86 46L88 21','4d524e',6,true);
   box(84,19,8,8,2,'797d75',true);
  }
 },flip);
 if(side()){
  s('M54 43L77 39L83 51L78 96L55 102L46 94L44 65Z','@darkcloth');
  p('M54 43L77 39L83 51L53 54Z','777964');
  s('M44 51L60 47V90L45 92L38 87V60Z','535856');
  p('M40 65L52 62V79L40 83Z','6cabad');
  p('M61 46L71 43L70 98L60 100Z','978159');return;
 }
 group('radio',()=>{
  s('M34 52L40 40H88L94 52L97 91L87 101H41L31 91Z','45493c');
  p('M34 52L40 40H88L94 52L97 88L64 94L31 88Z','@canvas');
  pair(()=>p('M42 41H51L46 94L36 91Z','a18a62'));
 });
 if(back()){
  p('M49 47H79L82 87L64 92L46 87Z','464a3d');
  p('M44 65H84V73H44Z','686755');return;
 }
 group('transmitter',()=>{
  p('M47 50L51 44H77L81 50V88L75 94H53L47 88Z','393e3b');
  p('M47 50L51 44H77L81 50V61H47ZM47 86H81L75 94H53Z','676962');
  box(54,50,20,5,0,'313733');
  pair(()=>box(52,64,9,18,1,'71abad'));
 });
}
function breach(){
 if(side()){
  group('charge-case',()=>{
   s('M53 36L74 32L83 38V85L73 96H52L44 83Z','654733');
   p('M53 36L74 32L83 38L79 75L45 80Z','@brass');
   p('M62 36L72 34L75 94L64 96Z','7b573b');
   s('M44 44H60V85H41L37 78V49Z','494743');
   p('M37 60L52 46H60L37 69ZM39 77L60 57V67L45 81Z','d2a349');
   box(45,83,13,9,1,'a34735',true);
  });return;
 }
 group('explosives-bag',()=>{
  s('M39 32H89L98 44L101 85L91 96H37L27 85L30 44Z','684932');
  p('M39 32H89L98 44L95 74L64 81L33 74L30 44Z','@umber');
  pair(()=>{
   p('M39 32H48L43 91L32 84Z','ae865c');
   s('M28 52H35L32 82H25V61Z','836347');
  })
 });
 if(back()){
  p('M49 38H79L84 88H44Z','533e32');
  p('M44 65H84V73H44Z','866449');return;
 }
 chargeFace();
}
function shield(){
 if(side()){
  s('M55 32H77L85 42L82 87L69 96H48Z','555844');
  p('M64 32H74L71 93L60 96Z','a38860');
  group('folded-plates',()=>{
   s('M45 32L55 27L62 31L59 92L50 100L41 95L38 71Z','918b7d');
   p('M45 32L55 27L52 86L41 95L38 71Z','@ceramic');
   box(39,58,22,12,2,'60605a');
   line('M63 47H76V79H62','343832',5);
  });
  return;
 }
 if(back())s('M39 40L49 31L64 27L79 31L89 40L86 85L64 101L42 85Z','827e71');
 group('handles',()=>{
  pair(()=>{
   line('M41 49H30L26 54V76L30 81H39','63645a',6,true);
  });
  s('M33 42L40 31H88L95 42V87L83 95H45L33 87Z','515440');
  pair(()=>p('M37 37L43 31H49V92L37 88Z','a08458'));
 });
 if(back()){
  p('M46 35H82L85 87L64 96L43 87Z','3d4132');
  p('M49 41H79V72H49Z','646651');
  p('M43 69H85V78H43Z','857355');return;
 }
 armorFace();
}
function turret(){
 // The selected ranged weapon is a separate overlay in Rucksacks.
 if(side()){
  group('pivot',()=>{
   s('M56 26L65 22L74 27V44H58Z','5c605f');
   oval(65,30,7,7,'91918a');
  });
  s('M50 42L73 38L81 42V91L71 102H49L43 92Z','474c38');
  p('M50 42L73 38L81 42L75 83L47 91Z','5d614b');
  line('M44 70V80Q44 90 66 86','363936',6,true);
  p('M61 40L71 38L68 101H57Z','a28a5d');
  s('M42 54L56 49V77L42 79L37 74V60Z','515653');
  p('M42 54L56 49V70L37 73V60Z','757774');
  p('M37 61L47 58V64L37 67Z','d1a342');return;
 }
 group('empty-yoke',()=>{
  s('M46 24H54V34H74V24H82V38L73 46H55L46 38Z','686c68');
  p('M46 24H54V34H74V24H82V29H78V38H50V29H46Z','9b9d98');
  box(54,41,20,8,1,'414541');
 });
 group('webbing',()=>{
  s('M35 53L40 45H88L93 53L97 94L86 103H42L31 94Z','464a38');
  p('M35 53L40 45H88L93 53L96 87Q64 94 32 87Z','5c6049');
  if(!back())line('M64 72V80Q64 91 87 85','313430',6);
  pair(()=>p('M42 45H52L46 100L35 95Z','ac925e'));
 });
 if(back()){
  p('M51 53H77L80 96H48Z','3c4034');
  p('M49 58H79V65H49Z','817350');return;
 }
 group('power-box',()=>{
  p('M54 55H74L79 61V78L75 82H53L49 78V61Z','424644');
  p('M54 55H74L79 61V75H49V61Z','797c79');
  box(56,61,16,7,1,'484944');box(57,61,14,5,0,'deb34f');
 });
}
function drone(){
 if(side()){
  group('magazine',()=>{
   s('M54 38L76 32L82 39L79 87L71 96H52L44 88Z','@darkcloth');
   p('M61 36L71 33L69 96H60Z','9b865e');
   s('M41 49L45 36H53L57 49V82L53 88H41Z','525851');
   p('M41 49L45 36H53L57 49V71H41Z','@steel');
   p('M41 49L45 36H53L57 49Z','575a55');
   s('M38 66L61 62L60 74L38 78Z','686744');
  });return;
 }
 group('carrier',()=>{
  s('M31 51L36 42H92L97 51V85L88 96H40L31 85Z','454a3a');
  p('M31 51L36 42H92L97 51L93 78H35Z','@canvas');
  pair(()=>p('M36 42H47L44 91L33 86Z','9d875a'));
 });
 if(back()){
  for(let col of [-1,0,1])group('tube',()=>s('M57 42L60 32H68L71 42V53H57Z','70736e'), 'translate('+17.5*col+' '+(col===0?-5:0)+')');
  p('M45 42H83L86 86H42Z','3e4438');
  p('M46 42H82V54H46Z','666c5a');
  box(56,44,16,5,0,'b59046');return;
 }
 droneRack();
}
function decoy(){
 receiver();
 if(side()){
  s('M53 41L71 36Q82 37 83 48V84L76 94H53L44 87Z','@darkcloth');
  p('M62 38L72 36L70 94H59Z','947954');
  s('M45 46L61 41V87L46 90L38 82V55Z','595b56');
  p('M45 46L61 41V69L39 72V55Z','87857c');
  oval(43,60,8,12,'353735',true);
  oval(41.5,60,5.5,8.5,'@optic');
  oval(40,60,2,4,'de7760');return;
 }
 group('holster',()=>{
  s('M32 53L40 40H88L96 53V87L84 98H44L32 87Z','524f3d');
  p('M32 53L40 40H88L96 53V76H32Z','@canvas');
  pair(()=>p('M39 42H50L46 94L36 89Z','967851'));
 });
 if(back()){
  p('M47 48H81L85 86L64 91L43 86Z','393e34');
  p('M46 50H82V67H46Z','686752');return;
 }
 decoyCore();
}

// The identical hardware is used by equipped, inventory and deployed art.
function chargeFace(){
 group('shaped-charge',()=>{
  s('M50 32H78L86 46V81L77 90H51L42 81V46Z','45413b');
  p('M50 32H78L86 46H42ZM44 80H84L77 90H51Z','807b71');
  p('M44 64L61 47H73L44 76ZM53 79L84 48V60L65 79Z','d2a34b');
  box(54,85,20,10,1,'a34232');
 });
}
function armorFace(){
 group('folding-armor',()=>{
  s('M39 40L49 31L64 27L79 31L89 40L86 85L64 101L42 85Z','8a887b');
  pair(()=>{
   p('M39 40L49 31L62 28V92L42 79Z','@shell');
   p('M39 40L49 31L62 28V36Z','eee7d4');
  });
  p('M40 61H88L87 67H41Z','827e70');
  box(56,56,16,16,2,'535752');
  box(60,58,8,7,1,'98978c');
 });
}
function droneRack(){
 group('three-drone-rack',()=>{
  box(39,44,50,42,1,'343730');
  for(let col of [-1,0,1]){
   droneTube(col);
  }
  p('M34 68L64 72L94 68V79L64 83L34 79Z','75734c');
  magazineLatch();
 });
}
function receiver(){
 group('receiver',()=>{
  if(side()){s('M59 45V28H66V45Z','747771')}
  else{s('M82 42V27H89V42Z','767871')}
 },back()?'translate(128 0) scale(-1 1)':'');
}
function decoyCore(){
 group('emitter',()=>{
  s('M40 58C40 24 88 24 88 58L83 86L74 96H54L45 86Z','474b46');
  p('M40 58C40 24 88 24 88 58L85 76H43Z','@warmgrey');
  p('M43 76H85L75 88H53Z','686862');
  oval(64,58,16,16,'363733');
  oval(64,58,11,11,'@optic');
  oval(64,58,4,4,'de7760');
 });
}

function droneTube(col){
   group('drone',()=>{
    s('M57 42L60 32H68L71 42V86H57Z','555945');
    p('M57 42H71V68H57Z','@steel');
    p('M57 42L60 32H68L71 42Z','70736e');
   },'translate('+17.5*col+' '+(col===0?-5:0)+')')
}

function magazineLatch(){
  box(55,69,18,14,1,'424537');box(58,72,12,5,1,'cca04b');
}
