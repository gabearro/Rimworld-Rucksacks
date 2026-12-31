// Bundle this function into the offline viewer. Only the rucksack art is drawn
// here. Each worn view is an actual screenshot of a clothed pawn in RimWorld.
function createFitting(art,poses=null){
 const types=['Male','Female','Thin','Hulk','Fat'];
 function sprite(k,v,sc=1,token=''){
  const name=k+'_'+v,prefix='part'+token+name+'-';
  const src=art[name];if(!src)throw new Error(name);
  return '<g transform="scale('+sc/2+' '+sc/2+')">'+src.replaceAll('id="','id="'+prefix).replaceAll('url(#','url(#'+prefix)+'</g>';
 }
 function model(k,v,bt='Male'){
  const key=k+'_'+bt+'_'+v;
  if(!poses || !poses[key])throw new Error('Missing RimWorld capture '+key);
  return '<image xmlns:xlink="http://www.w3.org/1999/xlink" width="128" height="128" xlink:href="data:image/png;base64,'+poses[key]+'"/>';
 }
 return {sprite,model,types};
}
if(typeof module!=='undefined')module.exports=createFitting;
