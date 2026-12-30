// Materials drawn in code: every plank, plate and sheet is original and made here.
let DPR = 2; // pixels per drawn unit; bake.js sets it per picture
function rng(s){let h=1779033703^String(s).length;for(const c of String(s)){h=Math.imul(h^c.charCodeAt(0),3432918353);h=h<<13|h>>>19;}return()=>{h=Math.imul(h^h>>>16,2246822507);h=Math.imul(h^h>>>13,3266489909);return((h^=h>>>16)>>>0)/4294967296;};}
function noise(seed){const r=rng(seed),P=new Float32Array(65536);for(let i=0;i<65536;i++)P[i]=r();
  const at=(x,y)=>P[((x&255)+((y&255)<<8))];const s=t=>t*t*(3-2*t);
  const n=(x,y)=>{const X=Math.floor(x),Y=Math.floor(y),u=s(x-X),v=s(y-Y);return(at(X,Y)*(1-u)+at(X+1,Y)*u)*(1-v)+(at(X,Y+1)*(1-u)+at(X+1,Y+1)*u)*v;};
  n.f=(x,y,o=4)=>{let a=.5,t=0,m=0;for(let i=0;i<o;i++){t+=a*n(x,y);m+=a;a*=.5;x=x*2.03+17;y=y*2.03+9;}return t/m;};return n;}
function pix(w,h,fn){const c=document.createElement('canvas');c.width=Math.round(w*DPR);c.height=Math.round(h*DPR);const g=c.getContext('2d'),d=g.createImageData(c.width,c.height);let i=0;
  for(let y=0;y<c.height;y++)for(let x=0;x<c.width;x++){const p=fn(x/DPR,y/DPR);d.data[i++]=p[0];d.data[i++]=p[1];d.data[i++]=p[2];d.data[i++]=p[3]===undefined?255:p[3]*255;}
  g.putImageData(d,0,0);g.scale(DPR,DPR);return[c,g];}
const mix=(a,b,t)=>a+(b-a)*t,cl=(x,a=0,b=1)=>Math.max(a,Math.min(b,x)),hex=h=>[1,3,5].map(i=>parseInt(h.slice(i,i+2),16));
const mix3=(a,b,t)=>[mix(a[0],b[0],t),mix(a[1],b[1],t),mix(a[2],b[2],t)];
const step=(a,b,x)=>cl((x-a)/(b-a));

// A sheet of paper. o: tone, torn ('trbl' sides torn), folds [[axis,pos]], stain, grime, rad
function paper(w,h,o={}){const n=noise(o.seed??w+'p'+h),t=hex(o.tone??'#cbb891'),d=hex(o.dark??'#6b4a25'),torn=o.torn??'',r=rng((o.seed??1)+'s');
  const rings=[...Array(o.stain??0)].map(()=>[r()*w,r()*h,24+r()*30]);const amp=o.amp??5;
  const[c]=pix(w,h,(x,y)=>{const f=n.f(x*.011,y*.011,4),fine=n(x*.9,y*.9),fib=n(x*.25,y*1.4);
    const eR=(s,p)=>torn.includes(s)?(n.f(p*.07+(s.charCodeAt(0)),2,4))*amp*2.4+n(p*.7,s.charCodeAt(0))*1.6:(n(p*.2,s.charCodeAt(0))*.7);
    const ds=[y-eR('t',x),w-x-eR('r',y),h-y-eR('b',x),x-eR('l',y)],e=Math.min(...ds);const te=Math.min(torn.includes('t')?ds[0]:99,torn.includes('r')?ds[1]:99,torn.includes('b')?ds[2]:99,torn.includes('l')?ds[3]:99);
    let k=(f-.5)*.9+(fine-.5)*.10+(fib-.5)*.07;let col=mix3(t,d,cl(.10-k*.55+step(o.vig??26,0,e)*.34+(o.grime??0)*step(.5,.78,f)));
    for(const[a,p]of o.folds??[]){const q=(a==='x'?x-p*w:y-p*h)+(n(a==='x'?y*.05:x*.05,8)-.5)*2;const wear=step(2.2,0,Math.abs(q));col=mix3(col,q>0?[255,246,220]:[40,26,12],step(26,0,Math.abs(q))*.13);if(wear)col=mix3(col,[240,228,200],wear*.5*step(.4,.6,n(x*.2,y*.2)));}
    for(const[sx,sy,sr]of rings){const q=Math.hypot(x-sx,y-sy)+(n(x*.05,y*.05)-.5)*8;col=mix3(col,d,step(5,0,Math.abs(q-sr))*.3+step(sr,sr-6,q)*.08);}
    if(te<2.4)col=mix3(col,o.edge?hex(o.edge):[238,228,205],.75);return[...col,cl(e*1.6)];});return c;}

// Printed ink with a rough edge and missed spots. o: ink, solid
function ink(w,h,o={}){const n=noise(o.seed??w+'i'+h),t=hex(o.ink??'#17120f'),am=o.amp??2.2;const[c]=pix(w,h,(x,y)=>{const j=(p,s)=>n.f(p*.16,s,3)*am*1.7+n(p*.9,s+4)*.8;const e=Math.min(y-j(x,1),h-y-j(x,2),x-j(y,3),w-x-j(y,4));
  const f=n.f(x*.02,y*.02,3),g=n(x*1.2,y*1.2),g2=n(x*.35,y*.35);const miss=step(.80,.93,g*.55+g2*.28+(1-f)*.42)*(o.miss??.85);const k=.92+(f-.5)*.35;return[t[0]*k,t[1]*k,t[2]*k,cl(e*1.6)*(1-miss)*(o.a??1)];});return c;}

// A strand of barbed wire along points, drawn on a canvas context.
function wire(g,pts,o={}){const r=rng(o.seed??'w');const L=[];for(let i=0;i<pts.length-1;i++){const[a,b]=[pts[i],pts[i+1]],len=Math.hypot(b[0]-a[0],b[1]-a[1]),sag=o.sag??.05;for(let t=0;t<1;t+=2/len)L.push([mix(a[0],b[0],t),mix(a[1],b[1],t)+Math.sin(t*Math.PI)*len*sag]);}
  g.save();g.lineCap='round';g.shadowColor='rgba(0,0,0,.6)';g.shadowOffsetX=1*DPR;g.shadowOffsetY=2*DPR;g.shadowBlur=2*DPR;const W=o.w??1.3;
  for(const ph of[0,Math.PI]){g.beginPath();L.forEach((p,i)=>{const y=p[1]+Math.sin(i*.55+ph)*W*.9;i?g.lineTo(p[0],y):g.moveTo(p[0],y);});g.strokeStyle=ph?'#5d4736':'#231811';g.lineWidth=W;g.stroke();}
  g.shadowColor='transparent';const gap=o.gap??19;for(let i=gap/2|0;i<L.length;i+=gap*(1.1+r()*.7)|0){const[x,y]=L[i],s=(o.barb??5)*(.6+r()*.5),a=r()*1.5-.75;g.strokeStyle='#77604c';g.lineWidth=W*.95;for(const q of[-1,1]){g.beginPath();g.moveTo(x-Math.sin(a)*s-q*1.6,y-Math.cos(a)*s*1);g.lineTo(x+Math.sin(a+q*.5)*s+q*1.6,y+Math.cos(a+q*.5)*s);g.stroke();}g.fillStyle='#4a3728';g.fillRect(x-2,y-1.4,4,2.8);}g.restore();}
