const assert=require("node:assert/strict"),fs=require("node:fs"),path=require("node:path");
const {PNG}=require("pngjs");
const asset=name=>path.resolve(__dirname,"../../assets/Terrain",name);
const bits=[128,1,16,8,0,2,64,4,32];
function normalize(mask){
 for(let i=0;i<4;i++)if(!(mask&(1<<i)) || !(mask&(1<<((i+1)%4))))mask&=~(16<<i);
 return mask;
}
const masks=Array.from({length:256},(_,i)=>i).filter(i=>normalize(i)===i);
assert.equal(masks.length,47);
function slotAt(data,w,x,y){
 let mask=0;
 for(let i=0;i<9;i++) {
   const xx=x+i%3-1,yy=y+Math.floor(i/3)-1;
   if(xx>=0 && xx<w && yy>=0 && data[xx+w*yy]) mask|=bits[i];
 }
 const k=masks.indexOf(normalize(mask));
 return k?1+(k-1)*9+x%3+y%3*3:0;
}
const sample=new PNG({width:1024,height:512});
for(let i=0;i<sample.data.length;i+=4)sample.data.set([58,56,70,255],i);
for(let [kind,name] of ["Sandstone","Granite"].entries()) {
 const atlas=PNG.sync.read(fs.readFileSync(asset(name+".png")));
 assert.equal(atlas.width,1512);assert.equal(atlas.height,1512);
 const icon=PNG.sync.read(fs.readFileSync(asset(name+"Icon.png")));
 assert.equal(icon.width,192);assert.equal(icon.height,192);
 let lines=0,outline=0,clear=0;
 for(let n=0;n<icon.data.length;n+=4) {
   if(icon.data[n+3]<5)clear++;
   else if(icon.data[n+3]>150){
     if(icon.data[n]>180)lines++;
     else if(icon.data[n]<75)outline++;
   }
 }
 assert(lines>1000 && outline>1000 && clear>12000,name+" missing placement icon or keyline");
 const alpha=(slot,x,y)=>atlas.data[4*((Math.floor(slot/21)*72+y+4)*1512+slot%21*72+x+4)+3];
 let pixels=0,stamps=0;
 for(let slot=0;slot<415;slot++) {
   let dark=0,light=0;
   for(let y=-4;y<68;y++)for(let x=-4;x<68;x++){
     let value=alpha(slot,x,y);
     if(value<5)dark++;
     if(value>32)light++;
     if(x<0||y<0||x>=64||y>=64)assert.equal(value,alpha(slot,Math.min(63,Math.max(0,x)),Math.min(63,Math.max(0,y))));
   }
   assert(dark>800 && light>30,name+" empty/opaque "+slot+" "+dark+"/"+light);
   stamps++;
 }
 const put=(grid,w,left,top)=>{
   for(let i=0;i<grid.length;i++)if(grid[i]){
     const x=i%w,y=Math.floor(i/w),slot=slotAt(grid,w,x,y);
     for(let v=0;v<64;v++)for(let u=0;u<64;u++){
       let a=alpha(slot,u,v)/255,q=((top+64*y+v)*1024+kind*512+left+64*x+u)*4;
       for(let c=0;c<3;c++)sample.data[q+c]=Math.round((1-a)*sample.data[q+c]+a*255);
     }
     pixels+=4096;
   }
 };
 put([1],1,16,24);put([1,1,1],3,110,24);put([1,0,1,1,0,1,1,1,1],3,16,135);
 put([1,1,1,1,0,1,1,1,1],3,278,135);put(new Array(14).fill(1),7,16,365);
 console.log("PASS",name,stamps,"distinct atlas positions and all guard texels",pixels,"sample pixels");
}
if(process.argv[2])fs.writeFileSync(path.resolve(process.argv[2]),PNG.sync.write(sample));
