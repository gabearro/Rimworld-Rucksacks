'use strict';
// Never substitute a drawing when game renders are unavailable. A clean checkout
// can regenerate the actual mod textures without an installation of RimWorld.
const fs=require('node:fs'),path=require('node:path');
const assert=require('node:assert/strict');
const {PNG}=require('pngjs');
const {createHash}=require('node:crypto');
const {types}=require('./fitting.cjs')({});
const placements=require('./placements.json');
const root=process.env.RUCKSACKS_SHOTS;
const saved=path.resolve(__dirname,'../Preview/Fitting-room.html');
const version=createHash('sha256').update(JSON.stringify(placements))
 .update(fs.readFileSync(path.join(__dirname,'symbols.json'))).digest('hex');
function load(){
 let poses={};
 if(!root){
  if(!fs.existsSync(saved))return null;
  const previous=fs.readFileSync(saved,'utf8').match(/^const captures=(.*);$/m);
  if(!previous)return null;
  const cached=JSON.parse(previous[1]);
  if(!cached || cached.version!==version)return null;
  poses=cached.poses;
 }
 for(const pack of Object.keys(placements))for(const body of types)
 for(const dir of ['north','east','south','west']){
  const name=pack+'_'+body+'_'+dir;
  if(root) poses[name]=fs.readFileSync(path.join(root,'Fitting',name+'.png')).toString('base64');
  const bytes=Buffer.from(poses[name],'base64');
  assert.equal(bytes.toString('base64'),poses[name],name);
  const {width:w,height:h,data}=PNG.sync.read(bytes);
  assert(w===256 && h===256,'Bad dimensions for '+name);
  let count=0;
  for(let i=0;i<w*h;i++){
   const j=i*4;
   if(data[j+3]<64)continue;
   count++;
   assert(!(data[j]>117&&data[j+1]<10&&data[j+2]>65),'Missing texture marker in '+name);
   assert(i>=w && i<w*(h-1) && i%w!==0 && i%w!==w-1,'Clipping in '+name);
  }
  assert(count>3800 && count<40000,'Blank or obstructed capture '+name);
 }
 assert.equal(Object.keys(poses).length,200);
 return {version,poses};
}
module.exports=load();
