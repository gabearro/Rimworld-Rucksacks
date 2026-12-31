// A small, original clothes fitting model. All coordinates are in a 128-unit frame.
// For an adult, a body mesh is 1.5 map cells across. The source mod chooses the offsets.
function createFitting(art,placements){
 const types=['Male','Female','Thin','Hulk','Fat'];
 const skin='#d6a781',skin2='#ad7b5d',hair='#493c34',top='#779298',low='#4c656b',collar='#384b50';
 const body={
  Male:[52,64,75,43,64,64.5,.04],Female:[48,74,76,45,74,58.5,.10],
  Thin:[25,64,76,32,63,59,.09],Hulk:[74,92,79,67,89,61.5,.10],Fat:[79,74,75,77,76,61.5,.09]
 };
 const fit=(n)=>+n.toFixed(5);
 const g=(tx,s)=>'<g transform="'+tx+'">'+s+'</g>';
 const translate=(x,y,s)=>g('translate('+fit(x)+' '+fit(y)+')',s);
 const scale=(x,y,s)=>g('scale('+fit(x)+' '+fit(y)+')',s);
 const path=(d,c,w=0)=>'<path d="'+d+'" fill="'+c+'"'+(w?' stroke="#000000" stroke-width="'+w+'"':'')+'/>';
 const ellipse=(x,y,rx,ry,c)=>'<ellipse cx="'+x+'" cy="'+y+'" rx="'+rx+'" ry="'+ry+'" fill="'+c+'"/>';
 function sprite(k,v,sc=1,token=''){
  const name=k+'_'+v,prefix='part'+token+name+'-';
  let src=art[name];if(!src)throw new Error(name);
  return scale(sc/2,sc/2,src.replaceAll('id="','id="'+prefix).replaceAll('url(#','url(#'+prefix));
 }
 function torso(bt,side,front){
  const [ww,hh,cy,ws,hs,cx]=body[bt],w=(side?ws:ww)-4,h=(side?hs:hh)-4;
  const x=side?cx:64,y=side?(bt==='Hulk'?80:bt==='Fat'?76:cy):cy;
  const heavy=bt==='Fat',wide=bt==='Hulk';
  let outline;
  if(side){
   outline=heavy?'M-28 -44C-48 -32 -51 1 -47 23Q-42 51 -5 50Q47 52 50 21C51 6 36 -20 29 -39Q5 -58 -28 -44Z':
    wide?'M-23 -45Q-47 -40 -48 -18L-48 21Q-47 49 -20 49L-1 49Q14 49 23 25L47 -10Q57 -36 32 -44Q3 -55 -23 -45Z':
    'M-14 -47Q-42 -46 -45 -16L-49 21Q-51 49 -25 49L-6 49Q18 49 24 28C28 11 45 4 46 -10Q50 -29 34 -43Q17 -53 -14 -47Z';
  } else {
   outline=heavy?'M-22 -45Q-44 -38 -48 3Q-52 27 -39 39Q-29 50 0 50Q29 50 39 39Q52 27 48 3Q44 -38 22 -45Q0 -53 -22 -45Z':
     wide?'M-37 -42Q0 -56 37 -42Q56 -33 46 -7L30 32Q24 50 0 49Q-24 50 -30 32L-46 -7Q-56 -33 -37 -42Z':
     bt==='Female'?'M-32 -42Q0 -56 32 -42Q54 -32 40 -7Q33 4 41 16Q53 49 0 49Q-53 49 -41 16Q-33 4 -40 -7Q-54 -32 -32 -42Z':
     'M-32 -42Q0 -56 32 -42Q54 -35 47 -7L36 33Q31 49 0 49Q-31 49 -36 33L-47 -7Q-54 -35 -32 -42Z';
  }
  let inner=path(outline,low);
  inner+=scale(.92,.93,translate(side?3:0,-3,path(outline,top)));
  if(front)inner+=path('M-28 -37H28L20 -10L0 -19L-20 -10Z',collar)+path('M-16 -32H16L0 -18Z',skin2);
  if(side)inner+=path('M15 -38H35L37 -21L26 -13Z',collar);
  if(!side&&!front)inner+=path('M-32 -36L0 -23L32 -36Z',collar);
  // A fixed stroke keeps the coat outline at the same weight for every build.
  // Author the closed outline in the body frame so SVG and PNG backends agree.
  let n=-1;const exact=outline.replace(/-?\d+(?:\.\d+)?/g,x=>String(fit(+x*(++n%2?h:w)/100)));
  return translate(x,y,path(exact,low,4)+scale(w/100,h/100,inner))
 }
 function head(bt,side,front){
  const cx=64+(side?body[bt][6]*128/1.5:0);
  let layer='';
  if(side){
   layer+=path('M-19 -9Q-14 -24 4 -21Q22 -19 22 -1L21 12Q20 21 9 21C-12 21 -24 8 -19 -9Z',skin,4.4);
   layer+=path('M-18 2Q-8 18 20 12Q19 22 6 21Q-10 20 -18 2Z',skin2);
   layer+=path('M-20 1Q-26 -21 -7 -23Q11 -28 19 -12Q11 -8 -2 -10L-7 0L-8 6L-16 7Z',hair,3.8);
   layer+=path('M-18 -14Q-9 -24 8 -19Q-7 -19 -18 -9Z','#70594a');
   layer+=ellipse(13,2,2.4,3.1,'#080808');
  }else if(front){
   layer+=path('M-19 -5Q-19 -20 0 -21Q19 -20 19 -5V5Q16 22 0 22Q-16 22 -19 5Z',skin,4.2);
   layer+=path('M-18 4Q-9 24 18 5Q15 21 0 21Q-16 21 -18 4Z',skin2);
   layer+=path('M-19 -3Q-23 -16 -12 -21Q6 -29 17 -16Q22 -11 19 0L13 -11Q1 -7 -13 -10L-18 1Z',hair,3.7);
   layer+=path('M-16 -12Q-10 -23 7 -20Q-5 -19 -16 -12Z','#70594a');
   for(let x of [-7.8,7.8])layer+=ellipse(x,2.7,2.5,3,'#080808');
  }else{
   layer+=path('M-20 -5Q-19 -24 2 -23Q22 -22 20 1Q20 19 1 22Q-22 20 -20 -5Z',skin,4.4);
   layer+=path('M-20 -1Q-22 -24 1 -24Q22 -23 20 -1L17 11L7 16Q-1 14 -10 16L-18 9Z',hair,3.8);
   layer+=path('M-16 -10Q-12 -21 1 -21Q10 -21 14 -16Q-4 -21 -16 -10Z','#70594a');
  }
  return translate(cx,64-.34*128/1.5,layer)
 }
 function model(k,v,bt='Male',token='',shadow=true){
  const side=v==='east'||v==='west',front=v==='south';
  const [x,y,sx,sy]=placements[k][bt.toLowerCase()][v];
  const neck=head(bt,side,front),shirt=torso(bt,side,front);
  // Reflect the dummy only. West already has a reflected SVG.
  const turn=s=>v==='west'?g('translate(128 0) scale(-1 1)',s):s;
  const gear=translate(64+x*128/1.5,64-y*128/1.5,scale(sx,sy,translate(-64,-64,sprite(k,v,1,token))));
  const ground=shadow?ellipse(64,body[bt][2]+body[bt][1]/2+1,fit(Math.max(17,body[bt][0]*.53)),5,'#162622').replace('/>',' opacity=".22"/>'):'';
  return ground+(front?gear:'')+turn(shirt)+(side?gear:'')+turn(neck)+(v==='north'?gear:'');
 }
 return {sprite,model,types};
}
if(typeof module!=='undefined')module.exports=createFitting;
