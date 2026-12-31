// Placement sketches in hundredths of a cell. Coordinates increase to the right and down.
const {DOMMatrix,Path2D}=require("@napi-rs/canvas");
const Terrain=(()=>{
 const {sin,cos,PI,abs,max,min,hypot,floor,ceil,exp}=Math;
 const vec=[[1,0],[0,1],[-1,0],[0,-1]];
 const clamp=(x,a,b)=>max(a,min(b,x));
 function rng(seed){return ()=>{seed+=0x6D2B79F5;let t=seed;t=Math.imul(t^t>>>15,t|1);t^=t+Math.imul(t^t>>>7,t|61);return ((t^t>>>14)>>>0)/4294967296}}
 function groups(grid,w){
   const rest=new Set(),result=[];
   for(let i=0;i<grid.length;i++)if(grid[i])rest.add(i);
   while(rest.size){
     const start=rest.values().next().value,q=[start],cells=[],border=new Map();
     let x0=w,y0=grid.length,x1=0,y1=0;
     rest.delete(start);
     for(let i=0;i<q.length;i++){
       const k=q[i],x=k%w,y=floor(k/w);
       cells.push([x,y]);x0=min(x0,x);x1=max(x1,x+1);y0=min(y0,y);y1=max(y1,y+1);
       for(let dir=0;dir<4;dir++){
         const [a,b]=vec[dir]; // outward is the left normal
         const X=x+b,Y=y-a,next=X+w*Y;
         if(X>=0&&X<w&&grid[next]){if(rest.delete(next))q.push(next);continue}
         const sx=x+Number(dir===1||dir===2),sy=y+Number(dir>=2);
         border.set((sx+(w+1)*sy)*4+dir,{x:sx,y:sy,dir});
       }
     }
     const loops=[],edgeCount=border.size;
     while(border.size){
       const first=border.values().next().value,loop=[];let cur=first;
       do{
         loop.push(cur);const {x,y,dir}=cur,[a,b]=vec[dir];
         border.delete((x+(w+1)*y)*4+dir);
         const base=((x+a)+(w+1)*(y+b))*4;
         cur=null;
         for(const turn of [1,0,3]){
           const d=(dir+turn)%4;
           if(x+a===first.x&&y+b===first.y&&d===first.dir){cur=first;break}
           const candidate=border.get(base+d);
           if(candidate){cur=candidate;break}
         }
         if(!cur)throw Error('open boundary');
       }while(cur!==first);
       loops.push(loop);
     }
     result.push({x0,y0,w:(x1-x0)*100,h:(y1-y0)*100,loops,cells,edgeCount});
   }
   return result;
 }
 const jitter=(r,k)=>(r()-.5)*k;
 function outline(g){
   const path=new Path2D();
   // Flat sandstone ledges, short shoulders and shallow recesses on exposed edges.
   for(const loop of g.loops){
     const points=[];
     for(let i=0;i<loop.length;i++){
       const e=loop[i],p=loop[(i+loop.length-1)%loop.length];
       const d=e.dir,[dx,dy]=vec[d],x=(e.x-g.x0)*100,y=(e.y-g.y0)*100;
       const rand=rng((31+e.x)*2153+(177+e.y)*8113+d*21541);
       function add(u,v){
         const X=x+dx*u-dy*v,Y=y+dy*u+dx*v;
         if(points.length){
           const [a,b]=points.at(-1),n=ceil(hypot(X-a,Y-b)/3.4);
           for(let k=1;k<n;k++)points.push([a+(X-a)*k/n+jitter(rand,.74),b+(Y-b)*k/n+jitter(rand,.74)]);
         }
         points.push([X,Y])
       }
       if(p.dir===d){add(-3,11);add(3,11)}
       else if((p.dir+1)%4===d){
         add(8,24);add(8,18);add(14,12);add(18,12);add(22,7.4);
       }else{
         add(-7,-18);add(-7,-3);add(-1,4);add(7,5);add(11,10);
       }
       const notch=46+rand()*11;
       if(p.dir===d||(p.dir+3)%4===d){
         add(15,10.6);add(20,5);add(25,5)
       }
       const ledge=4.4+rand()*2.3;
       add(notch-6,ledge);add(notch,ledge+7+rand()*3);
       add(notch+6+rand()*4,ledge+7.3);add(notch+10,ledge+3.4);add(74,ledge+2.8);
       if(loop[(i+1)%loop.length].dir===d){add(80,ledge+3);add(84,11);add(91,11)}
       else if((loop[(i+1)%loop.length].dir+1)%4===d){add(82,7)}
     }
     path.moveTo(...points[0]);for(const pt of points.slice(1))path.lineTo(...pt);path.closePath()
   }
   return path
 }
 function ink(c,seed){
   const r=rng(seed);
   function area(points,a){
     c.beginPath();c.moveTo(...points[0]);for(const p of points.slice(1))c.lineTo(...p);
     c.closePath();c.globalAlpha=a;c.fill();
   }
   function pen(points,w=2,a=1,tip=true){
     const pts=[points[0]];
     for(let i=1;i<points.length;i++){
       const [x,y]=points[i-1],[X,Y]=points[i],N=ceil(hypot(X-x,Y-y)/3.8);
       for(let j=1;j<N;j++)pts.push([x+(X-x)*j/N+jitter(r,.63),y+(Y-y)*j/N+jitter(r,.63)]);
       pts.push([X,Y]);
     }
     const lhs=[],rhs=[];
     pts.forEach(([x,y],i)=>{
       const [ax,ay]=pts[max(0,i-1)],[bx,by]=pts[min(i+1,pts.length-1)],d=hypot(bx-ax,by-ay)||1;
       const pressure=tip?min(1,.1+4.4*min(i/(pts.length-1),1-i/(pts.length-1))):1;
       const k=pressure*w*(.42+r()*.17)/d,A=(ay-by)*k,B=(bx-ax)*k;
       lhs.push([x+A,y+B]);rhs.push([x-A,y-B])
     });area(lhs.concat(rhs.reverse()),a);
   }
   function hatch(a,b,height,count,tilt,alpha=.77){
     for(let i=0;i<count;i++){
       const t=(i+.25)/count,x=a[0]*(1-t)+b[0]*t,y=a[1]*(1-t)+b[1]*t,k=height*(.82+jitter(r,.45))*(1-t*.45);
       pen([[x,y],[x+tilt*k,y+k]],1.52+r()*.68,alpha);
     }
   }
   return {pen,area,hatch,r};
 }
 // Sandstone beds are anchored in world space. Placement changes the clip alone.
 function sandstone(c,g){
   const {pen,area}=ink(c,143190);
   const line=(p,w=1.8,a=.9,taper=true)=>pen(p,w,a,taper);
   const front=(n)=>n;
   const field=(n,x)=>n*52+33+6*sin(n*1.67)+6.4*sin((x+31*n)*.021)+4.4*sin(x*.034+n*2.66)+1.5*sin(x*.078+n);
   const left=g.x0*100,top=g.y0*100;
   c.save();c.translate(-left,-top);
   const right=left+g.w,bottom=top+g.h;
   for(let n=floor(top/52)-2;n<=ceil(bottom/52)+1;n++){
     const bed=[];
     for(let x=floor((left-100)/15)*15;x<=right+100;x+=15)bed.push([x,field(n,x)]);
     const r=rng(91571+n*9073),lithic=n%3===0;
     // Broad, very slightly inclined bedding lines. Staggered joint spacing varies by bed.
     if(lithic)area([...bed,...bed.slice().reverse().map(([x,y])=>[x+3,y-5.1-2.8*sin(.064*x)])],front(.115));
     line(bed,lithic?3.13:2.14,lithic?.98:.84,false);
     let x=-225+r()*145;
     while(x<right+142){
       const width=(r()>.25?92:50)+r()*89;
       const tilt=(r()-.56)*34,base=x+tilt;
       const a=field(n,x),b=field(n+1,base),span=b-a;
       const k=x+tilt*.42+jitter(r,5);
       const j0=[x,a-1],j1=[k,a+span*.42],j2=[base,b+1];
       const scratch=r(),len=16+r()*.24*width,chip=r(),wide=r()>.55;
       const under=r(),offset=width*(.19+r()*.22);
       if(x>=left-200&&x<right+120){
         line([j0,j1,j2],2.1,.94,false);
         line([[x-4,a-1.5],[x+3,a+.9],[x+18,field(n,x+18)+2.3]],1.87,.88);
         if(wide){
           area([j0,[x+3,a+1.4],[k+4,j1[1]],[base,b-3],j1],front(.28));
           line([[x+3,a-4],[k+3.5,j1[1]],[base+1,b-3]],1.15,.74);
         }
         if(scratch>.45){
           const dx=tilt*.23;
           const A=[base-dx,j2[1]-span*.29],B=[base+len*.91,field(n+1,base+len*.91)];
           area([j2,A,B],front(.13));
           const count=clamp(floor(len*.18),3,7);
           for(let s=0;s<count;s++){
             const z=(s+.15)/count;
             line([[base-dx*(1-z),b-2-z*span*.27],[base+len*(1-.69*z),field(n+1,base+len*(1-.69*z))-1.4]],1.32,.95);
           }
         }else if(scratch>.18){
           line([[x,a+4],[x+10,a+6],[x+len*1.25,field(n,x+len*1.25)+5]],1.55,.84);
         }
         if(under>.47){
           const end=x+width*.88;
           const start=x+offset;
           line([[start,field(n,start)-4],[(start+end)/2,field(n,(start+end)/2)-3],[end,field(n,end)-1]],1.52,.76);
         }
         if(chip<.47){
           const u=x+width*.61,v=field(n,u)+span*.48;
           const sz=chip<.18?7:4;
           line([[u-sz*.87,v],[u-sz,v-sz*.29],[u+sz*.2,v-sz*.53],[u+sz*.8,v-sz*.07],[u+sz*.61,v+sz*.49],[u-sz*.8,v+sz*.31],[u-sz*.87,v]],1.41,.77,false);
           line([[u+sz,v+6],[u+sz+4,v+4]],1.67,.81);
         }
       }
       x+=width;
     }
   }
   c.restore();
 }
 // The wall has a thin, continuous face and a reveal on its right and lower edges.
 // An offset silhouette is cut away under the face, including around internal voids.
 function wallFace(g){
   const path=new Path2D();
   for(const loop of g.loops){
     let begun=false;
     for(let i=0;i<loop.length;i++){
       const {x,y,dir}=loop[i],prev=loop[(i+loop.length-1)%loop.length].dir;
       const after=loop[(i+1)%loop.length].dir,[dx,dy]=vec[dir];
       const rand=rng(x*811+y*53+dir*1501+917);
       const point=(u,v)=>[(x-g.x0)*100+u*dx-v*dy-3.2,(y-g.y0)*100+u*dy+v*dx-3.2];
       const to=(u,v)=>{const p=point(u,v);if(!begun)path.moveTo(...p);else path.lineTo(...p);begun=true};
       const bend=(u,v,U,V)=>path.quadraticCurveTo(...point(u,v),...point(U,V));
       if(prev===dir)to(0,10);
       else if((prev+1)%4===dir){
         to(10,21);to(11,16);to(18,10);to(24,10);
       }else{
         to(-10,0);bend(-10,10,0,10);to(10,10);
       }
       const k=41+rand()*16;
       bend(k-8,8+rand()*2.6,k,10.2);
       to(k+7,11.6);bend(k+15,10.1,75,9.8);
       if(after===dir)to(94,10.6);else if((dir+1)%4===after)to(78,10);
       else to(86,10);
     }
     path.closePath();
   }
   return path;
 }
 function granite(c,g){
   // Sparse tapered mineral inclusions, oriented down and right. Their field is
   // independent of the mask so exposing a neighbouring patch keeps the grain stable.
   const theta=.639,cosA=cos(theta),sinA=sin(theta);
   const left=g.x0*100,top=g.y0*100;
   const tx=(x,y)=>x*cosA+y*sinA,ty=(x,y)=>y*cosA-x*sinA;
   const x0=tx(left,top),x1=tx(left+g.w,top+g.h);
   const y0=ty(left+g.w,top),y1=ty(left,top+g.h);
   c.save();c.translate(-left,-top);c.rotate(theta);
   function mineral(x,y,len,width,angle,seed,small){
     const {pen,area,r}=ink(c,seed);
     const form=r()>.49?1:-1;
     const arc=(r()-.5)*.72,bias=(r()-.5)*.87,bend=.04+r()*.18;
     const p=(s,h)=>[(s-.5)*len,form*width*(h*(1+(s-.5)*bias)+sin(s*PI*2)*bend+sin(s*PI)*arc)];
     c.save();c.translate(x,y);c.rotate(angle);
     if(small){
       const grain=[p(0,.12),p(.23,-.38),p(.55,-.43),p(.95,-.02),p(1,.2),p(.42,.28),p(.08,.24),p(0,.12)];
       area(grain,.085);pen(grain,1.91,.8,false);
       if(len>19)pen([p(.13,.13),p(.36,-.1),p(.68,-.08)],1.44,.77);
     }else{
       const type=floor(r()*3);
       const blade=type===0?
         [p(0,-.12),p(.15,-.26),p(.22,-.42),p(.44,-.48),p(.68,-.03),p(.83,.04),
           p(1,.23),p(.81,.24),p(.6,.18),p(.66,.41),p(.48,.25),p(.19,.07),p(0,-.12)]:
         type===1?[p(0,-.12),p(.16,-.17),p(.38,-.32),p(.52,-.09),p(.69,-.3),p(.91,-.05),
           p(1,.14),p(.7,.18),p(.57,.28),p(.48,.23),p(.36,.46),p(.23,.3),p(.19,.05),p(0,-.12)]:
         [p(0,-.09),p(.1,-.27),p(.32,-.46),p(.48,-.34),p(.55,-.45),
           p(.67,-.39),p(.85,-.05),p(.98,.2),p(1,.33),p(.81,.22),p(.69,.28),
           p(.59,.19),p(.43,.4),p(.36,.36),p(.21,.05),p(.08,.02),p(0,-.09)];
       area(blade,.082);
       pen(blade,2.48,.92,false);
       pen([p(.018,-.09),p(.16,-.12),p(.24,-.18),p(.37,.12)],1.6,.82);
       if(type!==0)pen([p(.52,-.32),p(.67,-.13),p(.59,-.21),p(.74,.02)],1.43,.78);
       if(type!==1)pen([p(.74,.12),p(.86,.1),p(.985,.28)],1.58,.81);
       if(r()>.32)pen([p(.21,.34),p(.32,.61),p(.45,.7),p(.51,.56)],1.47,.69);
     }
     c.restore();
   }
   for(let j=floor(y0/49)-1;j<=ceil(y1/49)+1;j++){
     for(let i=floor(x0/143)-2;i<=ceil(x1/143)+1;i++){
       const seed=Math.imul(i+912,62639)^Math.imul(j-301,165963);
       const r=rng(seed);
       const x=i*143+62+(j%2?64:0)+jitter(r,18),y=j*49+8+jitter(r,11);
       const length=56+r()*64;
       mineral(x,y,length,12+r()*13,jitter(r,.32),seed+49,false);
       if(length<108)mineral(x+68,y+3+jitter(r,18),17+r()*13,7+r()*5,jitter(r,.46),seed-57,true);
       for(let k=0;k<3;k++){
         const sx=x-54+r()*116,sy=y+22+jitter(r,9);
         const {area,pen}=ink(c,seed*21+k);
         const dot=[[sx-1.2,sy],[sx+.7,sy-1.5],[sx+3.7,sy-.1],[sx+2.5,sy+1.8],[sx-.9,sy+.7],[sx-1.2,sy]];
         if(k===0)pen(dot,1.37,.77,false);else area(dot,.56);
       }
     }
   }
   c.restore();
 }
 function wall(c,g,fill){
   const face=wallFace(g),back=new Path2D();
   back.addPath(face,new DOMMatrix().translate(6.4,6.4));
   c.lineJoin='round';c.lineCap='round';
   c.save();
   const ring=new Path2D();ring.rect(-2,-2,g.w+4,g.h+4);ring.addPath(face);
   c.clip(ring,'evenodd');
   c.globalAlpha=.14;c.fill(back,'evenodd');
   c.globalAlpha=.76;c.lineWidth=2.75;c.stroke(back);
   c.restore();
   c.save();c.clip(face,'evenodd');
   // A free-standing square always has a central inclusion even at distant coordinates.
   if(fill)fill(c,g);
   else granite(c,g.cells.length===1?{x0:0,y0:0,w:100,h:100}:g);
   c.restore();
   c.globalAlpha=.93;c.lineWidth=3.84;c.stroke(face);
 }
 function draw(canvas,grid,w,isWall,mat,state,fill){
   const ctx=canvas.getContext('2d'),size=canvas.width/w;
   ctx.clearRect(0,0,canvas.width,canvas.height);
   ctx.fillStyle=ctx.strokeStyle=({valid:'#fffdf6',plan:'#f3e29a',bad:'#ff685f',sheet:'#fff'})[state];
   const components=groups(grid,w);
   for(const g of components){
     ctx.save();ctx.translate(g.x0*size,g.y0*size);ctx.scale(size/100,size/100);
     if(isWall){wall(ctx,g,fill);ctx.restore();continue}
     const path=outline(g);
     ctx.save();ctx.clip(path,'evenodd');
     (fill||sandstone)(ctx,g);
     ctx.restore();
     ctx.globalAlpha=.98;ctx.lineJoin='round';ctx.lineCap='round';ctx.lineWidth=5.45;ctx.stroke(path);
     ctx.restore();
   }
   return components;
 }
 return {draw,groups,sandstone,granite};
})();
module.exports=Terrain;
