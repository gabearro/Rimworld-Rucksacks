function doc(title,content,sz=256,vb='0 0 256 256'){
 return '<?xml version="1.0" encoding="UTF-8"?>\n<svg xmlns="http://www.w3.org/2000/svg" width="'+sz+'" height="'+sz+'" viewBox="'+vb+'" stroke-linejoin="round" stroke-linecap="round">\n<title>'+title+'</title>\n'+content+'</svg>\n'
}
function raster(svg,w){return new Resvg(svg,{fitTo:{mode:'width',value:w},font:{loadSystemFonts:false}}).render()}
function bbox(img){let {width:w,height:h,pixels:p}=img,l=w,r=0,t=h,b=0;for(let i=3;i<p.length;i+=4)if(p[i]>4){let n=i>>2,x=n%w,y=Math.floor(n/w);l=Math.min(l,x);r=Math.max(r,x);t=Math.min(t,y);b=Math.max(b,y)}return [l,t,r-l+1,b-t+1]}
function down(img){
 const {width:w,pixels:p}=img, n=w/256, a=new PNG({width:256,height:256});
 for(let j=0;j<256;j++)for(let i=0;i<256;i++){
 let rr=0,gg=0,bb=0,aa=0;
 for(let y=0;y<n;y++)for(let x=0;x<n;x++){
 const k=((j*n+y)*w+i*n+x)*4;
 rr+=p[k]; gg+=p[k+1]; bb+=p[k+2];aa+=p[k+3];
 }
 let q=4*(j*256+i);
 // resvg supplies premultiplied RGBA
 if(aa>=n*n*.5){a.data[q+3]=Math.round(aa/(n*n));[rr,gg,bb].forEach((v,f)=>a.data[q+f]=Math.min(255,Math.round(v*255/aa)))}
 }
 return PNG.sync.write(a)
}
const nice=n=>+n.toFixed(5);
const symbols={};
function build([k,label,draw,yn,ye,tilt],angle) {
 view=angle==='west'?'east':angle==='item'?'north':angle;
 icon=angle==='item';
 function sketch(width){
  a=u='';grad=new Map();serial=0;thick=width;
  group('assembly',draw,side()?'rotate('+tilt+' 64 64)':'');
  return (grad.size?'<defs>\n'+[...grad.values()].join('\n')+'\n</defs>\n':'')+'<g id="Silhouette">\n'+u+'</g>\n<g id="Equipment">\n'+a+'</g>\n';
 }
 const probe=str=>bbox(raster(doc('',str,256,'0 0 128 128'),1024)).map(n=>n/8);
 const target=icon?110:side()?ye:yn;
 const dim=([x,y,w,h])=>icon?Math.max(w,h):h;
 const base=dim(probe(sketch(4)))-8;
 const width=icon?5.85:side()?4.85:5.15;
 const scale=(target-width*2)/base;
 let shapes=sketch(width/scale);
 let [x,y,w,h]=probe(shapes);
 let z=target/dim([x,y,w,h]);
 const dx=128-(x+w/2)*2*z,dy=128-(y+h/2)*2*z;
 let inner='<g transform="translate('+nice(dx)+' '+nice(dy)+') scale('+nice(2*z)+')">\n'+shapes+'</g>\n';
 if(angle==='west')inner='<g id="West" transform="translate(256 0) scale(-1 1)">\n'+inner+'</g>\n';
 let name=k+'Rucksack',rel=angle==='item'?'Things/Rucksacks/'+name:'Things/Pawn/Humanlike/Apparel/Rucksacks/'+name+'/'+name+'_'+angle;
 if(angle==='west')rel='West/'+name+'_west';
 let svg=doc(label+' rucksack · '+angle,inner);
 save(path.join(out,'Vectors',rel+'.svg'),svg);
 let r=raster(svg,1024),px=down(r);save(path.join(out,angle==='west'?'Extras':'Textures',rel+'.png'),px);
 symbols[k+'_'+angle]=inner;
 console.log(name,angle,bbox(r).map(q=>q/4).join(' '));
}
for(const type of packs)if(type[2])for(const angle of ['north','east','south','item','west'])build(type,angle);
fs.writeFileSync(path.join(__dirname,'symbols.json'),JSON.stringify(symbols));
