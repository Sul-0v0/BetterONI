'use strict';
// Hand-drawn marks live on independent 128px tiles. All choreography is in
// colony cells, relative to the centre of the plant's occupied area.
const {createCanvas,Path2D}=require('@napi-rs/canvas');
const {write}=require('./tools/kanim.cjs');
const path=require('node:path');
const {sin,cos,PI,pow,abs,min,max}=Math, tau=2*PI;
const clamp=x=>max(0,min(1,x));
const smooth=x=>clamp(x)*clamp(x)*(3-2*clamp(x));
const out=x=>1-(1-clamp(x))**3;
const dur=4, rate=30;
let sheet,ctx,tiles,frame;
function mark(name,paint){
  let i=tiles.length,x=(i%2)*128,y=128*(i>>1);
  if(i>3) throw Error(name);
  tiles.push({name,x,y,w:128,h:128});
  ctx.save();ctx.translate(x+64,y+64);
  ctx.lineJoin='round';ctx.lineCap='round';paint();ctx.restore();return i;
}
function ink(d,c,stroke,n=1){
  let p=new Path2D(d);
  if(c){ctx.fillStyle=c;ctx.fill(p)}
  if(stroke){ctx.strokeStyle=stroke;ctx.lineWidth=n;ctx.stroke(p)}
}
function key(sprite,x,y,w,h=w,angle=0,alpha=1){
  if(w>.004 && h>.004 && alpha>.015) frame.push({sprite,x,y,w,h,angle,alpha:clamp(alpha)});
}
function effect(name,setup){
  sheet=createCanvas(256,256);ctx=sheet.getContext('2d');tiles=[];
  const paint=setup();
  let frames=Array.from({length:rate*dur},(_,i)=>{
    frame=[];
    const t=i/rate;
    paint((start,len,draw)=>{
      let u=((dur+t-start)%dur)/len;
      if(u>=0 && u<1)draw(u);
    });
    return frame;
  });
  // Keep the original 120 poses and slow only the petal playback clock.
  const playbackRate=name==='petal' ? 27 : rate;
  write(path.join(__dirname,'anim','assets'),'oo_ripe_'+name,sheet.toBuffer('image/png'),256,256,tiles,frames,playbackRate);
  console.log(name,Math.min(...frames.map(x=>x.length)),Math.max(...frames.map(x=>x.length)));
}
// Each fleck is a small ink drawing with a broken contour and two flat colours.
// Shape changes happen on contact, never as a glow or a filter over the crop.
// Both variants use the same geometry and keys. Petals keep their peach accents.
const peach={
  outline:'#492628',face:'#f68e73',core:'#ffe4a6',
  rim:'#5d3030',chip:'#ec876e',glint:'#ffe3a2',
  echo:'#ffb282',light:'#fff0ab',ray:'#ef8868',tip:'#ffe6a1'
};
const jade={
  outline:'#204126',face:'#73d958',core:'#daffb5',
  rim:'#28512d',chip:'#74cf59',glint:'#ccffa4',
  echo:'#95ec70',light:'#e3ffc7',ray:'#69d453',tip:'#c4ffa4'
};
function sparkle(p=peach){
  return mark('spark',()=>{
    ink('M-54 9 L-18 -5 L-13 -14 L-8 -10 L-3 -59 L9 -21 L8 -25 L16 -12 L56 -6 L18 7 L11 17 L6 57 L-9 21 L-16 13 Z',p.outline);
    ink('M-44 8 L-12 -3 L-6 -16 L-4 -9 L-2 -40 L11 -8 L40 -6 L10 4 L5 38 L-6 13 L-9 16 L-12 8 Z',p.face);
    ink('M-31 6 L-7 -2 L0 -26 L4 -5 L24 -5 L5 2 L3 21 L-5 6 Z',p.core);
  });
}
function pip(p){
  return mark('fleck',()=>{
    ink('M-41 6 L-25 -27 L-7 -38 L24 -36 L39 -13 L32 16 L8 38 L-23 33Z',p.rim);
    ink('M-30 4 L-16 -22 L10 -31 L30 -13 L18 17 L-9 29 L-28 21Z',p.chip);
    ink('M-27 7 L-8 -19 L13 -21 L5 -3Z',p.glint);
  });
}
function sparkles(p){
  const star=sparkle(p),fleck=pip(p);
  const echo=mark('wink',()=>{
    ink('M-47 2 L-12 -9 L1 -54 L10 -11 L46 0 L9 8 L1 47 L-14 6 Z',p.echo);
    ink('M-21 -1 L-6 -5 L2 -28 L3 1 L0 16 L-4 4 Z',p.light);
  });
  const brush=mark('rays',()=>{
    ink('M-4 27 L12 -31 L23 -47 L17 -17 L1 27Z M14 36 L42 10 L50 9 L41 22Z',p.ray);
    ink('M-19 2 L-37 -28 L-33 -38 L-26 -27 Z M2 24 L16 -28 L6 23 Z',p.tip);
  });
  return act=>{
    // Five soft pulses per loop. Leave the space between planted cells clear.
    // Each glint rises through the crown, trailing one small speck.
    for(const [t,x,y,k,lift,life,accent] of [
      [0,   -.18,.18,1,   .90,1.16,brush],
      [.83,  .15,.04,.80, .81,1.10,null],
      [1.57,-.04,.28,.91, .85,1.18,echo],
      [2.46, .20,.12,.96, .92,1.14,brush],
      [3.23,-.13,.02,.78, .84,1.12,null]]){
      const d=Math.sign(x);
      const path=u=>x+d*(.034*sin(tau*u)-.038*u);
      const rise=u=>y+lift*(u+.12*u*(1-u));
      act(t,life,u=>{
        const open=smooth(u/.39),shut=smooth((u-.52)/.48);
        const a=k*open*(1-shut);
        const width=.251*a*(.30+.70*smooth((u-.10)/.29))*(1-.52*shut);
        key(star,path(u),rise(u),width,.309*a,d*(12-21*u),1-.42*shut);
      });
      act(t+.14,.87,u=>{
        const s=.086*k*sin(PI*u)**.78;
        key(fleck,path(.72*u)-d*.047,y-.08+.58*u,s,s*1.23,d*(14+27*u),.88);
      });
      if(accent!==null)act(t+.38,.55,u=>{
        const v=(.38+.55*u)/life, s=(accent===brush ? .148 : .119)*k*sin(PI*u);
        key(accent,path(v)-d*.079,rise(v)+.14,s,s*1.13,-11*d,.9);
      });
    }
  };
}
effect('honey',()=>sparkles(peach));
effect('jade',()=>sparkles(jade));

effect('petal',()=>{
  // Separate face, curled edge and reverse drawings replace the polished heart shape.
  const open=mark('open',()=>{
    ink('M2 56 Q-6 36 -28 16 L-27 22 Q-52 -6 -43 -35 L-31 -48 L-13 -52 L-7 -38 L5 -49 L25 -47 L37 -39 Q51 -18 33 14 L34 7 Q26 22 9 39 Z','#40202b');
    ink('M0 42 Q-8 27 -23 12 L-21 16 Q-43 -10 -37 -31 L-25 -43 L-17 -44 L-9 -28 L9 -43 L24 -40 Q45 -26 26 9 L27 3 Q21 20 7 32Z','#ee9299');
    ink('M0 40 Q-3 13 -23 1 L-12 5 L-21 -10 L0 9 L3 -11 L6 13 L26 -4 L13 19 L16 11Z','#bd4d68');
    ink('M-34 -15 L-31 -33 L-21 -38 L-23 -24 L-22 -28Z M5 -32 L17 -38 L24 -33 L14 -32 L10 -27Z','#ffd1ae');
    ink('M-1 36 L-7 13 L-1 19 L0 27 L8 13 L4 29Z M16 18 L32 -11 L28 3Z M-26 7 L-20 6 L-14 16Z','#66303e');
  });
  const roll=mark('fold',()=>{
    ink('M-8 51 C-12 31 -36 12 -34 -19 L-32 -16 L-27 -37 L-15 -48 L27 -53 Q42 -50 37 -30 L18 -6 L12 16Z','#3b2029');
    ink('M-7 37 Q-37 -12 -20 -34 L-10 -42 L28 -47 L30 -35 Q1 -25 -7 37Z','#eb8490');
    ink('M-17 9 Q-13 -30 26 -44 L30 -37 L11 -9Z','#ffbcad');
    ink('M-6 33 L-5 3 L16 -23 L5 -1Z M-29 -13 L-20 -2 L-17 11Z','#b44a63');
    ink('M-19 16 L-11 -8 L-14 9 L-7 -4 L-10 14Z','#692939');
  });
  const back=mark('back',()=>{
    ink('M-21 51 Q-23 31 -34 2 Q-47 -41 -13 -51 L0 -48 L4 -38 L24 -45 L43 -28 Q47 -11 29 6 L28 3 L5 22 L8 22Z','#45222b');
    ink('M-17 41 L-28 0 Q-39 -39 -12 -44 L-4 -43 L-1 -29 L22 -38 L35 -26 Q40 -13 20 2 L23 0 L-6 23Z','#da6c82');
    ink('M-16 28 L-15 -6 L-5 1 L22 -32 L32 -22 Q35 -15 19 -3 L20 -9Z','#f39b99');
    ink('M-21 13 L-21 -10 L-17 2 L-13 -14 L-16 12 L-1 6 L-15 22Z','#8b394b');
  });
  const star=sparkle();
  return act=>{
    for(const [t,d,y,size] of [[0,1,.49,1],[.55,-1,.23,.84],[1.07,-1,.64,.98],
        [1.65,1,.06,.82],[2.21,-1,.43,.91],[2.84,1,.66,1.03],[3.46,-1,.02,.81]]){
      act(t,1.43,u=>{
        const lift=out(u/.36),flutter=tau*(u*.91+y*.4);
        const k=.269*size*smooth(u/.15)*(1-smooth((u-.69)/.31));
        const x=d*(.24+.26*lift+.128*sin(flutter));
        const v=y-.19+.37*lift-.76*u*u+.05*sin(2*flutter);
        const tilt=cos(7.1*u+.44);
        const sprite=abs(tilt)<.38?roll:tilt>0?open:back;
        key(sprite,x,v,k*(.45+.55*abs(tilt)),k,d*(36+104*u+37*sin(flutter)));
      });
      act(t+.03,.47,u=>{
        const m=.151*size*sin(PI*u);
        key(star,d*(.26+.165*u),y-.15+.26*u,.9*m,1.1*m,d*11);
      });
      act(t+.31,.89,u=>{
        const k=.139*size*sin(PI*u);
        key(roll,d*(.31+.105*cos(4*u)),y-.15-.58*u+.12*sin(PI*u),k*.82,k,d*(133+98*u));
      });
    }
  };
});

// The second pass uses four short, uneven wisps in a hand-keyed sequence.
// The root lifts away first, the tip splits into one or two motes.
// No reward glints, circles or animated material on the crop itself.
effect('ripe',()=>{
  const ochre='#e1a453',rim='#ffda83',shadow='#ad643a';
  const curl=mark('curl',()=>{
    ink('M14 57 Q18 43 6 24 Q-24 -10 -16 -31 Q-12 -45 13 -56 C-4 -41 -8 -29 -3 -14 C0 -4 16 17 20 30 Q24 45 14 57 Z',ochre);
    ink('M-14 -11 Q-24 -38 13 -56 Q-13 -33 -14 -11Z',rim);
    ink('M8 15 Q30 41 14 57 Q17 40 8 15Z',shadow);
  });
  const drift=mark('drift',()=>{
    ink('M-15 55 Q7 25 0 6 Q-11 -24 -4 -35 Q3 -50 24 -54 Q0 -37 8 -14 Q22 19 4 37 Q-3 46 -15 55Z',ochre);
    ink('M2 -39 Q7 -49 24 -54 L8 -39 3 -29Z',rim);
    ink('M-15 55 Q0 33 1 23 L2 32 10 22 Q6 40 -15 55Z',shadow);
  });
  const fleck=mark('fleck',()=>{
    ink('M-3 46 C-4 28 -34 -11 -20 -34 Q-7 -52 17 -49 Q-1 -32 5 -5 Q13 25 -3 46 Z',rim);
    ink('M-17 -23 Q-3 14 -3 46 L-16 8Z',ochre);
  });
  const crumb=mark('crumb',()=>{
    ink('M-39 18 Q-46 -4 -21 -34 Q-1 -49 17 -38 Q51 -12 34 15 Q27 33 6 41 Q-23 45 -39 18Z','#e8b057');
    ink('M-31 -1 Q-11 -41 15 -27 Q5 -10 -31 -1Z','#ffe897');
  });
  return act=>{
    for(let [start,side,base,len,size] of [[.02,-1,.00,1.42,1],[.66,1,-.31,1.16,.81],[1.39,-1,.18,1.16,.74],[2.03,1,.06,1.42,1.05],[2.73,-1,-.26,1.31,.92],[3.37,1,.19,1.10,.73]]){
      let d=side;
      act(start,len,u=>{
        let x=d*(.29+.185*u+.036*sin(u*tau)), y=base+(.76*u+.13*u*u)*size;
        const sw=sin(PI*clamp(u/.86)), h=.70*(.34+.66*size)*sw**.65;
        const w=.572*(.5+.5*size)*sw**.56;

        if(u<.86){
          let bent=(u-.43)*29-5;
          let q=smooth((u-.38)/.16),a=.97*smooth(u/.14)*(1-smooth((u-.65)/.21));
          if(q<1)key(curl,x,y,w,h,side*bent,a*(1-q));
          if(q>0)key(drift,x,y,w*(1-.57*smooth((u-.56)/.27)),h,side*bent,q*a);
        }
        if(u>.44){
          let v=(u-.44)/.56, k=pow(sin(PI*v),.65);
          key(crumb,x+d*(.072+.08*sin(v*4)),base+(.47+.48*v)*size,.111*k*size,.127*k*size,d*42,.96*k);
          if(size>.88)key(crumb,x-d*(.04+.07*v),base+(.42+.41*v)*size,.068*k,.076*k,21,.81*k);
        }
      });
    }
  };
});
