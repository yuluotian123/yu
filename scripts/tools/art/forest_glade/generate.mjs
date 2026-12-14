import {mkdirSync,writeFileSync} from 'node:fs'
import {resolve} from 'node:path'
import {rim, bank, valley} from './valley.mjs'

// Offline source for the forest ArrayMeshes. Run from the Godot project root.
const dir=resolve('.godot/glade')
mkdirSync(dir,{recursive:true})
const write=(name,data)=>writeFileSync(resolve(dir,name),data)
const batches=new Map()
let section='Path',pivot=[0,0,0]
function part(name,x=0,z=0,y=0){section=name;pivot=[x,y,z]}
const {sin,cos,PI,sqrt,max,min,abs,hypot,floor}=Math, tau=2*PI
let seed=427
function r(a=0,b=1){seed=(Math.imul(1664525,seed)+1013904223)>>>0;return a+(b-a)*seed/4294967296}
function pick(a){return a[floor(r(0,a.length))]}
function rgb(c,f=1){return typeof c==='number'?[c>>16,(c>>8)&255,c&255].map(x=>x*f/255):c.map(x=>x*f)}
const add=(a,b)=>a.map((x,i)=>x+b[i]), sub=(a,b)=>a.map((x,i)=>x-b[i]), mul=(v,f)=>v.map(x=>x*f)
function cross([x,y,z],[a,b,c]){return [y*c-z*b,z*a-x*c,x*b-y*a]}
function norm(v){return mul(v,1/(hypot(...v)||1))}
const up=[0,1,0],forward=[0,0,1]
let anchor=[0,0,0], omit=false
class Batch {
 constructor(casts=false){this.casts=casts}
 push(p,n,c,k,uv){

  if(omit)return // Keep the seed sequence stable when opening a view through old foliage.
  let b=batches.get(section)
  if(!b){
   b={pivot,positions:[],normals:[],colors:[],uv:[],custom:[],casters:[]}
   batches.set(section,b)
  }
  b.positions.push(...sub(p,pivot))
  b.normals.push(...n)
  b.colors.push(...rgb(c,.5),1)
  b.uv.push(uv?.[0]||0,uv?.[1]||0)
  b.custom.push(...anchor,k)
  if(this.casts)b.casters.push(...p)
 }
}
const solid=new Batch(true),soft=new Batch(),under=new Batch()
let batch=solid,kind=0
function tri(a,b,c,color,n=null,c2=color,c3=color){
 n=n||norm(cross(sub(b,a),sub(c,a)))
 batch.push(a,n,color,kind);batch.push(b,n,c2,kind);batch.push(c,n,c3,kind)
}
function quad(a,b,c,d,col,n=null,top=col){
 tri(a,b,c,col,n,col,top);tri(a,c,d,col,n,top,top)
}
function panel(o,u,v,c,n){
 let p=sub(sub(o,u),v)
 quad(p,add(p,mul(u,2)),add(add(o,u),v),add(p,mul(v,2)),c,n)
}
function beam(a,b,w,h,c,guide=forward){
 let d=sub(b,a),m=mul(add(a,b),.5),axis=norm(d)
 const old=kind
 if(kind===0)kind=abs(axis[1])>.62?9:10
 let u=mul(norm(cross(axis,abs(guide[0]*axis[0]+guide[1]*axis[1]+guide[2]*axis[2])>.999?up:guide)),w/2)
 let v=mul(norm(cross(u,axis)),h/2)
 for(let [i,j,k] of [[mul(d,.5),u,v],[v,mul(d,.5),u],[u,v,mul(d,.5)]]){
  for(let s of [-1,1])panel(add(m,mul(i,s)),j,k,c,mul(norm(i),s))
 }
 kind=old
}
function box(x,y,z,w,h,d,c){beam([x,y-h/2,z],[x,y+h/2,z],w,d,c)}
function pipe(a,b,R,S,c,N=8,rough=.06){
 let dir=norm(sub(b,a)),u=norm(cross(dir,abs(dir[2])>.96?up:forward)),v=cross(dir,u)
 let vec=t=>add(mul(u,cos(t)),mul(v,sin(t)))
 for(let i=0;i<N;i++){
  let l=vec(i*tau/N),h=vec((i+1)*tau/N),p=add(b,mul(l,S)),q=add(b,mul(h,S))
  quad(add(a,mul(l,R)),add(a,mul(h,R)),q,p,rgb(c,r(1-rough,1+rough)),norm(add(add(l,h),mul(dir,(R-S)*2/hypot(...sub(b,a))))))
  if(S)tri(b,p,q,c,dir)
  if(R)tri(a,add(a,mul(h,R)),add(a,mul(l,R)),c,mul(dir,-1))
 }
}
function cyl(x,y,z,rad,h,col,top=rad,N=10){pipe([x,y,z],[x,y+h,z],rad,top,col,N)}
const lamps=[],walls=[],clearings=[]
const contact=new Uint8Array(2048**2).fill(255)
function shade(x,z,w,d=w,f=.56){

 if(omit)return
 const cx=(x+32)*32,cy=(z+48)*32
 for(let j=max(0,floor(cy-d*32));j<min(2048,cy+d*32);j++){
  for(let i=max(0,floor(cx-w*32));i<min(2048,cx+w*32);i++){
   let falloff=max(0,1-hypot((i+.5-cx)/(32*w),(j+.5-cy)/(32*d)))
   contact[2048*j+i]=Math.round(contact[2048*j+i]*(1-f*falloff))
  }
 }
}
function stone(x,y,z,w,d,h,col,n=7){
 let t=r(0,2),ring=[]
 for(let i=0;i<n;i++){
  let a=t+tau*i/n,f=r(.84,1.1)
  ring.push([w*cos(a)*f,0,d*sin(a)*f])
 }
 let base=[x,y,z],mid=[x,y+h*.72,z],tip=[x+r(-.1,.1)*w,y+h,z]
 for(let i=0;i<n;i++){
  let a=ring[i],b=ring[(i+1)%n],p=add(mid,a),q=add(mid,b),u=add(tip,mul(a,.79)),v=add(tip,mul(b,.79))
  quad(add(base,mul(b,.88)),add(base,mul(a,.88)),p,q,rgb(col,.62))
  quad(q,p,u,v,rgb(col,r(.81,.92)))
  tri(tip,v,u,col,up)
 }
}
function path(z){return -.65+.88*cos(z*.5)+.12*sin(z*1.4)}
function fork(x){return -3.45-.33*x+.35*sin(x*.82)}
function dist(x,z){return min(abs(x-path(z)),abs(z-fork(x))+.23,abs(z+13+.14*x)+.18)}
function ground(){
 batch=under;kind=1
 for(let i=-27;i<27;i++)for(let j=-44;j<12;j++){
  function groundColor(x,z){
   let k=min(1,max(0,(dist(x,z)-.54)*.8))
   return add(mul(rgb(0xc29d66),1-k),mul(rgb(pick([0x7b9b39,0x88a943,0x608942])),k))
  }
  let a=[i,0,j],b=[i+1,0,j],c=[i+1,0,j+1],d=[i,0,j+1]
  tri(a,b,c,groundColor(i,j),up,groundColor(i+1,j),groundColor(i+1,j+1))
  tri(a,c,d,groundColor(i,j),up,groundColor(i+1,j+1),groundColor(i,j+1))
 }
 kind=2
 paving()
 seed=4240358680 // Keep the surrounding vegetation independent of the paving seed.
 for(let i=0;i<2400;i++){
  let x=r(-13,13),z=r(-22,6),s=r(.024,.12)
  if(dist(x,z)<.85||dist(x,z)>1.65)continue
  stone(x,0,z,s,s*.8,.023,pick([0xb79969,0xe3c995,0x817854]),5)
 }
 batch=solid;kind=0
}
const wood=0x703d27,trim=0x452932,light=0xc38345,gold=0xfca337,leaf=0x3e8060
function lantern(x,y,z,s=1){
 let a=kind
 kind=0
 cyl(x,y-.24*s,z,.135*s,.06*s,trim)
 cyl(x,y+.13*s,z,.19*s,.12*s,wood,.065*s,6)
 cyl(x,y+.255*s,z,.045*s,.065*s,gold)
 kind=5;cyl(x,y-.185*s,z,.103*s,.32*s,0xffcd69,.134*s,6)
 kind=0
 for(let i of [-1,1])beam([x+i*.091*s,y-.19*s,z+.046*s],[x+i*.118*s,y+.141*s,z+.066*s],.02*s,.02*s,wood)
 lamps.push([x,y,z+.05,s]);kind=a
}
function roof(x,y,z,w,d,h,col){
 // The curved eaves carry overlapping, staggered courses of clay shingles.
 for(let s of [-1,1]){
  let pt=(u,t)=>[x+s*w*u,y+h*(1-u)*(1-u*.24)+.12*(t/d)**6,z+t]
  let rows=Math.ceil(w/.32),columns=Math.ceil(d*2/.38),step=d*2/columns
  for(let i=0;i<rows;i++){
   let a=i/rows,b=(i+1)/rows
   for(let t=-d;t<d-.001;t+=step){
    let A=pt(a,t),B=pt(b,t),C=pt(b,t+step),D=pt(a,t+step)
    quad(A,B,C,D,trim,norm([s*h,w,0]))
   }
   for(let j=0;j<columns+i%2;j++){
    let t=max(-d,-d+(j-(i%2)*.5)*step)+.004,e=min(d,-d+(j+1-(i%2)*.5)*step)-.004
    const f=b+r(.01,.026),q=rgb(col,r(.82,1.14)),slope=h*(1.24-.48*a)
    const shingle=(v,edge)=>{
     const round=sin(v*PI),height=edge?.056+.044*round:.008
     return add(pt(edge?f+.019*round:a,t+(e-t)*v),[0,height,0])
    }
    kind=8
    for(let segment=0;segment<4;segment++){
     const l=segment*.25,m=l+.25
     const A=shingle(l,false),B=shingle(l,true),C=shingle(m,true),D=shingle(m,false)
     const n=norm([s*slope,w,-.23*w*cos((l+m)*PI*.5)])
     quad(A,D,C,B,rgb(q,.61),n,rgb(q,1.17))
     quad(B,C,add(C,[0,-.068,0]),add(B,[0,-.068,0]),rgb(q,.48),norm([s,-.34,0]))
    }
    kind=0
   }
   for(let t of [-d,d]){
    let A=pt(a,t),B=pt(b,t)
    beam(A,B,.21,.17,wood)
    if(t>0)beam(add(A,[0,.035,.1]),add(B,[0,.035,.1]),.056,.04,light)
   }
  }
  beam(pt(1,-d),pt(1,d),.2,.2,wood)
 }
 for(let a=-d;a<d;a+=.44)pipe([x,y+h+.1,z+a],[x,y+h+.1,z+a+.45],.15,.13,rgb(col,.77))
}
// Trim follows the curve of each lintel. The recessed glass stays behind
// the wooden muntins and their leading strips.
function arch(x,y,z,rise,span,thick,col){
 const pt=t=>[x+span*cos(t),y+rise*sin(t),z]
 for(let i=0;i<18;i++)beam(pt(i*PI/18),pt((i+1)*PI/18),thick,thick*1.42,col)
}
function glassArch(x,y,z,rise,span,c){
 kind=14
 for(let i=0;i<20;i++){
  const pt=t=>[x+span*cos(t),y+rise*sin(t),z]
  tri([x,y-.018,z],pt(PI*i/20),pt(PI*(i+1)/20),c,forward)
 }
 kind=0
}
function windowAt(x,y,z,s=1){
 const top=y+.333*s
 const lit=z>-11?0xffb753:0xffc36e
 box(x,y-.11*s,z,1.1*s,1.01*s,.12,trim)
 kind=14;box(x,y-.123*s,z+.064,.916*s,.94*s,.03,lit);kind=0
 glassArch(x,top,z+.079,.32*s,.47*s,lit)
 arch(x,top,z+.102,.336*s,.51*s,.093,wood)
 arch(x,top,z+.18,.33*s,.509*s,.022,light)
 for(let a of [-.5,0,.5])box(x+a*s,y-.111*s,z+.11,(a===0?.047:.077)*s,.957*s,.066,wood)
 for(let a of [-.581,-.08,.33])box(x,y+a*s,z+.11,1.03*s,.057*s,.089,wood)
 for(let dx of [-1,0,1])beam([x,top,z+.12],[x+dx*.342*s,top+(dx?.214:.3)*s,z+.12],.024,.036,wood)
 box(x,y-.633*s,z+.14,1.235*s,.105,.34,light)
 for(let a of [-1,1]){
  for(let i=0;i<3;i++)box(x+a*(.618+i*.109)*s,y-.108*s,z+.027,.103*s,.993*s,.095,rgb(0x32786e,r(.84,1.28)))
  for(let i of [-1,1])box(x+a*.738*s,y+(i*.353-.113)*s,z+.086,.387*s,.051,.056,0x452f27)
  beam([x+a*.601*s,y-.46*s,z+.09],[x+a*.858*s,y+.21*s,z+.09],.052,.033,0x875536)
 }
 lamps.push([x,y,z+.2,1.6*s])
}
function frontDoor(x,z){
 const y=1.95
 for(let i=-3;i<=3;i++){
  box(x+i*.18,1.085,z+.095,.176,1.75,.138,rgb(0x32726c,r(.84,1.11)))
  box(x+i*.18,1.07,z+.172,.147,1.25,.024,rgb(0x296056,r(.91,1.1)))
 }
 glassArch(x,y,z+.18,.54,.68,0xffac44)
 for(let i=1;i<6;i++){
  let a=PI*i/6
  beam([x,y,z+.205],[x+.69*cos(a),y+.56*sin(a),z+.205],.029,.04,wood)
 }
 for(let a of [-1,1]){
  box(x+a*.698,1.08,z+.113,.152,1.85,.21,wood)
  for(let b of [.31,1.88]){
   box(x+a*.7,b,z+.123,.209,.135,.25,light)
   box(x+a*.7,b-.087,z+.121,.239,.054,.29,trim)
  }
 }
 arch(x,y,z+.157,.58,.713,.16,wood)
 arch(x,y,z+.269,.55,.68,.036,light)
 arch(x,y,z+.243,.68,.78,.036,light)
 for(let a of [.386,1.73,1.94])box(x,a,z+.201,1.304,.097,.105,wood)
 for(let a of [.6,1.56]){
  beam([x-.6,a,z+.202],[x-.24,a,z+.202],.07,.07,0x3a2930)
  pipe([x-.274,a,z+.239],[x-.274,a,z+.257],.033,.033,gold)
 }
 box(x+.425,1.066,z+.199,.135,.25,.052,trim)
 pipe([x+.425,1.085,z+.222],[x+.425,1.085,z+.297],.08,.05,gold,14)
}
function hangingGarden(x,z,w,h){
 const oldSeed=seed
 for(let sign of [-1,1]){
  const sx=x+sign*(w-.06)
  for(let j=0;j<5;j++){
   const xx=sx-sign*j*.235
   const height=r(.19,.54)+(j===0?.886:0)
   for(let k=0;k<height;k+=.142){
    const a=xx+.086*cos(k*4+j*3)
    const b=h-.025-k
    clump(a,b,z+.274,.186,.174,pick([0x35652f,0x487a33,0x7e9f37]),28)
    if(r()>.71)flowers(a,z+.393,b-.247,.247,pick([0xfed573,0xff5c54,0xff9875]))
   }
  }
  const cx=x+sign*w*.586
  for(let i=0;i<6;i++){
   let a=cx+r(-.49,.49)
   clump(a,1.003,z+.469,.232,.18,0x609535,29)
   flowers(a,z+.506,1.04,r(.135,.331),pick([0xff4628,0xff5577,0xff9253,0xfcebc2]))
  }
  for(let dx of [-.466,.466]){
   box(cx+dx,.85,z+.54,.05,.254,.044,trim)
   beam([cx+dx,.521,z+.097],[cx+dx,.76,z+.424],.073,.078,wood)
  }
  for(let i=0;i<8;i++)clump(sx+sign*.23,h+.077,z-.39*i,.348,.211,0x639235,36)
 }
 seed=oldSeed
}
function cottage(id,x,z,w,d,h,col,detail){
 part(id,x,z)
 anchor=[x,z-d,Math.max(w,d)+.42]
 let g=h*.86
 walls.push([x,z-d,w,d]);shade(x,z-d,w*1.6,d*2,.96);shade(x,z,w*1.5,1.2,.85)
 kind=7
 box(x,h/2,z-d,w*2,h,d*2,0xffdda0)
 for(let a of [z,z-2*d])tri([x-w,h-.01,a],[x+w,h-.01,a],[x,h+g,a],0xf9cb89,forward)
 kind=0
 for(let a of [-1,1]){
  box(x+w*a,h*.51,z-2*d,.17,h*1.02,.21,wood)
  for(let i=0;i<7;i++)box(x+w*a,h/2,z-d*2*i/6,.22,h,.17,wood)
  for(let j of [.3,h*.89])box(x+w*a,j,z-d,.24,.15,2*d,wood)
  for(let i=0;i<3;i++){
   let t=z-d*(.38+i*.58)
   box(x+(w+.13)*a,h*.52,t,.1,1.24,.92,trim)
   kind=14;box(x+(w+.195)*a,h*.52,t,.04,1.05,.74,0xf9ad58);kind=0
   box(x+(w+.225)*a,h*.52,t,.06,1.06,.085,wood)
   box(x+(w+.23)*a,h*.56,t,.07,.067,.76,wood)
   for(let ss of [-1,1])box(x+(w+.21)*a,h*.52+.6*ss,t,.19,.084,1.07,wood)
  }
  beam([x+a*w,h,z+.1],[x,h+g,z+.1],.18,.14,wood)
  beam([x+a*w,h-.95,z+.1],[x+a*(w-.9),h,z+.1],.13,.15,wood)
  for(let i=1;i<4;i++)box(x+a*i*w/4,h+g*(1-i/4)*.5,z+.05,.11,g*(1-i/4),.11,wood)
  windowAt(x+a*w*.589,1.59,z+.094,.94)
 }
 for(let yy of [.38,h-.07,h+.18])box(x,yy,z+.09,w*2+.31,.16,.2,wood)
 frontDoor(x,z)
 cyl(x,2.579,z+1.052,.019,.46,wood)
 lantern(x,2.392,z+1.052,.758)
 kind=12
 for(let i=0;i<3;i++)box(x,.045+i*.088,z+.83-.25*i,1.93-.18*i,.09,.65,0xb69672)
 for(let i=-4;i<=4;i++)box(x+w*.225*i,.18,z+.05,w*.22,.34,.29,rgb(0x83736a,r(.77,1.14)))
 kind=0
 roof(x,h-.22,z-d,w+.55,d+.56,g+.47,col)
 windowAt(x,h+.87,z+.16,.87)
 roof(x,2.612,z+.44,1.09,.76,.55,col)
 box(x+w*.55,h+.84,z-d*.88,.67,3.38,.68,0xb68869)
 for(let i of [2.14,2.42])box(x+w*.55,h+i,z-d*.88,.82,.17,.84,wood)
 if(detail)hangingGarden(x,z,w,h)
 if(detail)for(let a of [-1,1]){
  let xx=x+a*w*.586
  box(xx,.86,z+.31,1.23,.27,.43,wood)
  for(let i=0;i<7;i++)flowers(xx+r(-.56,.56),z+r(.26,.49),.96,.391,0xff6d49)
 }
 anchor=[0,0,0]
}

// Leaves, flowers and grasses share a wind field, with a separate stiffness for each.
function blade(o,a,l,h,w,c,k=3){
 // A folded lanceolate leaf with a curved spine.
 const dir=[cos(a),0,sin(a)],side=[-sin(a),0,cos(a)]
 const face=norm([dir[0]*.52,1,dir[2]*.52])
 const point=(t,f)=>add(add(o,mul(dir,l*t)),add(mul(side,f*w),[0,t*h+sin(t*PI)*abs(l)*.24-.19*w*abs(f),0]))
 const old=kind
 kind=k
 for(const sign of [-1,1]){
  let n=norm(add(face,mul(side,.33*sign)))
  let c0=rgb(c,.54),c1=rgb(c,sign===1?1.09:.89)
  tri(o,point(.42,sign*.9),point(.47,0),c0,n,c1,c)
  quad(point(.42,sign*.9),point(.47,0),point(.77,0),point(.72,sign*.66),c1,n,c)
  tri(point(.72,sign*.66),point(.77,0),point(1,0),c,n,c1,rgb(c,1.13))
 }
 kind=old
}
function clump(x,y,z,w,h,c,N=190){
 // Branch sprays use the four alpha-cut silhouettes from oak_sprigs_v2.
 const old=batch;batch=soft
 const count=Math.ceil(N*(y>6?.26:.43))
 for(let i=0;i<count;i++){
  let a=r(0,tau),f=r(-.84,1),k=sqrt(1-f*f)*sqrt(r(.18,1))
  const o=[x+w*k*cos(a),y+h*f,z+w*k*sin(a)]
  const radius=min(w*.51,h*.89)*r(.59,1.09)
  const facing=norm([.83*cos(a)+r(-.68,.68),.69+f*.55+r(-.52,.35),.78*sin(a)+.39])
  const normal=norm(add(facing,[0,.49,0]))
  const side=norm(cross(up,facing)),top=cross(facing,side)
  const turn=a+r(-1.3,1.3)
  const u=mul(add(mul(side,cos(turn)),mul(top,sin(turn))),radius)
  const v=mul(sub(mul(top,cos(turn)),mul(side,sin(turn))),radius)
  const pos=(s,t)=>add(o,add(mul(u,s),mul(v,t)))
  const slot=floor(r(0,4)),tint=rgb(c,(1+f*.34)*r(.78,1.1))
  for(let [s,t] of [[-1,-1],[1,-1],[1,1],[-1,-1],[1,1],[-1,1]]){
   batch.push(pos(s,t),normal,tint,11,[(slot%2)*.5+.25+s*.247,floor(slot/2)*.5+.25+t*.247])
  }
 }
 batch=old
}
function flowers(x,z,y,h,col=pick([0xfff7cc,0xffe878,0xff7344])){
 let old=batch;batch=soft
 let p=[x,y,z],q=[x+r(-.1,.1),y+h*r(.65,1.2),z]
 tri([x-.009,y,z],[x+.009,y,z],q,0x80ae34,up)
 let w=h*r(.12,.19)
 for(let i=0;i<5;i++){
  let a=i*1.257,u=[cos(a),sin(a)*.7,-sin(a)*.67],v=[sin(a),-cos(a)*.7,cos(a)*.67]
  let b=add(q,mul(u,w)),s=mul(v,w*.45)
  const m=add(q,mul(u,w*.72))
  const tip=add(b,[0,w*.12,0])
  tri(q,add(m,s),sub(m,s),0xff9b18,up,col,col)
  tri(tip,sub(m,s),add(m,s),rgb(col,1.23),up,col,col)
 }
 for(let i=0;i<3;i++)blade(p,r(0,tau),r(.04,.2),r(.06,.26),.043,leaf)
 batch=old
}
function grass(){
 const keepClear=walls.concat(clearings)
 seed=872495850
 batch=under
 for(let i=0;i<31000;i++){
  part('Meadow'+floor(i/5000))
  let x=r(-14,14),z=r(-18,6),distRoad=dist(x,z)
  if(distRoad<r(.82,1.38)||keepClear.some(([u,v,w,d])=>abs(x-u)<w&&abs(z-v)<d))continue
  let lush=.56+.17*sin(x*2+z*1.4)+.2*sin(z*3-x*.86)+r(-.2,.25)
  let s=min(1,distRoad-.72)*(.06+.39*lush)*r(.47,1.22)
  let c=pick([0x83ab31,0xa1b539,0x5f992f,0x579443,0x96ba3d])
  for(let j=0;j<4;j++){
   let a=r(0,tau),w=s*r(.06,.19),t=s*r(.45,1.4)
   kind=3
   let v=[x+r(-.072,.072),.005,z+r(-.07,.07)]
   tri(add(v,[-w,0,-w*.4]),add(v,[w,0,w*.4]),add(v,[t*cos(a)*.54,t,t*sin(a)*.54]),rgb(c,.66),[.35*cos(a),.88,.35*sin(a)],rgb(c,.66),rgb(c,1.34))
  }
  kind=0
  if(i%31===0&&distRoad>1.1)for(let j=0;j<9;j++)blade([x,0,z],r(0,tau),r(.12,.46),r(.12,.47),r(.035,.096),pick([0x4e9d54,0x46883e,0x549c39]))
 }
 part('Wildflowers')
 for(let i=0;i<272;i++){
  let x=r(-10,10),z=r(-14,5)
  if(dist(x,z)<1.3)continue
  let c=pick([0xffffd8,0xffc22e,0xff6a30,0xfffceb,0xa298ff]),s=r(.13,.35)
  for(let j=0;j<r(4,12);j++)flowers(x+r(-.44,.44),z+r(-.41,.41),0,s,c)
 }
 batch=solid
}
// Each tube has a continuous tangent-space bark seam and per-vertex normals.
// The same construction follows curving roots from the trunk into the ground.
function limbTube(path,radius,steps,sides,tint,repeat=1,flutes=.06){
 const rings=[]
 let binormal=null,arc=0,last=null
 for(let j=0;j<=steps;j++){
  const t=j/steps,p=path(t),dir=norm(sub(path(min(1,t+.001)),path(max(0,t-.001))))
  if(last)arc+=hypot(...sub(p,last))
  last=p
  const across=norm(cross(dir,binormal||((abs(dir[2])<.92)?forward:up)))
  binormal=norm(cross(across,dir))
  const ring=[]
  for(let i=0;i<=sides;i++){
   let a=tau*i/sides,turn=a+.19*sin(6*t)
   let radial=add(mul(across,cos(a)),mul(binormal,sin(a)))
   let flute=.62*cos(turn*7)+.33*sin(turn*11+t*3)+.37*sin(turn*3-1.3)
   let rr=radius(t)*(1+flutes*flute)
   let color=rgb(tint,1+flutes*flute*.83)
   ring.push({p:add(p,mul(radial,rr)),radial,color,uv:[repeat*i/sides+.34,arc*.44+.12]})
  }
  rings.push(ring)
 }
 for(let j=0;j<=steps;j++)for(let i=0;i<=sides;i++){
  const ring=rings[j],v=ring[i]
  const dy=sub(rings[min(steps,j+1)][i].p,rings[max(0,j-1)][i].p)
  const dx=sub(ring[(i+1)%sides].p,ring[(i+sides-1)%sides].p)
  v.n=norm(add(norm(cross(dy,dx)),mul(v.radial,.48)))
 }
 for(let j=0;j<steps;j++)for(let i=0;i<sides;i++){
  const a=rings[j][i],b=rings[j][i+1],c=rings[j+1][i+1],d=rings[j+1][i]
  for(let v of [a,b,c,a,c,d])batch.push(v.p,v.n,v.color,6,v.uv)
 }
}
function curvingBranch(a,b,c,d,w,end,sides=12){
 const curve=t=>a.map((v,i)=>v*(1-t)**3+3*b[i]*(1-t)**2*t+3*c[i]*(1-t)*t*t+d[i]*t**3)
 limbTube(curve,t=>end+(w-end)*(1-t)**1.25,10,sides,0x886046,1,.113)
}
function tree(x,z,w,h,detail=true){
 if(detail)part("Oak"+(++treeId),x,z)
 const lean=r(-1.3,1.3),v=r(-1,1)
 const center=t=>[x+lean*t+.17*sin(t*7),t*h,z+v*t+.11*sin(t*8)]
 // Preserve grass distribution at former tree sites without exporting invisible trunks.
 const footprints=omit?clearings:walls
 footprints.push([x,z,w*.86,w*.86])
 shade(x,z,w*3.6,w*3.6,.94)
 if(!detail){
  limbTube(center,t=>w*(1-.58*t),4,10,0x694737)
  return
 }
 anchor=[x,z,w+.43]
 const near=z>-9&&abs(x)<6
 const radius=t=>(.83+.67*Math.exp(-t*18)-.43*t+.05*sin(13*t))*w
 limbTube(center,radius,near?60:25,near?72:28,0x8a5940,2,.155)
 for(let i=0;i<8;i++){
  const a=(i+r(-.2,.2))*tau/8,dir=[cos(a),0,sin(a)],side=[-dir[2],0,dir[0]]
  const at=(d,y,k)=>add([x,y*w,z],add(mul(dir,w*d),mul(side,w*k)))
  const sway=r(-.75,.75),height=r(1.32,2.68)
  const from=add(center(height*w/h),mul(dir,.22*w)),joint=at(.93,1.21,0)
  const end=at(r(1.87,2.88),-.14,sway)
  curvingBranch(from,joint,at(1.31,.08,sway),end,w*.49,w*.071,near?22:11)
  shade(end[0],end[2],w*.94,w*.75,.53)
  shade(x+dir[0]*w*1.29,z+dir[2]*w*1.29,w*1.32,w*1.17,.87)
 }
 for(let i=0;i<6;i++){
  const t=r(.41,.78),a=i*2.4,L=r(1.7,3.7),o=center(t)
  const p=add(o,[cos(a)*L*.48,L*.42,sin(a)*L*.48]),q=add(p,[cos(a)*L*.5,L*.64,sin(a)*L*.5])
  curvingBranch(o,add(p,[0,-.57,0]),p,q,w*.49,w*.064)
  for(let j=0;j<3;j++)clump(q[0]+r(-.98,.98),q[1]+r(-.48,.48),q[2]+r(-.98,.98),r(1.25,2.34),r(.65,1.34),pick([0x417a31,0x77a830,0x388346,0x65922e]),170)
 }
 for(let i=0;i<8;i++){
  let a=r(0,tau),u=x+cos(a)*w*1.48,b=z+sin(a)*w*1.48
  clump(u,.18,b,r(.27,.66),r(.14,.4),pick([0x37823e,0x6f9e29]),65)
 }
 anchor=[0,0,0]
}
function fence(x,z,x2,z2,N){
 let last
 walls.push([(x+x2)/2,(z+z2)/2,abs(x-x2)/2,abs(z-z2)/2])
 for(let i=0;i<=N;i++){
  let u=x+(x2-x)*i/N,v=z+(z2-z)*i/N,h=r(.72,.93)
  box(u,h/2,v,.135,h,.15,wood);box(u,h-.047,v,.155,.05,.16,trim)
  cyl(u,h,v,.117,.067,light,.066,8)
  for(let dy of [.24,.59])pipe([u,dy,v+.069],[u,dy,v+.098],.024,.02,0xac854e,8)
  if(last)for(let j of [.24,.59])beam([last[0],j,last[1]],[u,j,v],.12,.081,0xa56732)
  shade(u,v,.42);last=[u,v]
 }
}
function practice(x,z){
 part('Base',x,z)
 walls.push([x,z,.21,.2]);shade(x,z,.74,.57,.93)
 kind=12
 cyl(x,0,z,.365,.09,0x71757d,.347,32)
 cyl(x,.09,z,.347,.058,0x898082,.321,32)
 cyl(x,.148,z,.305,.079,0x887468,.21,32)
 part('Post',x,z,.12/SCALE)
 kind=9
 cyl(x,.22,z,.128,1.33,wood,.135)
 kind=15
 for(let i=0;i<18;i++){
  const y=.45+i*.048
  const c=rgb(0xd79d56,r(.88,1.1))
  cyl(x,y,z,.153,.028,c,.164,20);cyl(x,y+.028,z,.164,.02,c,.153,20)
 }
 kind=0
 for(let y of [.24,.41,1.32,1.51])cyl(x,y,z,.169,.061,0x37313a)
 for(let y of [.31,1.39])cyl(x,y,z,.167,.026,gold)
 part('Arm',x,z,.84)
 pipe([x-.69,.84,z],[x+.69,.84,z],.056,.056,wood)
 for(let i of [-1,1]){
  pipe([x+i*.447,.84,z],[x+i*.685,.84,z],.072,.076,light,18)
  for(let u of [.42,.63])pipe([x+i*u,.84,z],[x+i*(u+.036),.84,z],.079,.079,trim,18)
  pipe([x+i*.68,.84,z],[x+i*.714,.84,z],.075,.061,gold,18)
 }
 part('Post',x,z,.12/SCALE)
 for(let [i,c] of [trim,0xffe6a6,0xc6361d,0xffda8b,0xc83619].entries()){
  let a=z+.134+i*.016,R=[.215,.196,.143,.112,.074][i]
  pipe([x,1.04,a],[x,1.04,a+.026],R,R,c,36,.015)
 }
 cyl(x,1.567,z,.196,.041,0x43343b,.19,32)
 cyl(x,1.608,z,.19,.038,0x625056,.158,32)
 cyl(x,1.646,z,.158,.027,0x8c6040,.114,32)
 for(let i of [0,1])quad([x+.02,1.42,z+.11],[x+.08,1.34,z+.111],[x+.55+i*.09,1.21-i*.18,z+.05],[x+.29,1.35,z+.08],0xd93920,forward)
}
function well(x,z){
 part('Well',x,z)
 anchor=[x,z,1.35]
 walls.push([x,z,1,1]);shade(x,z,2.2)
 kind=12
 for(let j=0;j<4;j++)for(let i=0;i<13;i++){
  let t=i*2*PI/13+j*.23
  function p(a){return [x+.93*cos(a),j*.23+.115,z+.93*sin(a)]}
  beam(p(t),p(t+.47),.23,.34,rgb(0x988879,r(.75,1.23)),[cos(t+.2),0,sin(t+.2)])
 }
 kind=0
 for(let s of [-1,1])box(x+s,1.55,z,.21,2.3,.21,wood)
 pipe([x-1.17,2,z],[x+1.17,2,z],.096,.096,wood,18)
 for(let i=-6;i<=6;i++)pipe([x+i*.038,2,z],[x+i*.038+.034,2,z],.139,.137,light,16)
 cyl(x,.61,z,.019,1.44,light)
 cyl(x,.792,z,.172,.25,wood,.206,18)
 for(let a of [.814,1.012])cyl(x,a,z,.196,.033,trim,.2,18)
 arch(x,1.056,z,.165,.195,.023,trim)
 beam([x+1.17,2,z],[x+1.17,1.62,z+.12],.073,.084,wood)
 pipe([x+1.17,1.62,z+.12],[x+1.44,1.62,z+.12],.055,.055,light)
 for(let i=0;i<9;i++)clump(x+.95*cos(i*1.1),.887,z+.95*sin(i*1.1),.198,.135,0x5c9833,30)
 roof(x,2.32,z,1.54,1.34,1.04,0x32746b)
 for(let i=0;i<9;i++)clump(x-1.36+.13*i,2.47+.063*i,z+1.313,.248,.191,0x638a29,24)
 lantern(x-.96,1.85,z+.24);anchor=[0,0,0]
}
function village(){
 ground()
 cottage('FarmerEast',5.95,-5.28,2.63,2.17,2.95,0xc54c22,true)
 cottage('FarmerWest',-7.22,-2.35,2.6,2.35,3.1,0x33736c,true)
 cottage('Host',-7.2,-11.73,2.66,2.27,3.07,0xbd5127,true)
 cottage('Smith',7.48,-16.6,2.83,2.16,3.35,0xa04426,true)
 cottage('Chief',-1.52,-21.56,3.14,2.41,3.42,0x457074,false)
 cottage('Gatherer',-10.6,-22.68,2.52,2.1,3.01,0xa94f26,false)
 well(-1.81,-11.8);practice(1.82,-.17)
 part('Fences')
 fence(3.21,-1.94,8.21,-2.58,5)
 fence(-3.2,-4.12,-7.4,-4.96,4)
 fence(2.46,-9.4,1.12,-13.36,4)
 seed=2817043095
 tree(-3.36,.23,.79,10.45)
 tree(5.24,1.47,.83,11.85)
 for(let [x,z,w,h] of [[-4.28,-7.3,.91,11],[1.84,-7.84,.47,10.36],[3.77,-12.58,.72,10],[-4.8,-16.8,.72,11],[1.62,-19.7,.51,9],[-10,1,.98,11],[-11,-9,.87,12],[10,-3,.76,10],[-6,4,.45,11],[5,5,.56,12]])tree(x,z,w,h)
 part('DeepWoods')
 seed=3799629443
 for(let i=0;i<148;i++){
  let x=r(-28,28),z=r(-43,5)
  if(abs(x)>12||z<-26){
   omit=bank(x,z)>-1.2 || (x< -13&&x> -19&&z> -25)
   tree(x,z,r(.36,1.11),r(15,29),false)
   omit=false
  }
 }
 part('Woodland')
 for(let i=0;i<165;i++){
  let x=r(-14,14),z=r(-24,4)
  if(dist(x,z)<2.28||hypot(x,z)<3.2)continue
  let s=r(.31,1.12)
  omit=bank(x,z)>-.55 || abs(x)>9.6&&s>.72
  clump(x,s*.46,z,s,s*.71,pick([0x328149,0x478435,0x689f23]),110)
  shade(x,z,s*1.42)
  omit=false
 }
 for(let [x,z] of [[-2.24,.81],[-2.92,-1.1],[3.14,.21],[2.93,-2.4],[-3.7,-5.2],[2.15,-6.8],[3,2.9],[-2.8,3.65],[-4.3,-10.9]]){
  for(let i=0;i<9;i++){
   let a=x+r(-.79,.79),b=z+r(-.36,.36),size=r(.12,.47)
   stone(a,0,b,size,size*.84,size*.86,0x73766a)
   clump(a,size*.72,b,size*.87,size*.39,0x75a132,53)
   shade(a,b,size*1.75)
  }
 }
 seed=2702614302
 part('Bunting')
 // Cable anchored to the old tree and a wayside lamp post.
 let x=-2.35,z=-2.28
 anchor=[x,z,.41]
 cyl(x,0,z,.088,3.08,wood,.065);box(x+.17,2.77,z,1.17,.095,.12,wood)
 beam([x,2.32,z],[x+.46,2.76,z],.084,.09,wood)
 cyl(x+.61,2.48,z,.017,.32,trim);lantern(x+.61,2.24,z)
 shade(x,z,.5);walls.push([x,z,.11,.11])
 anchor=[0,0,0]
 for(let j=0;j<2;j++){
  let a=j?[x,2.97,z]:[-3.29,4.37,.3],b=j?[3.53,4.35,-5.41]:[x,2.97,z]
  let pos=t=>add(add(mul(a,1-t),mul(b,t)),[0,-.48*sin(t*PI),0])
  for(let i=0;i<24;i++){
   let p=pos(i/24),q=pos((i+1)/24)
   pipe(p,q,.012,.012,wood,4)
   if(i%2===0&&i>0&&i<22){
    let m=pos((i+.58)/24)
    tri(p,pos((i+1.22)/24),add(m,[.036,r(-.35,-.18),.07]),pick([0xdf4a23,0xffb538,0xffe6a1,0x298786]),forward)
   }
  }
 }
 part('Meadow')
 grass()
}


// Clip a jittered grid against neighbouring bisectors and bevel the remaining paving stones.
function paving(){
 let sites=[]
 for(let i=-22;i<=22;i++)for(let j=-48;j<=12;j++){
  let x=i*.68+r(-.24,.24),z=j*.56+r(-.22,.22)
  if(dist(x,z)<2.62)sites.push([x,z])
 }
 for(let [x,z] of sites){
  if(dist(x,z)>r(.76,1.19)||r()<.043)continue
  let poly=[[-.66,-.62],[-.66,.62],[.66,.62],[.66,-.62]]
  for(let [a,b] of sites){
   let u=a-x,v=b-z,d=(u*u+v*v)*.5
   if(!d||d>1.82)continue
   let next=[]
   for(let i=0;i<poly.length;i++){
    let p=poly[i],q=poly[(i+1)%poly.length],l=u*p[0]+v*p[1]-d,f=u*q[0]+v*q[1]-d
    if(l<0)next.push(p)
    if(l*f<0)next.push(add(p,mul(sub(q,p),l/(l-f))))
   }
   poly=next
  }
  let s=r(.851,.979),h=r(.027,.058),m=[x,h,z]
  let c=rgb(pick([0xaba9a1,0xbab3a2,0xab9e8d,0xaaaa98,0xb8aa96,0xacaaaa]),r(.93,1.08))
  let ring=[]
  for(let i=0;i<poly.length;i++){
   let a=poly[i],b=poly[(i+1)%poly.length]
   for(let f of [r(.036,.16),r(.79,.97)]){
    let [dx,dz]=add(a,mul(sub(b,a),f));ring.push([dx*s,0,dz*s])
   }
  }
  for(let i=0;i<ring.length;i++){
   let a=ring[i],b=ring[(i+1)%ring.length],u=add(m,mul(a,.92)),v=add(m,mul(b,.92))
   tri(m,u,v,c,up,rgb(c,.96),rgb(c,.96))
   quad(add([x,0,z],a),add([x,0,z],b),v,u,rgb(c,.54),norm(add(a,[0,.29,0])),c)
  }
  shade(x,z,.59,.5,.69)
 }
}
function understory(){
 part('Canopy')
 seed=1464273881
 // Mossy limbs and hanging sprays break up the view above the path.
 function limb(a,b,s){
  curvingBranch(a,add(a,mul(sub(b,a),.47)),add(b,[0,-.64,.07]),b,s,.046,17)
  for(let i=0;i<8;i++){
   let p=add(a,mul(sub(b,a),i/8)),q=add(p,[r(-.53,.54),r(-.64,.21),r(-.5,.6)])
   pipe(p,q,.048,.015,wood,5)
   for(let j=0;j<3;j++){
    let f=r(.31,.75)
    clump(q[0]+r(-.38,.38),q[1]+r(-.19,.23),q[2]+r(-.26,.25),f,f*.7,pick([0x327646,0x36703d,0x478731,0x76a330,0x225e37]),85)
   }
   if(i%3===0){
    batch=soft
    for(let k=0;k<10;k++)blade(add(q,[.07*sin(k),-.07*k,0]),(k%2)*PI+.12,.108,-.116,.051,0x8bb636)
    batch=solid
   }
  }
 }
 anchor=[-3.36,.23,1.22]
 limb([-3.65,3.68,.34],[-1.51,4.75,.84],.24)
 limb([-3.31,3.92,-.14],[-5.98,3.87,-.49],.26)
 anchor=[0,0,0]
 limb([1.84,4.21,-7.84],[-1.26,5.6,-7.38],.27)
 limb([4.8,4.21,1.23],[3.03,4.39,.11],.26)
 limb([-4.28,4.51,-7.3],[-1.39,5.22,-6.46],.31)
 for(let i=0;i<100;i++){
  let x=r(-16,16),z=r(-25,-11),y=r(3.5,8)
  if(abs(x)<5&&z>-19)continue
  omit=(x>6.8 || z< -21&&x>1.5) && y<6.8
  clump(x,y,z,r(1.7,3.2),r(.85,2.16),pick([0x316837,0x467934,0x719231]),142)
  omit=false
 }
 for(let i=0;i<48;i++){
  let x=pick([-1,1])*r(10.6,20),z=r(-22,2)
  omit=x> -16.7
  clump(x,r(.6,2.9),z,2.6,2.1,0x387544,139)
  omit=false
 }
 anchor=[-3.36,.23,1.22]
 part('Oak1',-3.36,.23)
 for(let i=0;i<20;i++){
  let a=r(-.18,2.86),y=r(.46,1.99),w=.72+.43*Math.exp(-y*1.5)
  let px=-3.35+w*cos(a),pz=.23+w*sin(a)
  clump(px,y,pz,.256,.175,0x5a961e,57)
 }
 for(let [x,y,z,s] of [[-2.57,1.22,.66,.24],[-2.45,1.07,.67,.153],[-2.67,.95,.81,.16],[-3.04,1.61,.93,.19],[-2.89,1.55,.93,.11]]){
  for(let i=0;i<7;i++){
   const R=t=>s*Math.cos(t/7*PI*.49)
   const Y=t=>y+s*.38*Math.sin(t/7*PI*.49)
   cyl(x,Y(i),z,R(i),Y(i+1)-Y(i),i===0?0xffb24c:rgb(0xb3431d,1.29-i*.076),R(i+1),24)
  }
  cyl(x,y-.032,z,s*.64,.035,0xffda95,s,24)
 }
 anchor=[0,0,0]
 part('Verge')
 for(let [x,z] of [[-1.52,1.18],[-2.16,.03],[1.71,1.91],[2.68,.13],[2.29,-1.6],[-1.47,-1.58],[4.06,-3.01],[-2.3,2.64],[-2.76,-5.92],[1.56,-6.9]]){
  for(let i=0;i<22;i++){
   let u=x+r(-.51,.51),v=z+r(-.36,.36)
   if(dist(u,v)<1.09)continue
   flowers(u,v,0,r(.24,.49),pick([0xfff4d3,0xfffcf2,0xff991f,0xff6525,0xffbd33]))
  }
 }
 for(let i=0;i<215;i++){
  let x=r(-5,6),z=r(-10,3)
  if(dist(x,z)<.64&&r()<.82)continue
  blade([x,.065,z],r(0,tau),r(.039,.125),.005,.03,pick([0xe9a227,0xd35b27,0xc58726,0xffc737]))
 }
}


// Orthographic depth of fixed geometry. Match the reference sun at
// (25.6, 40, 4.8), looking towards (0, 0, -8) in a 42 m square.
function bakeDepth(){
 const side=3072,depth=new Uint16Array(side*side).fill(65535)
 const z=norm([.64,1,.32]),x=norm(cross(up,z)),y=cross(z,x)
 const dot=(v,x,y,z)=>v[0]*x+v[1]*y+v[2]*z
 for(const {casters:p} of batches.values()){
  for(let i=0;i<p.length;i+=3){
   const X=p[i],Y=p[i+1],Z=p[i+2]+8
   p[i]=(dot(x,X,Y,Z)/42+.5)*side-.5
   p[i+1]=(dot(y,X,Y,Z)/42+.5)*side-.5
   p[i+2]=(hypot(25.6,40,12.8)-dot(z,X,Y,Z)-.1)*65535/83.9
  }
  for(let i=0;i<p.length;i+=9){
   const ax=p[i],ay=p[i+1],az=p[i+2],bx=p[i+3],by=p[i+4],cx=p[i+6],cy=p[i+7]
   const k=(bx-ax)*(cy-ay)-(cx-ax)*(by-ay)
   if(abs(k)<.00001)continue
   const left=max(0,Math.ceil(min(ax,bx,cx))),right=min(side-1,max(ax,bx,cx))
   const top=max(0,Math.ceil(min(ay,by,cy))),bottom=min(side-1,max(ay,by,cy))
   for(let b=top;b<=bottom;b++)for(let a=left;a<=right;a++){
    const u=((a-ax)*(cy-ay)-(b-ay)*(cx-ax))/k,v=((b-ay)*(bx-ax)-(a-ax)*(by-ay))/k
    if(u<0||v<0||u+v>1)continue
    const d=Math.round(az+(p[i+5]-az)*u+(p[i+8]-az)*v)
    if(d>=0&&d<depth[b*side+a])depth[b*side+a]=d
   }
  }
 }
 write('sun.bin',Buffer.from(depth.buffer))
}
const SCALE=1.54/1.82
let treeId=0
village()
understory()
// Dip the ground and its cover together under the eastern waterline.
for(const [name,b] of batches){
 if(name!=='Path'&&!name.startsWith('Meadow')&&name!=='Verge')continue
 const p=b.positions
 for(let i=0;i<p.length;i+=3)p[i+1]-=min(1,max(0,bank(p[i],p[i+2])))*1.7
}
seed=82153
valley({part,r,pick,rgb,tri,quad,beam,pipe,cyl,shade,stone,blade,flowers,clump,lantern,limbTube,
 material:id=>{const previous=kind;kind=id;return previous},
 paint:(id=0,casts=false)=>{kind=id;batch=casts?solid:soft}})
const noise=new Uint8Array(65536)
seed=321
for(let i=0;i<noise.length;i++){r();noise[i]=seed>>>24}
write('noise.bin',noise)
write('contact.bin',contact)
bakeDepth()
const meshes=[]
for(const [name,b] of batches){
 const count=b.positions.length/3
 if(count%3)throw Error(name)
 meshes.push({name,pivot:b.pivot,count})
 write(name+'.bin',Buffer.concat(['positions','normals','colors','uv','custom'].map(k=>Buffer.from(new Float32Array(b[k]).buffer))))
}
write('layout.json',JSON.stringify({meshes,walls,rim,lamps:lamps.sort((a,b)=>b[2]-a[2]),scale:SCALE},null,2))
console.log('Exported',meshes.length,'meshes,',meshes.reduce((n,v)=>n+v.count,0)/3,'triangles')
