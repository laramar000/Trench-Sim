const INK=hex('#17110d'),BONE=hex('#ddcda6'),RED=hex('#94281a'),OCH=hex('#b4843c'),OLV=hex('#5c5636');
const load=s=>new Promise(r=>{const i=new Image();i.onload=()=>r(i);i.src=s;});
// A figure's own render cut to flat inks: black, a halftone of colour, bone lights; with a bone keyline round it.
async function cut(src,w,o={}){const im=await load(src),k=w*DPR/im.width,c=document.createElement('canvas');c.width=w*DPR;c.height=im.height*k;const g=c.getContext('2d');g.drawImage(im,0,0,c.width,c.height);
  const W=c.width,H=c.height,d=g.getImageData(0,0,W,H),D=d.data,n=noise(src),A=new Uint8Array(W*H);for(let i=0;i<W*H;i++)A[i]=D[i*4+3]>110?1:0;
  let hs=[];for(let i=0;i<W*H;i+=7)if(A[i])hs.push(D[i*4]*.35+D[i*4+1]*.5+D[i*4+2]*.15);hs.sort((a,b)=>a-b);const q=f=>hs[f*hs.length|0],t1=q(o.lo??.46),t2=q(o.hi??.86),mid=o.mid??OCH,dot=(o.dot??5)*DPR/2,ca=.7,sa=.7;
  const out=g.createImageData(W,H),O=out.data,key=(o.key??3)*DPR;
  const ring=[];for(let t=0;t<6.28;t+=.4)ring.push([Math.round(Math.cos(t)*key),Math.round(Math.sin(t)*key)]);
  for(let y=0;y<H;y++)for(let x=0;x<W;x++){const i=y*W+x;let col=null;if(A[i]){const l=D[i*4]*.35+D[i*4+1]*.5+D[i*4+2]*.15,red=D[i*4]>D[i*4+1]*1.45&&D[i*4]>70,u=(x*ca+y*sa)/dot,v=(x*ca-y*sa)/dot,h=(Math.sin(u*3.14)*Math.sin(v*3.14)+1)/2,gr=(n(x*.5,y*.5)-.5)*8;
      const tone=(l+gr-t1)/(t2-t1);col=tone>1?BONE:tone>.52?(red?RED:mid):tone+ (h-.5)*.75>.22?(red?RED:mid):INK;}
    else if(key){for(const[a,b]of ring){const X=x+a,Y=y+b;if(X>=0&&Y>=0&&X<W&&Y<H&&A[Y*W+X]){col=o.keyc??BONE;break;}}}
    if(col){O[i*4]=col[0];O[i*4+1]=col[1];O[i*4+2]=col[2];O[i*4+3]=255;}}
  g.clearRect(0,0,W,H);g.putImageData(out,0,0);return c;}
function age(g,w,h,o={}){const n=noise('age'),d=g.getImageData(0,0,g.canvas.width,g.canvas.height),D=d.data,W=g.canvas.width;for(let i=0;i<D.length;i+=4){if(!D[i+3])continue;const p=i/4,x=(p%W)/DPR,y=(p/W|0)/DPR;const f=n.f(x*.02,y*.02,4),s=n(x*1.1,y*1.1)*.6+n(x*.3,y*.3)*.4;let wear=s*.6+f*.4>.735?.8:0;
    for(const[a,q]of o.folds??[]){const t=Math.abs((a==='x'?x:y)-q+(n(a==='x'?y*.06:x*.06,3)-.5)*3);wear=Math.max(wear,step(1.6,0,t)*.75*step(.3,.6,n(x*.3,y*.3)));const sh=step(30,0,t)*.12;D[i]*=1-sh;D[i+1]*=1-sh;D[i+2]*=1-sh;}
    const c=mix3([D[i],D[i+1],D[i+2]],o.worn??[205,187,146],wear*.7),k=.86+f*.26;D[i]=c[0]*k;D[i+1]=c[1]*k;D[i+2]=c[2]*k;}g.putImageData(d,0,0);}
