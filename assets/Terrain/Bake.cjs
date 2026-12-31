/* Optional regeneration only. The mod loads the checked-in PNGs.
   node assets/Terrain/Bake.cjs using @napi-rs/canvas 0.1.100 and pngjs 7.0.0 */
const fs=require("node:fs"),path=require("node:path"),assert=require("node:assert/strict");
const {createCanvas}=require("@napi-rs/canvas"),{PNG}=require("pngjs");
const Terrain=require("./Paths.js");
const count=21,tile=64,guard=4,pitch=tile+2*guard,size=pitch*count;
const cell=tile*3; // supersample ink
const sample=createCanvas(3*cell,3*cell),stage=createCanvas(3*tile,3*tile);
function phaseOK(n) {
  for(let i=0;i<4;i++)if((n&(16<<i)) && (!(n&(1<<i)) || !(n&(1<<((i+1)&3)))))return false;
  return true;
}
// Draw the original world-space field at high resolution and crossfade
// only the wraparound strip, never the edges of individual stamps.
function repeatField(wall) {
  const period=3*cell, bleed=cell, n=period+bleed;
  const f=createCanvas(n,n), ctx=f.getContext("2d");
  ctx.fillStyle=ctx.strokeStyle="white";
  ctx.scale(cell/100,cell/100);
  Terrain[wall?"granite":"sandstone"](ctx,{x0:0,y0:0,w:400,h:400});
  const src=ctx.getImageData(0,0,n,n).data;
  const out=createCanvas(period,period),dest=out.getContext("2d"),image=dest.createImageData(period,period);
  const at=(x,y)=>src[4*(y*n+x)+3];
  for(let y=0;y<period;y++)for(let x=0;x<period;x++){
    const i=4*(y*period+x),f=Math.max(0,1-x/bleed),g=Math.max(0,1-y/bleed);
    const X=f?x+period:x,Y=g?y+period:y;
    image.data[i]=image.data[i+1]=image.data[i+2]=255;
    image.data[i+3]=Math.round((at(x,y)*(1-f)+at(X,y)*f)*(1-g)+(at(x,Y)*(1-f)+at(X,Y)*f)*g);
  }
  dest.putImageData(image,0,0);
  return out;
}
// Native build buttons render a 192 px sprite at 1/4 size. A dark keyline
// keeps the same white placement sketch legible on bright UI backgrounds.
function icon(sketch,wall){
 const side=sketch.width,sprite=createCanvas(side,side),ctx=sprite.getContext("2d");
 const ink=createCanvas(side,side),back=ink.getContext("2d");
 back.drawImage(sketch,0,0);back.globalCompositeOperation="source-in";
 back.fillStyle="#151722";back.fillRect(0,0,side,side);
 for(let i=0;i<16;i++){
   const angle=i*Math.PI/8;
   ctx.drawImage(ink,Math.cos(angle)*4,Math.sin(angle)*4);
 }
 ctx.drawImage(sketch,0,0);
 fs.writeFileSync(path.join(__dirname,wall?"GraniteIcon.png":"SandstoneIcon.png"),sprite.toBuffer("image/png"));
}
function write(wall) {
 const atlas=new PNG({width:size,height:size});
 for(let n=0;n<atlas.data.length;n+=4)atlas.data[n]=atlas.data[n+1]=atlas.data[n+2]=255;
 let index=0,phase=0;
 const grain=repeatField(wall);
 function fill(c,g){
   const ox=((phase%3)+g.x0+2)%3,oy=(Math.floor(phase/3)+g.y0+2)%3;
   c.save();c.globalAlpha=1;
   for(let y=-oy;y<3;y+=3)for(let x=-ox;x<3;x+=3)c.drawImage(grain,x*100,y*100,300,300);
   c.restore();
 }
 // Keep the approved boundary algorithm. Crop the centre of each valid
 // 8-neighbour shape and vary just its fixed world-space grain.
 for(let n=0;n<256;n++)if(phaseOK(n)){
   const bits=[128,1,16,8,0,2,64,4,32].map(b=>b===0?1:+!!(n&b));
   for(phase=0;phase<(n===0?1:9);phase++){
     if(n===0){
       sample.width=cell;sample.height=cell;
       Terrain.draw(sample,[1],1,wall,null,"sheet");
       icon(sample,wall);
     }else{
       if(sample.width!==cell*3){sample.width=sample.height=cell*3}
       Terrain.draw(sample,bits,3,wall,null,"sheet",fill);
     }
     const ctx=stage.getContext("2d");
     ctx.clearRect(0,0,stage.width,stage.height);
     ctx.imageSmoothingQuality="high";
     ctx.drawImage(sample,0,0,sample.width/3,sample.height/3);
     const {data}=ctx.getImageData(n?tile:0,n?tile:0,tile,tile);
     let left=index%count*pitch,top=Math.floor(index/count)*pitch;
     for(let y=-guard;y<tile+guard;y++)for(let x=-guard;x<tile+guard;x++){
       const a=Math.max(0,Math.min(tile-1,y)),b=Math.max(0,Math.min(tile-1,x));
       atlas.data[4*((top+y+guard)*size+(left+x+guard))+3]=data[4*(a*tile+b)+3];
     }
     index++;
   }
 }
 assert.equal(index,415);
 const data=PNG.sync.write(atlas,{colorType:4,deflateLevel:9});
 fs.writeFileSync(path.join(__dirname,wall?"Granite.png":"Sandstone.png"),data);
 console.log(wall?"Granite":"Sandstone",index,size,data.length);
}
write(false);write(true);
