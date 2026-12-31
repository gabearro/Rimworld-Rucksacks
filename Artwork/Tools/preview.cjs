const fs=require('node:fs'),path=require('node:path');
const names=require('./sheet.cjs').names;
const root=path.resolve(__dirname,'..'),svg={},png={};
const equipment={
 Breaching:[['BreachingCharge','Unused sprite'],['DeployedBreachingCharge','Placed charge']],
 PortableShield:[['DeployedPortableShield','Unfolded shield']],
 Drone:[['DroneRucksackReloadPod','Reload pod'],['KamikazeDrone','Flying drone']],
 Decoy:[['DeployedDecoy','Tripod decoy']]
};
function include(id,file,west=false){
 const raw=fs.readFileSync(path.join(root,'Vectors',file+'.svg'),'utf8');
 if(!/<svg\b/.test(raw)||/<(?:script|image|foreignObject)\b/i.test(raw))throw Error(file);
 png[id]=fs.readFileSync(path.join(root,west?'Extras':'Textures',file+'.png')).toString('base64');
 svg[id]=raw;
}
for(let [k,label] of names)for(let v of ['item','north','east','south','west']){
 const n=k+'Rucksack',f=v==='item'?'Things/Rucksacks/'+n:v==='west'?'West/'+n+'_west':'Things/Pawn/Humanlike/Apparel/Rucksacks/'+n+'/'+n+'_'+v;
 include(k+'_'+v,f,v==='west')
}
for(let [file]of Object.values(equipment).flat())include(file,'Things/Rucksacks/'+file);
const opt={svg,png,equipment,names};
const txt=fs.readFileSync(__dirname+'/viewer.html','utf8')
 .replace('/*FITTING*/',()=>require('./fitting.cjs').toString())
 .replace('/*CAPTURES*/',()=>JSON.stringify(require('./captures.cjs')))
 .replace('/*DATA*/',()=>JSON.stringify(opt).replaceAll('<','\\u003c'));
fs.writeFileSync(root+'/Preview/Fitting-room.html',txt)
