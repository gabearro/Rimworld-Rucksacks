const fs=require('node:fs'),path=require('node:path'),A=require('node:assert/strict');
const {PNG}=require('pngjs'),{names}=require('./sheet.cjs'),{Resvg}=require('@resvg/resvg-js');
const out=path.resolve(__dirname,'..');
const report=[['Pack','View','Width','Height','Left','Top','Black silhouette (%)'].join('\t')];
const known=new Set();let largest=0,total=0;
function analyze(img,rel){
 const wall=rel.endsWith('DeployedPortableShield'),gear=rel.startsWith('Things/Rucksacks/')&&!rel.endsWith('Rucksack');
 const margin=wall?8:12;
 A.equal(img.width,256);A.equal(img.height,256);
 let l=256,t=256,r=-1,b=-1,semi=0,ink=0,opaque=0,mask=new Set(),first;
 for(let j=0;j<65536;j++){
  const q=4*j,x=j%256,y=j>>8,a=img.data[q+3];
  if(a===0){A.equal(img.data[q]+img.data[q+1]+img.data[q+2],0,rel);continue}
  if(a<255)semi++;
  if(a>=128){
   mask.add(j);if(!first)first=j;opaque++;
   if(img.data[q]+img.data[q+1]+img.data[q+2]<36)ink++;
  }
  l=Math.min(l,x);r=Math.max(r,x);t=Math.min(t,y);b=Math.max(b,y);
 }
 A(l>=margin && t>=margin && r<=255-margin && b<=255-margin && semi>160,'margin or alpha '+rel);
 A(Math.abs(255-l-r)<=1&&Math.abs(255-t-b)<=1,'centering '+rel);
 A(ink/opaque>.125 && ink/opaque<.45,'contour '+rel);
 // A detached solid island would suggest a broken strap or a stray vector.
 let queue=[first];mask.delete(first);
 while(queue.length){
  const n=queue.pop();
  for(let off of [-1,1,-256,256])if(mask.delete(n+off))queue.push(n+off)
 }
 A.equal(mask.size,0,'separate silhouette '+rel);
 let w=r-l+1,h=b-t+1;
 if(wall)A(w>=230&&w<=240&&h<=256/3&&h>72,'shield must fill its 3×1 footprint');
 else if(gear)A(Math.max(w,h)>=208 && Math.max(w,h)<=218 && w>125,'gear bounds '+rel);
 else if(rel.startsWith('Things/Rucksacks/'))A(Math.abs(Math.max(w,h)-220)<=2,rel);
 else A(h>=138&&h<=184,rel);
 return [w,h,l,t,(ink*100/opaque).toFixed(1)]
}
function matchVector(rel,bytes,png){
  const svg=fs.readFileSync(path.join(out,'Vectors',rel+'.svg'));
  const check=new Resvg(svg,{fitTo:{mode:'width',value:1024},font:{loadSystemFonts:false}}).render();
  let rgba=check.pixels,diff=0;
  for(let y=0;y<256;y++)for(let x=0;x<256;x++){
   const j=(y*256+x)*4;
   for(let c=0;c<4;c++){
    let sum=0;for(let u=0;u<4;u++)for(let r=0;r<4;r++)sum+=rgba[((y*4+u)*1024+x*4+r)*4+c];
    let actual=png.data[j+c]*(c===3?1:png.data[j+3]/255);
    diff+=Math.abs(actual-sum/16);
   }
  }
  A(diff/(256*256*4)<.18,'SVG rendering differs from PNG '+rel);
  const identity=bytes.toString('base64');A(!known.has(identity),'duplicate '+rel);known.add(identity);
}
for(let [key] of names){
 const n=key+'Rucksack',f='Things/Pawn/Humanlike/Apparel/Rucksacks/'+n+'/'+n;
 const files={},bounds={};
 for(let v of ['item','north','east','south','west']){
  const rel=v==='item'?'Things/Rucksacks/'+n:v==='west'?'West/'+n+'_west':f+'_'+v;
  const pngfile=path.join(out,v==='west'?'Extras':'Textures',rel+'.png');
  const bytes=fs.readFileSync(pngfile);
  const png=PNG.sync.read(bytes);files[v]=png;
  let m=analyze(png,rel);bounds[v]=m;
  matchVector(rel,bytes,png);
  report.push([n,v,...m].join('\t'));total++;
 }
 const dims=bounds.north;
 A(Math.abs(dims[0]-bounds.south[0])<=6,'front and rear widths differ '+n);
 let delta=0;
 for(let j=0;j<65536;j++)for(let c=0;c<4;c++)
  delta+=Math.abs(files.east.data[j*4+c]-files.west.data[(j^255)*4+c]);
 const err=delta/(65536*4);largest=Math.max(largest,err);
 A(err<.42,'profile reflection '+n+' '+err);
}
A.equal(total,50);
for(let name of ['BreachingCharge','DeployedBreachingCharge','DeployedDecoy','DeployedPortableShield','DroneRucksackReloadPod','KamikazeDrone']){
 const rel='Things/Rucksacks/'+name,bytes=fs.readFileSync(path.join(out,'Textures',rel+'.png')),png=PNG.sync.read(bytes);
 const dims=analyze(png,rel);matchVector(rel,bytes,png);
 report.push([name,'equipment',...dims].join('\t'));total++;
}
A.equal(total,56);fs.mkdirSync(path.join(out,'Preview'),{recursive:true});
fs.writeFileSync(out+'/Preview/Bounds.tsv',report.join('\n')+'\n');
console.log(total+' unique RGBA exports passed. Maximum mean mirror difference '+largest.toFixed(5)+' on a 0 to 255 scale.');
