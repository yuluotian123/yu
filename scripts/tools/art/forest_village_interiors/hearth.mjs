// Offline mesh authoring for the six walkable rooms. Coordinates are in Godot metres.
// The footprint, storage and portals belong to the authored gameplay scenes.
import {mkdirSync,writeFileSync} from 'node:fs'
import {resolve} from 'node:path'
const out=resolve('.godot/hearth')
mkdirSync(out,{recursive:true})
const write=(f,a)=>writeFileSync(resolve(out,f),a)
const {sin,cos,PI,min,max,abs,floor,ceil,hypot,pow}=Math,T=2*PI
const rgb=(c,f=1)=>(typeof c==='number'?[c>>16,c>>8&255,c&255].map(v=>v/255):c).map(v=>v*f)
const add=(a,b)=>a.map((v,i)=>v+b[i]), sub=(a,b)=>a.map((v,i)=>v-b[i])
const mul=(a,k)=>a.map(v=>k*v), mid=(a,b,t=.5)=>add(mul(a,1-t),mul(b,t))
const cross=([x,y,z],[a,b,c])=>[y*c-z*b,z*a-x*c,x*b-y*a],unit=a=>mul(a,1/(hypot(...a)||1))
let seed=1
function rand(a=0,b=1){seed=(Math.imul(seed,1664525)+1013904223)>>>0;return a+(b-a)*seed/4294967296}
const pick=a=>a[floor(rand()*a.length)]
const ink=0x291e28,dark=0x4f2e29,oak=0x87462a,honey=0xc27a43,edge=0xe4a157,
 brass=0xe49c3d,linen=0xffe0a1,iron=0x414454,green=0x43815d,clay=0xb74a2b,
 jade=0x338276,red=0xbd382e,black=0x160f1d
const plain=0,wx=1,wy=2,wz=3,plaster=4,rock=5,metal=6,fabric=7,carpet=8,
 leaf=9,glow=10,fire=11,glass=12,ceramic=13,quilt=14,curtain=15,ember=16,canvas=17
const sources=[
 ['01_chief',6.2,5,0x982f30,0x246363,0xeeb85b],
 ['02_host',4.4,4.8,0x267875,0xc04b2e,0xd9bb72],
 ['03_smith',5.4,4.8,0x2f5667,0xa44324,0xf1a550],
 ['07_gatherer',5.2,4.8,0x34684e,0xb75625,0xeebf60],
 ['08_farmer_east',6.2,5.2,0x267474,0xcf5726,0xffc14c],
 ['09_farmer_west',6.4,4.8,0xb23837,0x405682,0xeeae43]
]
let name,X,Z,accent,contrast,gilt,chief,host,smith,gather,east,west,parts,batch
let lights
function group(label,x=0,y=0,z=0){
 batch={label,pivot:[x,y,z],v:[],n:[],c:[],uv:[],id:[]};parts.push(batch)
}
const UP=[0,1,0],F=[0,0,1],R=[1,0,0],zero=[0,0]
function vertex(p,n,c,k,uv){
 batch.v.push(...p);batch.n.push(...n);batch.c.push(...c,1)
 batch.uv.push(...uv);batch.id.push(k)
}
function tri(a,b,c,col,k=0,n,ta=zero,tb=zero,tc=zero){
 n=n||unit(cross(sub(b,a),sub(c,a)))
 const tint=rgb(col)
 vertex(a,n,tint,k,ta);vertex(c,n,tint,k,tc);vertex(b,n,tint,k,tb)
}
function quad(a,b,c,d,col,k=0,n,uv){
 tri(a,b,c,col,k,n,uv?.[0],uv?.[1],uv?.[2])
 tri(a,c,d,col,k,n,uv?.[0],uv?.[2],uv?.[3])
}
function board(a,b,w,h,col,k,bevel){
 const axis=unit(sub(b,a)),len=hypot(...sub(a,b))
 if(len<.0001)return
 let u=unit(cross(axis,abs(axis[2])>.95?UP:F)),v=unit(cross(u,axis))
 const t=bevel??min(.012,w*.095,h*.095,len*.1)
 w/=2;h/=2
 const corners=t>.001?
 [[w-t,h],[t-w,h],[-w,h-t],[-w,t-h],[t-w,-h],[w-t,-h],[w,t-h],[w,h-t]]:[[w,h],[-w,h],[-w,-h],[w,-h]]
 k??=abs(axis[1])>.67?wy:abs(axis[2])>.67?wz:wx
 const vs=corners.map(([i,j])=>add(mul(u,i),mul(v,j)))
 for(let i=0;i<vs.length;i++){
  const p=vs[i],q=vs[(i+1)%vs.length],n=unit(cross(axis,sub(q,p)))
  const tint=(t>.001&&i%2)?rgb(col,1.12):col
  quad(add(a,p),add(a,q),add(b,q),add(b,p),tint,k,n)
  tri(a,add(a,p),add(a,q),col,k,mul(axis,-1));tri(b,add(b,q),add(b,p),col,k,axis)
 }
}
function box(x,y,z,w,h,d,c,k,t=0){
 board([x,y-h*.5,z],[x,y+h*.5,z],w,d,c,k??(w>=max(d,h)?wx:h>=d?wy:wz),t)
}
const trim=(x,y,z,w,h,d,c=oak,k)=>box(x,y,z,w,h,d,c,k,min(.012,min(w,h,d)*.16))
function rod(a,b,rad,c,k=0,N=8,top=rad){
 let axis=unit(sub(b,a)),u=unit(cross(axis,abs(axis[2])>.95?UP:F)),v=cross(axis,u)
 let off=i=>add(mul(u,cos(T*i/N)),mul(v,sin(T*i/N)))
 for(let i=0;i<N;i++){
  let p=off(i),q=off(i+1)
  quad(add(a,mul(p,rad)),add(a,mul(q,rad)),add(b,mul(q,top)),add(b,mul(p,top)),c,k,unit(add(p,q)))
  tri(a,add(a,mul(q,rad)),add(a,mul(p,rad)),c,k,mul(axis,-1))
  tri(b,add(b,mul(p,top)),add(b,mul(q,top)),c,k,axis)
 }
}
const cyl=(x,y,z,r,h,c,k=0,n=12,top=r)=>rod([x,y,z],[x,y+h,z],r,c,k,n,top)
// Revolved profiles for spun brass, earthenware, turned posts and woven baskets.
function turn(x,y,z,profile,c,k=ceramic,n=14){
 const pt=([h,r],a)=>[x+r*cos(a),y+h,z+r*sin(a)]
 for(let j=1;j<profile.length;j++){
  let l=profile[j-1],u=profile[j]
  for(let i=0;i<n;i++){
   let a=i*T/n,b=(i+1)*T/n,m=(a+b)/2
   const dn=u[0]-l[0],N=unit([dn*cos(m),l[1]-u[1],dn*sin(m)])
   quad(pt(l,a),pt(u,a),pt(u,b),pt(l,b),u[2]??c,u[3]??k,N)
  }
 }
}
function blob(x,y,z,a,b,d,c,k=0,N=9,M=6,e=1){
 const sp=t=>Math.sign(t)*pow(abs(t),e)
 const p=(u,v)=>[x+a*sp(cos(u))*sp(cos(v)),y+b*sp(sin(v)),z+d*sp(sin(u))*sp(cos(v))]
 for(let i=0;i<N;i++)for(let j=0;j<M;j++){
  let u=i*T/N,v=j*PI/M-PI/2,h=u+T/N,g=v+PI/M
  quad(p(u,v),p(u,g),p(h,g),p(h,v),c,k,unit([cos((u+h)/2)*cos((v+g)/2)/a,sin((v+g)/2)/b,sin((u+h)/2)*cos((v+g)/2)/d]))
 }
}
function ring(x,y,z,r,t,c,k=metal,n=18){
 for(let i=0;i<n;i++){
  const a=T*i/n,b=T*(i+1)/n
  rod([x+cos(a)*r,y+sin(a)*r,z],[x+cos(b)*r,y+sin(b)*r,z],t,c,k,5)
 }
}
function jar(x,y,z,r,h,c,thin=false){
 const pr=thin?[[0,.7],[.07,.76],[.56,.83],[.69,.72],[.76,.32],[.92,.32],[.93,.4],[1,.4],[1,.26],[.94,.22,ink]]:
 [[0,.57],[.07,.71],[.44,1],[.72,.92],[.85,.67],[.93,.67],[.95,.77],[1,.77],[1,.55],[.86,.54,ink]]
 turn(x,y,z,pr.map(([a,b,t])=>[a*h,b*r,t]),c)
 cyl(x,y+h*.86,z,r*(thin?.26:.55),.006,ink)
 if(thin){
  cyl(x,y+h*.98,z,r*.28,h*.105,honey,wy)
  if(rand()>.36)cyl(x,y+h*.27,z,r*.822,h*.23,linen,fabric)
 }else{
  cyl(x,y+h*.65,z,r*.969,h*.065,rgb(linen,.91),ceramic,14,r*.94)
  cyl(x,y+h*.56,z,r*.997,h*.024,gilt,ceramic,14,r*.992)
 }
}
function book(x,y,z,w,d,h,c){
 box(x,y+h*.5,z,w-.01,h*.83,d-.02,0xe0b575,fabric)
 for(let o of [.06,.94])box(x,y+h*o,z,w,h*.14,d,c,fabric)
 trim(x,y+h*.5,z+d/2,w,h,.026,c)
 for(let t of [-.37,.37])box(x+t*w,y+h*.5,z+d/2+.014,.01,h,.005,brass,metal)
}
function leafy(a,b,w,c,tilt=0){
 const direction=unit(sub(b,a)),s=mul(unit(cross(direction,[sin(tilt),.2,cos(tilt)])),w)
 const m=add(mid(a,b,.49),[0,w*.81,0]),p=add(m,s),q=sub(m,s),v=add(m,[0,w*.18,w*.45])
 quad(a,p,b,v,rgb(c,.77),leaf);quad(a,v,b,q,rgb(c,1.14),leaf)
}
function greenery(x,y,z,h,count=22,flowers=false){
 for(let j=0;j<count;j++){
  const a=j*2.4,l=rand(.35,1.1)*h,r=rand(.18,.73)*l
  const p=[x+r*cos(a),y+l*(1.09-r/l*.8),z+r*sin(a)]
  const start=[x,y,z],m=mid(start,p,.28)
  rod(start,m,.007,0x779043,leaf,4)
  leafy(m,p,l*rand(.08,.19),pick([0x87aa3f,0x327252,0x479557,0xc0c960,0x71ad44]),a)
  if(flowers&&j%5===0){
   const [u,v,w]=p
   rod(start,p,.005,green,leaf,4)
   for(let i=0;i<8;i++){
    let t=T*i/8
    blob(u+h*.085*cos(t),v+h*.085*sin(t),w,.043*h,.057*h,.043*h,east?0xffb413:pick([0xffec9d,0xffaf50,0xfff0cc]),leaf,5,3)
   }
   blob(u,v,w+h*.036,h*.065,h*.067,h*.041,east?dark:brass,plain,7,4)
  }
 }
}
function plant(x,y,z,r,c=clay,h=r*2.7,flowers=false){
 jar(x,y,z,r,r*1.36,c)
 greenery(x,y+r*1.28,z,h,flowers?20:16,flowers)
}
function vine(x,y,z,width,drop,count){
 for(let i=0;i<count;i++){
  const xx=x+rand(-width,width),len=rand(.23,1)*drop,jitter=rand(0,T)
  let a=[xx,y,z]
  for(let j=1;j<=ceil(len/.065);j++){
   const q=[xx+.05*sin(j*.8+jitter),y-j*.058,z+.023*cos(j)]
   rod(a,q,.005,green,leaf,4)
   const d=j%2?-1:1
   leafy(q,add(q,[d*rand(.05,.15),rand(-.09,.06),rand(.025,.09)]),rand(.03,.066),pick([0x689b35,0x8fba3b,0x397a48,0x427447,0x4d944a]))
   a=q
  }
 }
}
function lantern(x,y,z,s=1,hang=false){
 const r=.105*s
 if(hang){
  rod([x,y+.23*s,z],[x,3.18,z],.009,iron,metal)
  ring(x,y+.27*s,z,.05*s,.012,brass)
 }
 turn(x,y,z,[[-.23*s,0],[-.195*s,r*.63],[-.145*s,r*1.32],[-.113*s,r],[.117*s,r,0xffc343,glow],[.12*s,r*1.43],[.188*s,r*.66],[.19*s,r*.47],[.24*s,r*.42],[.24*s,0]],dark,metal,8)
 for(let i=0;i<6;i++){
  const a=T*i/6
  cyl(x+cos(a)*r,y-.14*s,z+sin(a)*r,.008*s,.28*s,brass,metal,5)
 }
 for(let d of [-1,1])cyl(x,y+d*.14*s,z,r*1.32,.017*s,brass,metal,8)
 lights.push([x,y,z,s*.77])
}
function candle(x,y,z,h=.13){
 cyl(x,y,z,.06,.024,brass,metal)
 cyl(x,y+.024,z,.033,h,linen,plain)
 const pt=[x,y+h+.059,z]
 blob(...pt,.02,.045,.02,0xffcc55,fire,7,4)
 lights.push([...pt,.28])
}
function shell(){
 group('Architecture')
 const floorColor=pick([0xa56941,0xa46139,0x9c603b])
 box(0,-.118,0,X*2+.27,.17,Z*2+.32,ink)
 const n=ceil(X*2/(smith?.49:.24)),w=2*X/n
 for(let i=0;i<n;i++){
  let x=(i+.5)*w-X
  for(let z=-Z;z<Z-.001;){
   let d=min(smith?rand(.4,.75):rand(1.18,2.85),Z-z)
   trim(x,-.047,z+d/2,w-.004,.094,d-.005,rgb(smith?0x847775:floorColor,rand(.77,1.24)),smith?rock:wz)
   if(!smith&&d>.18)for(let side of [-1,1]){
    cyl(x+side*.071,.001,z+.057,.01,.002,dark,metal,5)
   }
   z+=d
  }
 }
 // Panelled wainscot, rafters, carved timber frame, stepped front cutaway.
 let wall=smith?0x84776a:gather?0xb57244:west?0xebc49c:0xebc78f
 box(0,1.53,-Z-.118,2*X+.28,3.16,.21,wall,plaster)
 for(let d of [-1,1]){
  box(d*(X+.055),1.51,0,.15,3.08,Z*2+.2,wall,plaster)
  for(let i=0;i<ceil(Z*2/.19);i++){
   const z=-Z+.095+i*.19
   box(d*(X-.028),.421,z,.056,.855,.187,rgb(oak,rand(.57,1.12)),wy)
  }
  for(let x=-X+.085;x<X;x+=.17)if(d<0)box(x,.439,-Z+.039,.167,.89,.083,rgb(oak,rand(.67,1.06)),wy)
  for(let [y,w,c] of [[.08,.125,dark],[.17,.029,honey],[.82,.079,dark],[.88,.033,honey],[2.14,.15,dark],[2.235,.033,honey],[2.57,.19,dark]]){
   trim(d*(X-.074),y,0,.13,w,Z*2,c)
   if(d<0)trim(0,y,-Z+.083,X*2,w,.15,c)
  }
  for(let z of [-Z+.11,-.73,.94,Z-.07]){
   trim(d*(X-.086),1.48,z,.204,3.04,.18,dark,wy)
   trim(d*(X-.196),1.03,z,.045,2.06,.135,oak,wy)
   for(let y of [.25,.83,2.09,2.38])trim(d*(X-.1),y,z,.27,.074,.237,honey)
   if(z<0)board([d*(X-.111),1.71,z],[d*(X-.111),2.57,z+.78],.117,.15,oak)
  }
  for(let xx of [X-.14,.97]){
   let x=d*xx
   trim(x,1.52,-Z+.07,.17,3.12,.19,dark,wy)
   trim(x,1.55,-Z+.168,.088,3.1,.022,oak,wy)
   for(let y of [.82,2.12,2.35])trim(x,y,-Z+.08,.24,.135,.244,honey)
   board([x,1.7,-Z+.09],[x+(xx>.98?-d:d)*.49,2.19,-Z+.09],.135,.12,oak)
  }
  const w=X-.68
  trim(d*(.68+w/2),.075,Z,w,.15,.18,oak)
  trim(d*(.68+w/2),.166,Z,w,.058,.20,honey)
  trim(d*.675,.146,Z,.112,.31,.16,dark)
  cyl(d*.675,.304,Z,.071,.029,brass,metal)
  // Narrow light behind the door jamb.
  trim(d*.67,.11,Z-.106,.025,.19,.014,0xffb747,glow)
 }
 trim(0,.021,Z,1.26,.042,.20,honey)
 for(let x=-X+.23;x<X;x+=.46)board([x,2.97,-Z],[x,2.97,Z],.16,.206,dark)
 box(0,3.106,0,X*2,.15,2*Z,ink)
 // Side walls get painted panels and racks, instead of a second invisible room.
 for(let d of [-1,1]){
  let x=d*(X-.118)
  for(let z of [-1.48,.06,1.61]){
   box(x,1.52,z,.069,.96,1.11,dark)
   box(x-d*.043,1.52,z,.026,.85,1.024,smith?iron:chief||host?oak:accent,smith||chief||host?wy:canvas)
   for(let y of [1.06,1.98])trim(x-d*.041,y,z,.082,.043,1.08,honey)
   for(let q of [-1,1])trim(x-d*.041,1.52,z+q*.52,.06,.94,.032,honey)
  }
  trim(d*(X-.18),1.84,.11,.26,.07,1.35,honey)
  for(let j=0;j<6;j++)jar(d*(X-.18),1.88,-.39+j*.185,.078,rand(.125,.235),pick([jade,honey,clay,linen]))
  vine(d*(X-.31),1.86,.52,.06,.71,3)
 }
}
function windowBay(){
 group('BayWindow',0,0,-Z)
 const z=-Z+.125
 // Sunrise fanlight above three deep leaded casements.
 const r=.747,yc=1.63
 box(0,1.24,z,1.52,.82,.052,0xffedb6,glass)
 for(let i=0;i<28;i++){
  let a=PI*i/28,b=a+PI/28
  tri([0,yc,z+.028],[r*cos(a),yc+r*sin(a),z+.028],[r*cos(b),yc+r*sin(b),z+.028],0xffedb6,glass,F)
 }
 for(let rad of [.15,.71,.752,.82]){
  for(let i=0;i<28;i++){
   const a=PI*i/28,b=a+PI/28
   board([rad*cos(a),yc+rad*sin(a),z+.08],[rad*cos(b),yc+rad*sin(b),z+.08],rad===.752?.089:.033,rad===.752?.103:.056,rad===.752?dark:honey,wx,.002)
  }
 }
 for(let i=1;i<8;i++){
  const a=PI*i/8
  board([.15*cos(a),yc+.15*sin(a),z+.078],[r*cos(a),yc+r*sin(a),z+.078],.026,.036,oak,wx,.002)
 }
 for(let x of [-.75,-.26,.26,.75]){
  trim(x,1.24,z+.074,abs(x)>.5?.088:.048,.87,.092,dark)
  box(x-.013,1.24,z+.125,.012,.87,.006,honey)
 }
 for(let y of [.845,1.243,1.644])trim(0,y,z+.086,1.58,y===1.243?.038:.069,.10,oak)
 trim(0,.837,z+.106,1.88,.108,.335,honey)
 trim(0,.762,z+.128,1.77,.074,.246,dark)
 trim(0,.698,z+.128,1.57,.038,.203,oak)
 rod([-1.047,2.425,z+.174],[1.047,2.425,z+.174],.024,brass,metal)
 for(let d of [-1,1]){
  // Pleated, hemmed curtains gathered into a brass tieback.
  const pt=(u,t)=>{
   const pinch=pow(max(0,1-abs(t-.696)*1.55),2),q=cos(u*7*PI)
   return [d*(.998-u*(.49-.38*pinch)),2.399-t*1.746+.045*t*q+.068*t*u,
    z+.214+q*.057*(1-.68*pinch)+.025*u]
  }
  for(let i=0;i<22;i++)for(let j=0;j<28;j++){
   let u=i/22,v=(i+1)/22,a=j/28,b=(j+1)/28
   quad(pt(u,a),pt(v,a),pt(v,b),pt(u,b),j===26||j===1||i===21?gilt:rgb(accent,.83+.18*cos((i+.5)*T*3.5/22)),curtain)
  }
  cyl(d*.934,1.137,z+.22,.103,.058,brass,metal)
  for(let j=0;j<4;j++)ring(d*(.545+j*.135),2.414,z+.19,.031,.007,brass,metal,9)
  blob(d*1.076,2.425,z+.17,.051,.051,.051,brass,metal)
 }
 plant(.565,.893,z+.136,.126,contrast,.32,east||host)
 if(gather||east)plant(-.485,.892,z+.136,.135,gilt,.47,true)
 else{book(-.464,.897,z+.142,.329,.181,.074,contrast);candle(-.513,.972,z+.161)}
 vine(.648,.9,z+.28,.104,.386,3)
}
function rug(){
 group('WovenRunner',0,0,.48)
 const w=host?1.13:chief?1.45:1.615, d=chief?2.18:2.72, z=chief?.71:.29
 const top=.017
 box(0,.006,z,w,.014,d,dark,fabric)
 quad([-w/2,top,z+d/2],[w/2,top,z+d/2],[w/2,top,z-d/2],[-w/2,top,z-d/2],accent,carpet,UP,[[0,0],[1,0],[1,1],[0,1]])
 for(let s of [-1,1])for(let x=-w/2;x<w/2;x+=.026){
  const v=rand(.035,.083)
  box(x,.009,z+s*(d+v)*.5,.017,.01,v,pick([linen,0xd9a769,gilt]),fabric)
 }
}
function hearth(){
 const x=-X+.78,z=-Z+.49
 group('Inglenook',x,0,z)
 let stone=()=>rgb(smith?0x786666:0xa78368,rand(.68,1.16))
 trim(x,.094,z,1.31,.185,.762,stone(),rock)
 box(x,.536,z-.17,1.03,.82,.22,0x261923,rock)
 for(let s of [-1,1]){
  for(let j=0;j<3;j++)trim(x+s*.463,.27+j*.177,z+.046,.226,.172,.584,stone(),rock)
  trim(x+s*.466,.72,z+.05,.25,.067,.602,stone(),rock)
 }
 for(let i=0;i<13;i++){
  const pt=(t,r,d)=>[x+cos(t)*r,.69+sin(t)*r*.77,z+d]
  const a=PI*i/13+.004,b=PI*(i+1)/13-.004, c=stone()
  const l=i===6?.325:.354,h=i===6?.621:.574
  quad(pt(a,l,.332),pt(a,h,.332),pt(b,h,.332),pt(b,l,.332),c,rock,F)
  quad(pt(a,l,.332),pt(b,l,.332),pt(b,l,-.21),pt(a,l,-.21),rgb(c,.57),rock)
 }
 for(let i=0;i<3;i++)rod([x-.267,.225+i*.049,z+.14-i*.079],[x+.267,.224+i*.056,z+.078+i*.108],.058,dark,wx)
 for(let i=0;i<26;i++){
  let a=rand(-.287,.287),b=rand(.022,.052)
  blob(x+a,.305,z+rand(.1,.3),b,b,b,0xe53c05,ember,6,4)
 }
 for(let i=0;i<14;i++){
  let dx=rand(-.255,.255),h=rand(.16,.43)*(1-.93*abs(dx)),r=rand(.045,.098)
  turn(x+dx,.29,z+rand(.075,.24),[[0,.052],[h*.35,r],[h*.64,r*.59],[h,0]],i%3?0xff7313:0xffce29,fire,7)
 }
 lights.push([x,.56,z+.4,1.46])
 trim(x,1.129,z-.012,1.441,.177,.821,dark)
 trim(x,1.25,z,1.53,.094,.849,honey)
 trim(x,1.082,z+.382,1.408,.022,.068,brass,metal)
 for(let j=0;j<8;j++){
  let w=1.067-.27*min(1,j*.36)
  for(let i=0;i<3;i++){
   let left=i===0?0:i/3+(j%2?.123:-.06),right=i===2?1:(i+1)/3+(j%2?.123:-.06)
   trim(x+(left+right-1)*w/2,1.405+j*.209,z-.211,(right-left)*w-.009,.202,.443,stone(),rock)
  }
 }
 if(chief||gather||west){
  ring(x,1.762,z+.08,.276,.034,dark)
  ring(x,1.762,z+.085,.239,.015,brass)
  rod([x,1.762,z+.044],[x,1.762,z+.079],.245,chief?linen:contrast,ceramic,20)
  for(let i=0;i<12;i++){
   let a=T*i/12
   cyl(x+.197*cos(a),1.749+.197*sin(a),z+.094,.012,.023,chief?dark:gilt,metal,6)
  }
  for(let a of [.37,2.12])board([x,1.762,z+.105],[x+.181*cos(a),1.762+.181*sin(a),z+.105],.022,.019,chief?ink:brass,metal,0)
 }
 candle(x-.401,1.297,z+.27,.156);candle(x-.512,1.297,z+.23,.225)
 if(!smith){plant(x+.467,1.302,z+.19,.142,jade,.378,gather);vine(x+.482,1.31,z+.452,.134,.373,4)}
 else jar(x+.425,1.297,z+.223,.148,.265,iron)
 if(chief||gather)lantern(x+.058,1.495,z+.254,.851)
 else if(east||host)plant(x+.058,1.318,z+.193,.093,accent,.206,true)
}
function cupboard(){
 const x=X-.85,z=-Z+.35
 group('Cupboard',x,0,z)
 box(x,1.12,z-.17,1.373,2.217,.134,dark)
 for(let i=0;i<9;i++)box(x+(i-4)*.146,1.17,z-.085,.14,1.99,.044,0x56302a)
 for(let s of [-1,1]){
  trim(x+s*.633,1.067,z+.149,.105,2.13,.589,oak)
  trim(x+s*.632,1.063,z+.449,.074,2.12,.041,honey)
  for(let y of [.109,.562,2.016])trim(x+s*.632,y,z+.453,.118,.066,.076,brass,metal)
  trim(x+s*.294,.337,z+.13,.567,.414,.505,oak)
  trim(x+s*.294,.337,z+.395,.447,.314,.032,honey)
  trim(x+s*.294,.337,z+.416,.378,.266,.021,oak)
  blob(x+s*.113,.353,z+.443,.035,.036,.038,brass,metal)
 }
 const shelves=[.103,.557,1.014,1.486,1.962,2.082]
 for(let y of shelves){
  trim(x,y,z+.15,y>1.95?1.464:1.373,.076,.641,oak)
  trim(x,y+.029,z+.47,1.369,.028,.034,honey)
 }
 for(let j=0;j<3;j++){
  const y=shelves[j+1]+.041
  if(chief||west&&j===2){
   for(let left=-.565;left<.524;){
    let w=rand(.057,.11),h=rand(.234,.373),u=x+left+w/2,f=z+rand(.305,.389)
    let spine=pick([red,0x6d3329,jade,0x33495c,honey,0x675062,0xb48550])
    trim(u,y+h*.5,f-.11,w-.004,h,.22,spine,fabric)
    for(let r of [.084,.689,.838])box(u,y+h*r,f+.003,w*.91,.013,.01,gilt,metal)
    left+=w
   }
  }else if(west||east&&j===0){
   for(let i of [-1,1])for(let k=0;k<3;k++){
    blob(x+i*.282,y+.058+k*.112,z+.182,.26,.058,.193,pick([contrast,linen,accent,gilt]),fabric,10,6,.47)
   }
  }else{
   for(let i=0;i<6;i++){
    let thin=host||j>0
    jar(x+(i-2.5)*.184,y,z+rand(.157,.27),rand(.067,.093),rand(.185,.347),
     pick(smith?[iron,brass,oak]:[jade,linen,0x95412c,0x997139,0x426864,0x355373]),thin)
   }
  }
 }
 if(!smith){
  plant(x+.437,2.13,z+.14,.176,contrast,.407,east)
  vine(x+.393,2.15,z+.508,.257,gather?1.26:.612,gather?11:6)
  jar(x-.36,2.127,z+.06,.16,.274,0x9a582b)
 }else for(let j=-1;j<=1;j++)cyl(x+j*.365,2.124,z+.11,.13,.154,iron,metal)
}
function alcove(){
 let x=-X+.72,z=.25
 group('SleepingAlcove',x,0,z)
 trim(x,.248,z,1.093,.217,1.78,oak)
 for(let s of [-1,1]){
  trim(x+s*.514,.282,z,.094,.243,1.855,oak)
  trim(x+s*.527,.327,z,.107,.037,1.819,honey)
  for(let d of [-1,1]){
   let xx=x+s*.478,zz=z+d*.831,h=d===1?.578:.906
   turn(xx,0,zz,[[0,.058],[.08,.059],[.115,.043],[.167,.066],[h-.105,.056],[h-.093,.074],[h-.053,.054],[h,.045]],oak,wy,8)
   blob(xx,h,zz,.068,.077,.068,honey,wy)
   cyl(xx,h-.118,zz,.07,.024,gilt,metal)
  }
 }
 for(let j=0;j<8;j++)trim(x+(j-3.5)*.113,.561,z-.833,.107,.602,.07,honey)
 for(let j=0;j<14;j++){
  let p=i=>[x+.526*cos(PI*i/14),.817+.15*sin(PI*i/14),z-.843]
  board(p(j),p(j+1),.073,.098,oak)
 }
 blob(x,.411,z,.526,.103,.841,linen,fabric,20,10,.32)
 for(let s of [-1,1])blob(x+s*.222,.555,z-.555,.236,.096,.22,0xffebbf,fabric,12,8,.54)
 // Continuous blanket, folded over the sides. Local UV anchors the woven checks.
 const pt=(u,v)=>[x+(u-.5)*1.225,.565-.231*pow(abs(2*u-1),10)+.011*cos(33*u+v*13)+.009*sin(v*27),z-.371+v*1.144+.024*sin(7*u)]
 for(let i=0;i<21;i++)for(let j=0;j<16;j++){
  let u=i/21,v=j/16,h=u+1/21,q=v+1/16
  quad(pt(u,v),pt(u,q),pt(h,q),pt(h,v),contrast,quilt,null,[[u,v],[u,q],[h,q],[h,v]])
 }
 blob(x,.579,z-.296,.544,.037,.088,linen,fabric,22,6,.48)
 trim(x,.268,z+.844,.937,.30,.077,oak)
 trim(x,.407,z+.849,.92,.06,.089,honey)
}
function stool(x,z){
 for(let i=0;i<3;i++){
  let a=i*T/3
  board([x+.154*cos(a),.006,z+.154*sin(a)],[x+.108*cos(a),.367,z+.108*sin(a)],.053,.054,oak)
 }
 cyl(x,.317,z,.184,.074,oak,wy,12,.195)
 cyl(x,.385,z,.196,.024,honey,wx,12)
}
function table(x,z,w,d){
 for(let dx of [-w*.4,w*.4])for(let dz of [-d*.407,d*.407]){
  const t=x+dx,f=z+dz
  turn(t,0,f,[[0,.067],[.055,.071],[.18,.042],[.31,.068],[.399,.061],[.425,.083],[.479,.067],[.486,.056],[.626,.073]],oak,wy,8)
  cyl(t,.412,f,.079,.021,honey,wy,8)
 }
 trim(x,.549,z,w*.91,.146,d*.89,dark)
 trim(x,.559,z,w*.921,.047,d*.9,honey)
 for(let i=0;i<5;i++)trim(x+w*(i-2)/5,.66,z,w/5-.004,.091,d,rgb(honey,rand(.79,1.1)),wz)
 for(let s of [-1,1]){
  box(x+s*w*.368,.706,z,.032,.005,d*.938,oak,wz)
  for(let t of [-1,1])cyl(x+s*w*.37,.71,z+t*d*.419,.017,.004,brass,metal)
 }
}
function basket(x,y,z,r,h){
 turn(x,y,z,[[0,r*.67],[h,r],[h+.02,r*1.043],[h+.036,r*.95],[h*.62,r*.82]],honey,wx)
 for(let j=0;j<6;j++)cyl(x,y+j*h/6,z,r*(.689+.056*j),.014,j===5?linen:oak,wx,16)
 for(let j=0;j<14;j++){
  let a=T*j/14
  rod([x+r*.68*cos(a),y,z+r*.68*sin(a)],[x+r*cos(a),y+h,z+r*sin(a)],.008,edge,wy,5)
 }
 for(let i=0;i<17;i++){
  let t=T*i/12,rr=i<12?r*.72:r*.3
  blob(x+rr*cos(t),y+h+(i<12?.014:.069),z+rr*sin(t),r*.273,r*.26,r*.274,
    pick(west?[red,contrast,linen,gilt]:[0xc33822,0xff8e18,0xe45424,0x8eaa31]),west?fabric:ceramic)
 }
}
function trade(){
 const x=X-.92,z=.30,y=.711
 group('Worktable',x,0,z)
 table(x,z,1.15,1.1);stool(x,z+.92)
 lantern(x+.344,1.777,z-.285,.99,true)
 if(chief){
  book(x-.26,y,z,.383,.38,.115,accent)
  jar(x+.32,y,z-.12,.063,.146,ink)
  candle(x+.18,y,z+.263,.19)
  group('MapTable',.64,0,-.76)
  table(.64,-.76,.82,1.45)
  for(let a of [-.4,-1.2])stool(.05,a)
  box(.63,y,-.621,.603,.01,.814,0xf8d998,canvas)
  for(let a of [-.222,-1.026])rod([.32,.742,a],[.94,.742,a],.04,linen,plain)
  for(let i=0;i<3;i++)book(.72,y+i*.077,-1.266,.367,.228,.075,[red,jade,oak][i])
  candle(.947,y,-.902)
 }else if(host){
  for(let j=0;j<3;j++)book(x+.134,y+j*.068,z+.17,.4,.326,.067,[red,accent,oak][j])
  trim(x,.813,z-.421,1.1,.16,.12,oak)
  for(let j=0;j<4;j++)jar(x-.36+j*.234,.901,z-.421,.082,rand(.117,.22),pick([red,jade,linen]),true)
  blob(x-.3,.800,z,.098,.093,.098,brass,metal)
  cyl(x-.3,.895,z,.027,.036,iron,metal)
  // Balance pans over the shop counter.
  cyl(x+.474,y,z-.036,.018,.485,brass,metal)
  rod([x+.26,1.18,z-.036],[x+.688,1.18,z-.036],.016,brass,metal)
  for(let dx of [.264,.684]){
   for(let s of [-1,1])rod([x+dx,1.18,z-.036],[x+dx+s*.086,.998,z-.036],.005,brass,metal,4)
   cyl(x+dx,.949,z-.036,.034,.051,brass,metal,10,.114)
  }
 }else if(smith){
  for(let i=0;i<3;i++)trim(x-.27+i*.192,.746,z+.133,.156,.078,.337,i===2?brass:iron,metal)
  for(let i=0;i<3;i++)ring(x+.251,.879+i*.106,z-.24,.154,.022,brass)
  group('Anvil',x,0,-1.23)
  cyl(x,0,-1.23,.276,.392,oak,wy,9,.232)
  for(let u of [.04,.32])cyl(x,u,-1.23,u<.1?.271:.254,.044,iron,metal)
  trim(x,.423,-1.23,.422,.098,.345,iron,metal)
  trim(x,.51,-1.23,.26,.15,.226,iron,metal)
  trim(x,.629,-1.23,.636,.118,.298,0x738089,metal)
  rod([x-.304,.635,-1.23],[x-.577,.683,-1.23],.085,iron,metal,9,.008)
 }else if(gather){
  plant(x+.206,y,z-.21,.149,clay,.59,true)
  jar(x-.26,y,z,.122,.269,green,true)
  book(x+.108,y,z+.185,.37,.258,.081,accent)
  group('DryingRack',x,0,1.42)
  for(let xx of [x-.542,x+.542])cyl(xx,0,1.42,.029,1.67,oak,wy,7)
  rod([x-.59,1.61,1.42],[x+.59,1.61,1.42],.039,honey,wx)
  for(let i=-2;i<=2;i++){
   let xx=x+i*.212
   cyl(xx,1.409,1.42,.017,.18,honey)
   for(let j=0;j<11;j++)leafy([xx,1.45,1.42],[xx+rand(-.12,.12),rand(.923,1.277),1.42+rand(-.125,.125)],.048,pick([0x849338,0x61883d,0xa55c31]))
   cyl(xx,1.412,1.42,.041,.045,gilt)
  }
  basket(x+.382,0,1.858,.228,.246)
 }else if(east){
  plant(x+.283,y,z-.23,.152,accent,.622,true)
  basket(x-.11,y,z+.11,.208,.124)
  cyl(x-.356,y,z-.254,.085,.117,linen,ceramic,12,.099)
  group('Harvest',x,0,1.63)
  for(let i=0;i<3;i++)jar(X-.282,0,.931+i*.382,.177,.415,clay)
  trim(X-.67,.217,1.665,.519,.43,.521,oak)
  for(let i of [.06,.361])trim(X-.67,i,1.665,.554,.073,.551,honey)
  basket(X-.67,.44,1.665,.244,.175)
 }else{
  basket(x+.1,y,z-.174,.239,.156)
  for(let j=0;j<3;j++)cyl(x-.258+j*.137,y,z+.2,.064,.172,[linen,red,jade][j],fabric)
  group('Handloom',x,0,1.22)
  for(let dx of [-.44,.44])trim(x+dx,.78,1.22,.066,1.56,.066,oak)
  for(let h of [.26,.57,1.2,1.45])trim(x,h,1.22,.983,.056,.071,honey)
  for(let i=-15;i<=15;i++)cyl(x+i*.025,.43,1.217,.006,1.016,linen,plain,4)
  box(x,.747,1.264,.766,.592,.026,accent,canvas)
  for(let i=-3;i<=3;i++)trim(x,.767+i*.058,1.283,.739,.015,.012,i%2?contrast:gilt,plain)
  basket(X-.421,0,1.844,.216,.243)
 }
}

// Reuse both chest meshes at body scale; keep the bottle on the actual
// interactive host so swapping or hiding an object moves its artwork too.
function shopware(){
 let x=1.75,z=1.76
 group('Chest',x,.22,z)
 batch.interactive=true
 trim(x,.221,z,.435,.411,.42,dark)
 for(let n=-2;n<=2;n++){
  trim(x+n*.078,.205,z+.215,.074,.26,.022,n%2?honey:oak)
  trim(x+n*.082,.447,z,.079,.045,.434,n%2?honey:oak)
 }
 for(let s of [-1,1]){
  trim(x,.205+s*.135,z,.464,.052,.459,oak)
  trim(x+s*.148,.236,z+.234,.038,.421,.021,iron,metal)
  trim(x+s*.148,.47,z,.038,.014,.445,iron,metal)
  for(let h of [.092,.389])blob(x+s*.148,h,z+.249,.011,.011,.008,brass,metal,6,4)
  trim(x+s*.221,.255,z,.015,.099,.19,iron,metal)
 }
 trim(x,.309,z+.237,.097,.131,.026,brass,metal)
 trim(x,.31,z+.254,.018,.053,.008,ink)
 x=0;z=-2
 group('Pitcher',x,.25,z)
 batch.interactive=true
 turn(x,0,z,[[0,.092],[.032,.123],[.122,.147],[.242,.144],[.309,.116],[.356,.071],[.44,.063],[.451,.083],[.482,.082],[.49,.057],[.46,.056]],0x30978d)
 for(let h of [.107,.23])cyl(x,h,z,.148,.019,brass,metal,14)
 ring(x+.125,.329,z,.092,.019,0x357166,ceramic,14)
 cyl(x,.469,z,.061,.045,oak,wy)
 blob(x,.173,z+.147,.053,.061,.007,linen,fabric,9,5)
}
function wallCraft(){
 group('HouseholdDetails')
 const x=X-.92,z=-Z+.242
 if(chief){
  // Ink, quill, wax seal and a hand-drawn river on the council table.
  for(let i=0;i<16;i++){
   let t=i*.048
   const bend=v=>[.624+.101*sin(v*11.),.724,-.248-v]
   board(bend(t),bend(t+.048),.012,.01,jade,plain,0)
  }
  for(let i=0;i<12;i++)cyl(rand(.459,.853),.724,rand(-.652,-.436),.019,.012,pick([green,jade]),plain,5,.002)
  cyl(.442,.728,-.817,.058,.014,red,ceramic)
  rod([x+.323,.86,.181],[x+.26,1.19,.132],.006,linen)
  leafy([x+.301,.932,.167],[x+.258,1.23,.132],.048,0xe2d6ac)
  for(let i=0;i<4;i++)book(x+.448,.714+i*.063,.603,.269,.205,.063,[jade,red,oak,contrast][i])
 }
 if(smith||host||east){
  // Hanging cookware, with a twisted handle and a mottled brass lip.
  for(let j=-1;j<=1;j++){
   const h=1.525-(j===0?.166:0.),xx=-X+.776+j*.258
   rod([xx,h,z+.313],[xx,1.995,z+.313],.019,dark,wy)
   rod([xx,h,z+.291],[xx,h,z+.38],j===0?.159:.118,smith?iron:0xa35c34,metal,14)
   ring(xx,h,z+.392,j===0?.154:.114,.015,smith?0x887267:brass,metal,14)
   blob(xx-.022,h+.034,z+.388,.072,.05,.009,smith?0x69696a:0xd99853,metal,8,4)
  }
  trim(-X+.782,1.966,z+.268,.964,.072,.114,oak)
  for(let i of [-1,1])cyl(-X+.781+i*.376,1.889,z+.332,.029,.124,brass,metal)
 }
 if(smith){
  for(let j=0;j<15;j++){
   let xx=x+rand(-.35,.36),zz=.294+rand(-.03,.28)
   cyl(xx,.708,zz,.024,.008,pick([brass,iron]),metal,6)
  }
  for(let k of [-1,1])for(let j=-1;j<=1;j++){
   const xx=k*(X-.221),zz=.09+j*.24
   rod([xx,1.046,zz],[xx,1.794,zz],.027,honey,wy)
   rod([xx,1.794,zz-.082],[xx,1.794,zz+.082],.073,iron,metal,8)
  }
 }
 if(gather||east||host){
  for(let side of [-1,1]){
   let xx=side*1.156
   if(host&&side===1)continue
   let yy=2.356
   for(let i=-1;i<=1;i++){
    const u=xx+.16*i, v=yy-rand(.25,.51)
    cyl(u,v,z+.39,.007,yy-v,dark)
    for(let j=0;j<7;j++){
     let c=pick(gather?[0xa58bdb,0x6b4983,0xa262bb,0xdfa6ef]:[0xba3421,0xc23616,0xff7a16,0xf4a531])
     const px=u+rand(-.05,.05),py=v-rand(.09,.355)
     rod([u,v,z+.39],[px,py,z+.4],.008,green,leaf,4)
     blob(px,py,z+rand(.36,.45),.026,.073,.024,c,fabric,6,4)
    }
    cyl(u,v-.033,z+.387,.02,.04,gilt)
   }
  }
 }
 if(west){
  // Spools of different colours and a rag fringe under the loom.
  for(let j=-7;j<=7;j++){
   const dx=x+j*.044
   cyl(dx,.328,1.274,.01,.192,pick([accent,linen,contrast]),fabric,4)
  }
  for(let i=-3;i<=3;i++){
   let xx=-X+.778+i*.13
   cyl(xx,1.314,z+.3,.042,.241,[red,contrast,gilt,green,jade,0x883145,linen][i+3],fabric)
   for(let y of [1.298,1.557])cyl(xx,y,z+.3,.051,.023,oak,wy)
  }
 }
}

function flourishes(){
 group('Rafters')
 for(let s of [-1,1]){
  let x=s*(X-.356)
  for(let i=0;i<5;i++){
   const z=-Z+1.136+i*.32
   if(i%2===0&&!smith)vine(x,2.39,z,.146,gather?.915:.493,gather?6:3)
  }
  trim(x,2.414,-Z+1.547,.268,.084,2.533,oak)
 }
 if(gather||east){
  vine(-.665,2.464,-Z+.39,.537,.375,6)
  vine(.845,2.464,-Z+.39,.223,.816,8)
 }
 if(east||host||gather){
  // Pendant pennants share the cottage's two textile dyes.
  for(let d of [-1,1]){
   let pt=t=>[d*(.96+(X-1.17)*t),2.48-.23*sin(t*PI),-Z+.61]
   for(let i=0;i<6;i++){
    let a=pt(i/6),b=pt((i+1)/6)
    rod(a,b,.008,honey,plain,4)
    tri(mid(a,b,.088),mid(a,b,.91),add(mid(a,b),[0,-.193,.018]),[accent,gilt,contrast][i%3],fabric,F)
   }
  }
 }
}
// A low-frequency occupancy field gives soft contact shading under each shelf,
// individual stair, table leg and overhang. Pack 96 slices in an 8 by 12 atlas.
function occlusion(){
 const W=112,H=64,D=96,S=W*H,total=S*D
 let cells=new Float32Array(total),temp=new Float32Array(total)
 for(const b of parts){
  if(b.label==='WovenRunner')continue
  const v=b.v
  for(let i=0;i<v.length;i+=9){
   const pt=j=>[v[i+j]*16+56,v[i+j+1]*16+5,v[i+j+2]*16+48]
   const a=pt(0),u=sub(pt(3),a),w=sub(pt(6),a)
   const n=max(1,ceil(max(hypot(...u),hypot(...w))*1.8))
   for(let j=0;j<=n;j++)for(let k=0;k<=n-j;k++){
    const x=floor(a[0]+(j*u[0]+k*w[0])/n),y=floor(a[1]+(j*u[1]+k*w[1])/n),z=floor(a[2]+(j*u[2]+k*w[2])/n)
    if(x>=0&&x<W&&y>=0&&y<H&&z>=0&&z<D)cells[x+y*W+z*S]=1
   }
  }
 }
 const blur=step=>{
  for(let i=0;i<total;i++)temp[i]=.25*((cells[i-step]||0)+2*cells[i]+(cells[i+step]||0))
  ;[cells,temp]=[temp,cells]
 }
 const data=Buffer.alloc(W*8*H*12*2)
 for(let n=0;n<7;n++){
  blur(1);blur(W);blur(S)
  if(n===1||n===6)for(let i=0;i<total;i++){
   const z=floor(i/S),off=i%W+z%8*W+(floor(i%S/W)+floor(z/8)*H)*W*8
   data[off*2+(n===1?0:1)]=Math.round(255*cells[i])
  }
 }
 write(name+'.occlusion.bin',data)
}
const layout=[]
for(const [label,w,d,c,t,g] of sources){
 name=label;X=w/2;Z=d/2;accent=c;contrast=t;gilt=g
 seed=62377+parseInt(label)*426
 ;[chief,host,smith,gather,east,west]=sources.map(a=>a[0]===name)
 parts=[];lights=[]
 shell();windowBay();rug();hearth();cupboard();alcove();trade();flourishes();wallCraft();if(host)shopware()
 occlusion()
 let triangles=0
 const meshes=parts.map(b=>{
  const count=b.id.length
  if(!b.v.every(Number.isFinite)||!b.n.every(Number.isFinite))throw Error(b.label)
  const v=b.v.map((x,i)=>x-b.pivot[i%3])
  write(name+'.'+b.label+'.bin',Buffer.concat([v,b.n,b.c,b.uv,b.id].map(k=>Buffer.from(new Float32Array(k).buffer))))
  triangles+=count/3
  return {label:b.label,pivot:b.pivot,count,interactive:!!b.interactive}
 })
 console.log(name,triangles,'triangles',lights.length,'lights')
 layout.push({name,w,d,meshes,lights,accent:rgb(c),contrast:rgb(t),gilt:rgb(g)})
}
write('rooms.json',JSON.stringify(layout,null,2))
