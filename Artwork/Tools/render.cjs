'use strict';
// Draw the SVGs first. A compressed PNG is reusable only if every decoded sample
// still matches the new drawing, including alpha and the colours under it.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const {execFileSync} = require('node:child_process');
const {PNG} = require('pngjs');

const root = path.resolve(__dirname,'..');
const cover = 'About/Preview.png';
const cache = new Map();
const magick = process.env.MAGICK_BIN || 'magick';
const oxipng = process.env.OXIPNG_BIN || 'oxipng';
const fresh = process.env.RECOMPRESS === '1';

function files(dir) {
  const sub = path.join(dir,'Textures');
  const names = fs.existsSync(sub) ? fs.readdirSync(sub,{recursive:true})
    .filter(n=>n.endsWith('.png') && !path.basename(n).startsWith('.'))
    .map(n=>path.join('Textures',n)).sort() : [];
  return [...names,cover];
}

function same(bytes,reference) {
  const image = PNG.sync.read(bytes);
  return image.width===reference.width && image.height===reference.height &&
    image.data.equals(reference.data);
}

// In a checkout, the shipped PNGs are one directory above Artwork. In an
// extracted source bundle they live together with the generated SVGs.
if (!fresh) {
  const repo = path.join(root,'..');
  for (const dir of [root, ...(fs.existsSync(path.join(repo,'LoadFolders.xml'))?[repo]:[])]) {
    for (const name of files(dir)) {
      const file = path.join(dir,name);
      if(fs.existsSync(file)) cache.set(name,fs.readFileSync(file));
    }
  }
}

for (const tool of ['build.cjs','sheet.cjs']) {
  execFileSync(process.execPath,[path.join(__dirname,tool)],{stdio:'inherit'});
}
const names = files(root);
assert.equal(names.length,47);
const work = fs.mkdtempSync(path.join(os.tmpdir(),'rucksack-png-'));
const env = {...process.env,MAGICK_THREAD_LIMIT:'1'};
const run = (binary,args) => execFileSync(binary,args,{env,stdio:['ignore','pipe','inherit']});
function available(binary,flag) {
  try {run(binary,[flag]);return true;}
  catch(e) {if(e.code==='ENOENT') return false; throw e;}
}

function encode(src,isCover,original,pixels) {
  const args=[src,'-strip','-depth','8','-define','png:exclude-chunks=all','-define','png:compression-level=9'];
  const format=isCover && !pixels.data.some((v,i)=>i%4===3 && v!==255) ? 'PNG24:' : 'PNG32:';
  const output=[];
  for(const filter of [1,5]) for(const strategy of [0,1,3]) {
    const fn=path.join(work,'encode-'+filter+'-'+strategy+'.png');
    args.push('-define','png:compression-filter='+filter,'-define','png:compression-strategy='+strategy,'-write',format+fn);
    output.push(fn);
  }
  run(magick,[...args,'null:']);
  let best=original;
  for(const fn of output) {
    const bytes=fs.readFileSync(fn);
    if(bytes.length<best.length && same(bytes,pixels)) best=bytes;
  }
  return best;
}

try {
  const haveMagick=available(magick,'-version'), haveOxi=available(oxipng,'--version');
  if(fresh) assert(haveMagick && haveOxi,'RECOMPRESS=1 requires ImageMagick 7 and OxiPNG 10.');
  const images=[], recode=[];
  for (const [i,name] of names.entries()) {
    const src=path.join(root,name), output=path.join(work,i+'.png');
    const original=fs.readFileSync(src), pixels=PNG.sync.read(original);
    const isCover=name===cover, cached=cache.get(name);
    assert.equal(pixels.width,isCover ? 1600 : 256);
    assert.equal(pixels.height,isCover ? 900 : 256);
    if(isCover) {
      // Inspect the actual in-game cross in the central area of the approved render.
      let blue=0;
      for(let y=515;y<635;y++) for(let x=610;x<725;x++) {
        const i=(y*pixels.width+x)*4;
        if(pixels.data.readUInt32BE(i)===0x24758cff) blue++;
      }
      assert(blue>100,'Expected the blue medical cross on the rescue pack.');
    }
    if(cached && cached.length<=original.length && same(cached,pixels)) {
      fs.writeFileSync(output,cached);
    } else {
      const best=haveMagick ? encode(src,isCover,original,pixels) : original;
      fs.writeFileSync(output,best);
      recode.push(output);
    }
    images.push({name,src,output,original:original.length,pixels});
  }
  if(recode.length && haveOxi) {
    const base=['-q','-t','3','-o','max','--strip','all'];
    run(oxipng,[...base,...recode]);
    run(oxipng,[...base,'--fast','-z','--zi','30',...recode]);
    const small=images.filter(i=>i.name!==cover && recode.includes(i.output)).map(i=>i.output);
    if(small.length) run(oxipng,[...base,'-z','--zi','30',...small]);
  }
  let total=0;
  for (const image of images) {
    const bytes=fs.readFileSync(image.output);
    assert(bytes.length<=image.original && same(bytes,image.pixels),image.name+' changed RGBA values or grew');
    if(image.name!==cover) assert.equal(bytes[25],6,image.name+' must stay RGBA');
    total+=bytes.length;
  }
  for(const image of images) fs.copyFileSync(image.output,image.src);
  fs.copyFileSync(path.join(root,cover),path.join(root,'Preview/Mod-preview.png'));
  console.log('Checked',images.length,'lossless PNGs,',images.length-recode.length,'reused,',total,'bytes.');
} finally {
  fs.rmSync(work,{recursive:true,force:true});
}
