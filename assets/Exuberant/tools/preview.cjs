'use strict';
// Build the six menu loops from matching game captures. The camera and plants stay
// still. Store the background once per loop and only the changed RGB spans.
const fs = require('node:fs');
const path = require('node:path');
const zlib = require('node:zlib');
const sharp = require('sharp');
const src = process.argv[2];
const out = path.join(__dirname, '../previews');
const W=864, H=360;
const raw = {width:1488, height:620, channels:3};
async function read(id, n) {
  const data = fs.readFileSync(path.join(src,id+'_'+n+'.rgb'));
  if (data.length!==raw.width*raw.height*3) throw Error('Bad recording');
  // ReadPixels and LoadRawTextureData both use a bottom-left origin.
  return sharp(data,{raw}).resize(W,H).raw().toBuffer();
}
function length(n){
  const bytes=Buffer.alloc(4);
  bytes.writeInt32LE(n);
  return bytes;
}
function spans(base,frame) {
  const chunks=[];
  for(let y=0;y<H;y++){
    let first=-1, last=-1;
    function write(){
      const header=Buffer.alloc(6);
      header.writeInt32LE(first);
      header.writeUInt16LE(last+3-first,4);
      chunks.push(header,frame.subarray(first,last+3));
    }
    for(let i=y*W*3;i<(y+1)*W*3;i+=3){
      if(Math.abs(frame[i]-base[i])<=2 && Math.abs(frame[i+1]-base[i+1])<=2 &&
         Math.abs(frame[i+2]-base[i+2])<=2)continue;
      if(first<0 || i-last>9){
        if(first>=0)write();
        first=i;
      }
      last=i;
    }
    if(first>=0)write();
  }
  return Buffer.concat(chunks);
}
(async()=>{
  fs.mkdirSync(out,{recursive:true});
  const ids=process.argv.slice(3).map(Number);
  for(const id of ids.length?ids:[0,1,2,3,4,5]){
    if(!Number.isInteger(id) || id<0 || id>5)throw Error('Unknown effect '+id);
    const base=await read(id,'base'), count=id<2?40:120;
    const parts=[Buffer.from('OOF1'),length(count),base];
    for(let i=0;i<count;i++){
      const patch=spans(base,await read(id,i));
      parts.push(length(patch.length),patch);
    }
    const data=Buffer.concat(parts);
    if(data.length>16*1024*1024)throw Error('Too much motion in '+id);
    const file=Buffer.concat([length(data.length),zlib.deflateRawSync(data,{level:9})]);
    fs.writeFileSync(path.join(out,'Bloom'+id+'.bytes'),file);
    console.log(id,count,'frames',data.length,'bytes, packed',file.length);
  }
})().catch(e=>{console.error(e);process.exitCode=1;});
