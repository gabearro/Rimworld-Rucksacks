const fs=require('node:fs'),path=require('node:path'),{Resvg}=require('@resvg/resvg-js');
const art=require.main===module?require('./symbols.json'):{},captures=require('./captures.cjs');
const {sprite,model}=require('./fitting.cjs')(art,captures?.poses);
const names=[['MedicalCarry','Medical carry'],['Triage','Triage'],['CryoStasis','Cryostasis'],['Mending','Nanomender'],['Relay','Relay'],['Breaching','Breaching'],['PortableShield','Portable shield'],['AutoTurret','Auto-turret'],['Drone','Drone carrier'],['Decoy','Decoy']];
const ink='#1d3136',paper='#f2ede1',gold='#eac27a',sage='#b7baa0',dune='#c8b69b',pale='#b8c6c5',dark='#293f44';
const out=path.resolve(__dirname,'../Preview');fs.mkdirSync(out,{recursive:true});
let doc='',serial=0;
function add(x){doc+=x+'\n'}
function rect(x,y,w,h,c){add('<rect x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'" fill="'+c+'"/>')}
function text(x,y,label,size,fill=ink,anchor='start',weight=600,font='Avenir Next',space=0){
 add('<text x="'+x+'" y="'+y+'" font-size="'+size+'" fill="'+fill+'" font-family="'+font+',Helvetica Neue,Arial,sans-serif" font-weight="'+weight+'" text-anchor="'+anchor+'" letter-spacing="'+space+'">'+label+'</text>')
}
function badge(x,y,w=42){
 add('<g transform="translate('+x+' '+y+') scale('+w/52+')"><path d="M17 11V5Q26 -1 35 5V11M6 22V42H46V22" stroke="'+gold+'" stroke-width="4" fill="none"/><path d="M10 15L15 10H37L42 15V47H10Z" fill="'+gold+'"/><path d="M9 22L26 27L43 22" fill="none" stroke="'+ink+'" stroke-width="4"/><path d="M26 23V32" stroke="'+ink+'" stroke-width="5"/></g>')
}
function stamp(k,v,x,y,w,worn=false,b='Male'){
 const id='u'+(++serial);
 add('<g transform="translate('+(x-w/2)+' '+(y-w/2)+') scale('+w/128+')">'+(worn&&captures?model(k,v,b):sprite(k,v,1,id))+'</g>');
}
function page(file,w,h,body,scale=1){
 doc='';serial=0;body();
 const svg='<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 '+w+' '+h+'" width="'+(w*scale)+'" height="'+(h*scale)+'" stroke-linecap="round" stroke-linejoin="round">\n'+doc+'</svg>\n';
 fs.writeFileSync(out+'/'+file+'.svg',svg);
 fs.writeFileSync(out+'/'+file+'.png',new Resvg(svg,{font:{loadSystemFonts:true}}).render().asPng());
}
function head(w,title){
 rect(0,0,w,88,ink);badge(37,20,50);
 text(104,62,'Rucksacks',49,paper,'start',700,'Avenir Next Condensed');
 text(w-40,55,title,25,gold,'end',600);
}
function spread(fit){
 const w=1516,h=1068,section=731,gap=18,x0=18,slot=184;
 page(fit?'On-pawn':'All-directions',w,h,()=>{
  rect(0,0,w,h,ink);head(w,fit?'Worn views  /  Male build':'Item and worn textures');
  for(let col=0;col<2;col++){
   let x=x0+col*(section+gap);
   let pos=[91,248,382,516,650];
   ['Item','North','East','South','West'].forEach((v,j)=>text(x+pos[j],123,v,21,paper,'middle'));
   for(let i=0;i<5;i++){
    const [k,label]=names[col*5+i],y=140+i*slot;
    rect(x,y,section,slot-8,i%2?dune:sage);
    rect(x,y,181,slot-8,i%2?'#dfceb2':'#cbd0b5');
    stamp(k,'item',x+pos[0],y+75,137);
    text(x+pos[0],y+161,label,19,ink,'middle',700);
    ['north','east','south','west'].forEach((v,j)=>stamp(k,v,x+pos[j+1],y+90,fit?139:149,fit))
   }
  }
 });
}
function catalog(){
 const w=1504,h=760;page('Rucksacks',w,h,()=>{
  rect(0,0,w,h,paper);head(w,'Inventory');
  names.forEach(([k,label],j)=>{
   const x=158+j%5*297,y=103+Math.floor(j/5)*322;
   stamp(k,'item',x,y+133,253);
   text(x,y+293,label,26,ink,'middle',600);
  });rect(38,418,w-76,2,'#d7d2c2');
 });
}
function small(){
 const w=1090,h=512;page('At-64px',w,h,()=>{
  rect(0,0,w,h,ink);
  const modes=['Item','North','East','South','West'];
  modes.forEach((v,i)=>{
   let y=14+96*i;rect(16,y,w-32,89,[dune,'#89906a','#ac9676','#aab4ae','#cdd0c6'][i]);
   text(40,y+52,v,20,ink,'start',700);
   names.forEach(([k],j)=>stamp(k,v.toLowerCase(),177+j*94,y+45,64,i>0))
  });
 })
}
function gear(k,cx,cy,w){
 const id='u'+(++serial)+'-';
 let str=art[k].replaceAll('id="','id="'+id).replaceAll('url(#','url(#'+id);
 add('<g transform="translate('+(cx-w/2)+' '+(cy-w/2)+') scale('+w/256+')">'+str+'</g>');
}
function paired(){
 page('Deployment',1392,1146,()=>{
  rect(0,0,1392,1146,ink);head(1392,'Carried and deployed');
  const data=[
   ['Breaching','Breaching','BreachingCharge','DeployedBreachingCharge'],
   ['Decoy','Decoy','','DeployedDecoy'],
   ['PortableShield','Portable shield','','DeployedPortableShield'],
   ['Drone','Drone carrier','DroneRucksackReloadPod','KamikazeDrone']
  ];
  for(const [x,s] of [[145,'Rucksack'],[429,captures?'Worn':'North and east'],[866,'Equipment'],[1230,'On the map']])text(x,123,s,21,paper,'middle');
  data.forEach(([key,label,loose,field],n)=>{
   let y=141+249*n,c=y+107;
   rect(18,y,1356,237,n%2?'#c6b59b':'#b8bda2');
   rect(18,y,251,237,n%2?'#dfceb2':'#cbd0b5');
   rect(1100,y,274,237,n%2?'#ac967c':'#929c7e');
   stamp(key,'item',145,c,195);
   text(145,y+221,label,21,ink,'middle',700);
   stamp(key,'north',356,y+122,166,true);stamp(key,'east',512,y+122,166,true);
   if(loose){
    gear(loose,716,c,197);gear(field,976,c,197);
    text(716,y+221,n===0?'Unused sprite':'Reload pod',19,ink,'middle',600);
    text(976,y+221,n===0?'Placed charge':'Flying drone',19,ink,'middle',600);
   }else{
    gear(field,841,c,n===1?204:472);
    text(841,y+221,n===1?'Tripod':'Unfolded shield',19,ink,'middle',600);
   }
   const cell=66,cy=y+118,cx=1237;
   add('<g stroke="#313e34" opacity=".22" stroke-width="1"><path d="M1138 '+(cy-99)+'h198v198h-198Z M1138 '+(cy-33)+'h198M1138 '+(cy+33)+'h198M1204 '+(cy-99)+'v198M1270 '+(cy-99)+'v198" fill="none"/></g>');
   gear(field,cx,cy,cell*[1,1,3,.75][n]);
  })
 });
}
// The wordmark is original path lettering so the mod preview is font-independent.
const letters={
 R:'M0 0H53L68 15V52L55 64L71 100H45L31 67H23V100H0ZM23 20V47H45V20Z',
 U:'M0 0H23V75L28 80H40L45 75V0H68V84L52 100H16L0 84Z',
 C:'M16 0H53L68 15V37H45V23L41 19H27L23 24V76L27 81H41L45 77V63H68V85L53 100H16L0 84V16Z',
 K:'M0 0H23V40H29L45 0H70L47 48L72 100H46L29 59H23V100H0Z',
 S:'M15 0H52L67 15V33H45V23L41 19H26L22 23V34L26 38L55 44L68 57V85L53 100H15L0 85V66H22V76L27 81H41L46 76V65L42 61L13 55L0 42V15Z',
 A:'M20 0H50L70 100H47L44 82H25L22 100H0ZM29 62H41L35 25Z'
};
function brand(cx,y,sc){
 let tx='translate('+(cx-355*sc)+' '+y+') scale('+sc+')';
 add('<g id="Wordmark" transform="'+tx+'"><title>Rucksacks</title>');
 for(let [i,c] of [...'RUCKSACKS'].entries())add('<path transform="translate('+(i*80)+' 0)" fill-rule="evenodd" d="'+letters[c]+'" fill="#fff1cd"/>');
 add('</g>');
}
function cover(){
 page('Mod-preview',1280,716,()=>{
  rect(0,0,1280,716,'#203539');
  add('<path d="M0 200L145 232L217 209L363 249L492 222L701 248L894 193L1006 229L1100 189L1280 228V716H0Z" fill="#43594f"/>');
  add('<path d="M0 280L183 246L414 321L538 295L719 324L900 265L1046 289L1280 245V716H0Z" fill="#708269"/>');
  add('<path d="M0 383L112 331L222 314L400 363L581 338L719 385L902 335L1073 318L1280 382V716H0Z" fill="#9c9f79"/>');
  add('<path d="M0 500L274 488L595 511L980 495L1280 507V716H0Z" fill="#b5ac87"/>');
  add('<path d="M0 607L267 596L501 612L655 607L1069 595L1280 631V716H0Z" fill="#958e6b"/>');
  brand(640,57,1.31);
  for(const x of [70,1210])add('<path transform="translate('+x+' 122) scale('+(x>640?-1:1)+' 1)" d="M0 -34L34 0L0 34M34 -34L68 0L34 34" fill="none" stroke="#dfb66a" stroke-width="15" stroke-linecap="square" stroke-linejoin="miter"/>');
  const row=[['Breaching',181,439,321],['Relay',1099,413,340],['MedicalCarry',390,451,374],['Drone',891,453,368],['CryoStasis',640,449,438]];
  for(let [k,x,y,w]of row)add('<ellipse cx="'+x+'" cy="'+(y+.407*w)+'" rx="'+(.4*w)+'" ry="'+(.057*w)+'" fill="#273228" opacity=".42"/>');
  for(let [k,x,y,w]of row)stamp(k,'item',x,y,w);
 },2);
 fs.mkdirSync(path.join(out,'../About'), {recursive:true});
 fs.copyFileSync(path.join(out,'Mod-preview.png'),path.join(out,'../About/Preview.png'));
}
if(require.main===module){
 if(captures)spread(true);
 else {
  for(const ext of ['png','svg'])fs.rmSync(path.join(out,'On-pawn.'+ext),{force:true});
  console.log('Pack-only previews. Set RUCKSACKS_SHOTS to include equipped views.');
 }
 spread(false);catalog();small();paired();cover();
}
module.exports={names};
