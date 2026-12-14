// Clockwise in a plan view (+Z down). Each point names the treatment of
// its outgoing edge. bake.gd uses the exact same endpoints for physics.
export const rim=[
 [-14.2,-24.8,'grove'],[-8.15,-25.1,'grove'],[-6.2,-25.5,'rail'],[-4.2,-25.15,'grove'],
 [1.05,-25.4,'shore'],[5.14,-26.02,'shore'],[8.65,-24.77,'shore'],[10.97,-22.4,'shore'],
 [11.63,-19.55,'shore'],[11.5,-15.04,'shore'],[10.98,-11.28,'shore'],[11.27,-7.57,'shore'],
 [10.95,-3.24,'rail'],[9.46,-.12,'grove'],[7.3,2.21,'grove'],[4.15,3.94,'rail'],
 [1.31,4.63,'gate'],[-2.53,4.63,'rail'],[-5.54,3.81,'grove'],[-9.62,2.24,'grove'],
 [-11.58,.66,'rail'],[-12.5,-3.63,'grove'],[-12.87,-7.38,'grove'],[-12.6,-10.32,'rail'],
 [-12.53,-13.68,'grove'],[-12.65,-16.51,'grove'],[-13.58,-19.85,'grove']
]
const {sin,cos,PI,min,max,abs,hypot,ceil,floor}=Math
const tau=PI*2
// The shoreline arcs around the smithy. A positive distance is under water.
export function bank(x,z){
 const side=x-12.56-.57*cos((z+18)*.51)-.024*max(0,z+6)**2
 const north=-z-27.13-.11*max(0,4-x)**2-.4*sin(x*.83)
 return max(side,min(north,x+.8))
}

export function valley({part,r,pick,rgb,tri,quad,beam,pipe,cyl,shade,stone,blade,flowers,clump,lantern,limbTube,material,paint}){
 const up=[0,1,0],rock=[0x616459,0x76705e,0x646b64,0x575c5a,0x756d66]
 const foliage=[0x487639,0x487d42,0x648b29,0x689332,0x8aab38,0x387647]
 const flower=[0xffcb49,0xffefd2,0xffeda6,0xed7040,0xb5a3fc]
 const water=-.31,shore=[]
 // A layered, chipped profile with a moss cap. Soil and shade collect at the base.
 function ledge(x,y,z,w,d,h,tone=pick(rock),moss=true){
  const old=material(21)
  const count=8,shift=r(0,tau),dx=r(-.19,.19),dz=r(-.18,.18)
  const rings=[]
  for(let i=0;i<count;i++){
   const a=i*tau/count+shift,j=r(.87,1.12),u=j*cos(a),v=j*sin(a)
   const crown=h*(1+r(-.052,.086)+u*dx*.57)
   const point=(s,t)=>[x+w*(dx*t+u*s),y+t*crown,z+d*(dz*t+v*s)]
   rings.push([point(.9,0),point(1,.28),point(.94,r(.69,.91)),point(.71,1)])
  }
  // Intersect the actual chipped perimeter with the lake to bake foam contact.
  if(y<water && y+h>water){
   const line=rings.map(profile=>{
    let j=0
    while(j<2 && profile[j+1][1]<water)j++
    const [x0,y0,z0]=profile[j],[x1,y1,z1]=profile[j+1]
    const t=min(1,(water-y0)/(y1-y0))
    return [x0+(x1-x0)*t,z0+(z1-z0)*t]
   })
   shore.push({x,z,w,d,line})
  }
  const mossTone=pick(foliage)
  for(let i=0;i<count;i++){
   const p=rings[i],q=rings[(i+1)%count]
   const a=(i+.5)*tau/count+shift,v=cos(a),u=sin(a)
   const c=rgb(tone,r(.87,1.11))
   const cap=moss?rgb(mossTone,r(.76,1.05)):rgb(c,1.13)
   for(let k=0;k<3;k++){
    quad(q[k],p[k],p[k+1],q[k+1],rgb(c,[.39,.72,.96][k]),[v,[.02,.16,.63][k],u],k===2?cap:rgb(c,k?.98:.77))
   }
   tri([x+w*dx,y+h*1.04,z+d*dz],q[3],p[3],cap,up)
  }
  material(old)
 }
 function tuft(x,y,z,s,col=pick(foliage)){
  for(let k=0;k<7;k++)blade([x+r(-.067,.067),y,z+r(-.061,.061)],k*2.39,r(.24,.95)*s,r(.5,1.23)*s,r(.05,.17)*s,col)
 }
 function brush(x,y,z,s){
  clump(x,y+.36*s,z,s,.68*s,pick(foliage),82)
  if(y<.15)shade(x,z,1.22*s,1.22*s,.72)
 }

 // Copper-capped cedar uprights, with a slack rope at the water's edge.
 function post(x,z,tall,light){
  const h=tall?.88:.77
  const wood=pick([0x985535,0x965127,0x824027]),s=light?.135:.095
  paint(0,true)
  cyl(x,-.04,z,s,h,wood,.81*s,9)
  cyl(x,.018,z,s*1.32,.205,0x4a4640,s*1.22,8)
  for(const y of [.22,h-.18,h-.105])cyl(x,y,z,s*1.033,.04,0x462d23,s*1.04,9)
  cyl(x,h-.056,z,1.29*s,.055,0xcd873b,s*1.31,9)
  cyl(x,h,z,s*1.46,.113,0x36675f,.045,8)
  if(light)lantern(x,h+.272,z,.84)
  else cyl(x,h+.107,z,.035,.064,0xf4ad43,.014,7)
  shade(x,z,.49)
 }
 function cord(a,b,sag){
  const point=t=>[a[0]+(b[0]-a[0])*t,.699-sag*sin(PI*t),a[2]+(b[2]-a[2])*t]
  for(let j=0;j<8;j++){
   const p=point(j/8),q=point((j+1)/8)
   pipe(p,q,.031,.031,0xb98248,5)
   if(j===1||j===6)pipe(p,point((j+.35)/8),.042,.042,0x64402c,6)
  }
 }

 for(let i=0;i<rim.length;i++){
  part('VillageRim')
  const [x,z,style]=rim[i],[x2,z2]=rim[(i+1)%rim.length]
  const len=hypot(x2-x,z2-z),tx=(x2-x)/len,tz=(z2-z)/len
  const at=(t,s=0,y=0)=>[x+tx*t+tz*s,y,z+tz*t-tx*s]
  const coast=style==='shore',grove=style==='grove',gate=style==='gate'
  const south=z>2.2||z2>2.2
  if(!grove){
   const n=gate?2:ceil(len/(coast?1.94:1.58))
   for(let j=0;j<=n;j++){
    const a=at(len*j/n),b=at(len*(j+1)/n)
    if(j<n||rim[(i+1)%rim.length][2]==='grove'){
     const light=j===0&&([5,8,11,16,17,20,23].includes(i))
     post(a[0],a[2],coast,light)
    }
    if(j===n)break
    if(coast)cord(a,b,r(.104,.21))
    for(const y of coast?[.315]:[.26,.596]){
     beam([a[0],y,a[2]],[b[0],y,b[2]],.106,.094,pick([0x945131,0xa46238,0xa56738]))
    }
    if(gate)beam([a[0],j%2?.26:.596,a[2]],[b[0],j%2?.596:.26,b[2]],.083,.074,0xc48442)
   }
  }
  if(grove)part('Glen')
  paint(0,true)
  for(let t=.1;!gate&&t<len;){
   const w=r(.29,.76)*(grove?1.44:.88)
   const [px,,pz]=at(t,grove?w*.73:r(.3,.75))
   const h=grove?r(.6,1.47)*(south?.6:1):r(.11,.47)
   ledge(px,-.13,pz,w*1.12,w,h+.13)
   shade(px,pz,w*1.9,w*1.72,.79)
   if(grove||r()<.28)brush(px,h*.77,pz,w*r(.47,.99))
   if(grove&&!south){
    const [bx,,bz]=at(t,1.8)
    brush(bx,.23,bz,r(.93,1.92))
   }
   t+=w*1.28
  }
  paint()
  for(let j=0;j<ceil(len*2.4);j++){
   const t=r(0,len),[px,,pz]=at(t,r(-.38,.37))
   if(gate&&abs(px+.67)<1.13)continue
   tuft(px,.006,pz,r(.12,.42))
   if(r()<.38){
    const c=pick(flower)
    for(let k=0;k<5;k++)flowers(px+r(-.19,.19),pz+r(-.19,.19),0,r(.16,.43),c)
   }else if(r()<.54)stone(px,-.01,pz,r(.09,.25),r(.10,.21),r(.09,.19),pick(rock),6)
  }
 }
 // Distant forest. Serrated crowns are built in depth along several ridges,
 // so the silhouettes separate as the player moves along the bank.
 const radial=(a,d,h)=>[d*sin(a),h,-11-d*cos(a)]
 function fir(x,y,z,h,w,tint,detailed=false){
  const lean=r(-.071,.071)*h,phase=r(0,tau)
  const levels=detailed?11:7
  const at=(t,offset=0,depth=0)=>[x+lean*t+offset,y+h*t,z+depth]
  if(detailed)pipe(at(0),at(1),h*.014,h*.003,0x36403a,6)
  for(let side=0;side<(detailed?3:2);side++){
   const theta=side*PI/(detailed?3:2)+phase,dx=cos(theta),dz=sin(theta)
   const along=(t,s)=>at(t,s*dx,s*dz)
   for(let j=0;j<levels;j++){
    const k=j/levels,v=.1+.87*k,w0=w*(1-k*.84)*r(.55,1.14)
    const top=min(1,v+1.48/levels)
    const col=rgb(tint,(.78+.26*k)*r(.84,1.12))
    for(const sign of [-1,1]){
     const wing=sign*w0*r(.73,1.15)
     const end=along(v+r(-.06,.028),wing),mid=along(v+.69/levels,wing*.39)
     const n=[dx*sign*.67,.46,dz*sign*.67]
     tri(at(v-.03),end,mid,rgb(col,.65),n,col,rgb(col,1.08))
     tri(at(v-.03),mid,at(top),rgb(col,.65),n,rgb(col,1.08),rgb(col,1.21))
     if(detailed){
      const extension=Math.sin(theta+j*4.112)*.13
      for(let b of [.37,.67,.86]){
       const base=v+1.3*(1-b)/levels
       tri(along(base,wing*b*.69),along(base-.034,wing*(b+.26+extension)),along(base+.022,wing*b*.45),rgb(col,.91),n,rgb(col,.81),rgb(col,1.31))
      }
     }
    }
   }
  }
 }
 part('Ridgeline')
 paint(16)
 for(let layer=0;layer<3;layer++){
  const d=[52,39,29][layer],h=[9.45,5.3,1.13][layer]
  const c=[0x7990ab,0x437786,0x225761][layer]
  let last
  for(let j=0;j<=510;j++){
   const a=j*.0094-2.397,t=a+layer*1.7
   const peak=abs(sin(2.77*t+.29*sin(11*t)))**2.3
   const height=h*(.6+.72*peak+.15*sin(10.3*t)+.05*sin(28*t))+r(-.31,.31)
   const shift=1.37*sin(5.37*t)+1.44*cos(3.11*t)+r(-.54,.54)
   const line=[radial(a,d+shift-4,-2),radial(a,d+shift-1.88,height*r(.38,.7)),radial(a,d+shift,height)]
   const lit=.94+.12*sin(8*t)+.06*sin(27*t)+r(-.034,.04)
   if(last)for(let k=0;k<2;k++)quad(last[k],line[k],line[k+1],last[k+1],rgb(c,lit*(.73+k*.16)),up,rgb(c,lit*(.91+.18*k)))
   last=line
   if(layer!==0&&j%2===0){
    const [fx,fy,fz]=line[2]
    fir(fx,fy-.41,fz,r(1.15,layer===1?2.96:4.1),r(.31,1.17),rgb(c,r(.65,1.09)))
   }
  }
 }
 part('FirWoods')
 paint(17)
 for(let j=0;j<135;j++){
  const a=j*.033-2.16,d=r(23.4,28.5)+1.47*sin(a*9)
  const [x,,z]=radial(a,d,0)
  if(z>3)continue
  const h=r(2.4,6.48)*(1+.27*sin(a*11))
  fir(x,-.56,z,h,h*r(.12,.23),pick([0x286356,0x355b51,0x264a53,0x285f5e,0x427058]),true)
 }
 // Irregular banks of oaks, mountain ash and scattered wildflowers.
 part('Glen')
 paint()
 for(let i=0;i<104;i++){
  const west=i<57
  const x=west?r(-22,-14.15):r(-19,.42),z=west?r(-28,1):r(-34,-27.8)
  if(hypot(x+16.7,z+15)<3.1)continue
  const w=r(.48,1.76),h=r(.22,1.21)
  ledge(x,-.2,z,w,w,h)
  if(i%3){
   const s=r(1.0,2.0)
   clump(x,h+.3,z,s,s*.76,pick([0x318354,0x639334,0x39713c,0x699537]),95)
  }
  if(i%4===0){
   const lean=r(-.86,.86),height=r(4,9),rad=r(.12,.43)
   limbTube(t=>[x+t*lean,t*height,z+.29*sin(t*6)],t=>rad*(1.31-t),5,10,0xa87850)
   for(let j=0;j<4;j++)clump(x+lean+r(-1,1),height*r(.54,1),z+r(-1,1),r(1.57,3),r(.9,1.6),pick(foliage),104)
  }
 }
 // Top off the road verges beyond the old grass patch by the northern homes.
 part('Reeds')
 paint()
 for(let i=0;i<1500;i++){
  const x=r(-13.96,11.55),z=r(-26.55,-17.94)
  if(abs(x+1.52)<3.3&&z< -21.5||abs(x+10.6)<2.6&&z< -22.6||abs(x-7.48)<2.95&&z> -20.9)continue
  if(abs(x+1)<1.15&&z> -21.8)continue
  const s=r(.08,.35)*(.86+.26*sin(z*3+x*1.64))
  const c=pick(foliage)
  paint(3)
  for(let j=0;j<4;j++){
   const u=x+r(-.1,.1),v=z+r(-.1,.1)
   tri([u-s*.14,0,v],[u+s*.14,0,v],[u+r(-.14,.14),s*r(.5,1.12),v+.11],rgb(c,.58),up,c,rgb(c,1.21))
  }
  paint()
  if(i%33===0){
   const col=pick(flower)
   for(let j=0;j<7;j++)flowers(x+r(-.39,.39),z+r(-.28,.28),.02,r(.19,.46),col)
  }
 }
 // Water and its banks. The waterfall faces southwest, into the view
 // between the smithy and the farmhouse. Local +u runs along the lip.
 const falls=(u,v,h)=>[20.26+.73*u-.6834*v,h,-23.29+.6834*u+.73*v]
 part('Banks')
 paint()
 for(let j=0;j<94;j++){
  const a=j*.025-.44,d=r(21.75,24.38)+1.63*sin(10*a)
  if(a>.76&&a<1.28)continue
  const [x,,z]=radial(a,d,0)
  const w=r(1.25,2.75),h=r(.5,1.47)
  ledge(x,-.66,z,w,1.82,h)
  for(let i=0;i<2;i++)brush(x+r(-1,1),h-.74,z,r(.78,1.72))
  if(j%4===0){
   const size=r(2.3,5.84)
   paint(17)
   fir(x,h-.7,z,size,size*r(.2,.32),pick([0x29513f,0x3d6a4f,0x296056]),true)
   paint()
  }
 }
 for(let j=0;j<39;j++){
  const u=j%13-6,v=-2.29+1.05*floor(j/13)
  const h=4.24+1.67*abs(sin(u*.53))+.54*sin(u*.87)+r(-.21,.42)-min(v+.24,0)*1.26
  const [x,,z]=falls(u,v,0)
  const belowLip=abs(u)<2 && v> -1.8
  ledge(x,-.7,z,r(.97,1.65),r(.96,1.37),belowLip?4.04-.52*(v+1):h,0x4a6266)
  if(abs(u)>2.2||v< -1.8){
   brush(x,h-.74,z,r(.85,1.62))
   if(j%2===0){
    paint(17)
    fir(x,h-.85,z,r(3.2,6.4),r(.84,1.5),0x215652,true)
    paint()
   }
  }
 }
 for(const [a,b,h] of [[-2.54,1.18,4.21],[2.12,1.35,3.87],[3.3,1.93,2.74],[-3.54,2.3,2.5],[.92,1.62,2.1]]){
  const [x,,z]=falls(a,b,0)
  ledge(x,-.66,z,.97,.92,h)
  brush(x,h-.75,z,.91)
 }
 for(let k=0;k<43;k++){
  const [x,,z]=falls(r(-5.81,5.74),r(1.41,3.4),0)
  ledge(x,-.65,z,r(.36,.96),r(.39,.95),r(.44,.99),0x53706b,k%2===0)
 }
 // Break the silhouettes of the large slabs with shaded shelves and vegetation.
 for(let k=0;k<54;k++){
  const u=pick([-1,1])*r(2.23,6.39),v=r(.84,2.55)
  const [x,,z]=falls(u,v,0),h=r(.11,2.94)*(1.1-.46*(v-1.2))
  ledge(x,-.6,z,r(.43,1.36),r(.45,1.3),h+.57,0x425459)
  if(k%2)brush(x,h-.21,z,r(.39,1.16))
 }
 for(let k=0;k<104;k++){
  const a=r(-.33,1.79)
  if(a>.82&&a<1.22)continue
  const [x,,z]=radial(a,19.6+1.12*sin(10*a)+r(-.66,.77),0)
  const w=r(.25,1.24)
  ledge(x,-.79,z,w*1.22,w,r(.53,1.14),0x4d625f)
  if(k%3===0)brush(x,-.21,z,w*.73)
 }
 // Recessed shelves at the lip, and moss curling down over wet rock.
 for(let j=0;j<36;j++){
  const u=pick([-1,1])*r(1.24,3.91)
  const [x,,z]=falls(u,r(.15,.98),0)
  const y=r(2.51,4.23),w=r(.4,.92)
  ledge(x,y-.68,z,w,w,r(.45,.87),0x3d5353)
  clump(x,y,z,w*.87,w*.49,pick(foliage),92)
  if(j%2===0){
   const h=r(.38,1.16)
   for(let k=0;k<7;k++)clump(x-.47*w,y-h*k/7,z+.64*w,.27-.019*k,.21,pick(foliage),18)
  }
 }
 // The lower shelf breaks the main drop into two fans. Keep the dark
 // stone visible between sheets instead of covering the entire cliff.
 for(const [u,v,w,d,h,moss] of [
   [-.81,2.04,.91,.66,1.27,false],[-.22,2.22,.56,.69,.97,true],
   [-1.62,2.19,.57,.67,1.71,true],[-1.51,2.81,.48,.44,.57,false],
   [.45,2.05,.46,.71,.47,false],[1.34,2.62,.44,.51,.8,true],
   [-1.26,.38,.47,.64,3.48,true],[.51,.38,.49,.54,3.41,false]]){
  const [x,,z]=falls(u,v,0)
  ledge(x,-.58,z,w,d,h+.58,0x39505a,moss)
 }
 part('Cascade')
 paint(19)
 // Each row is a launch centre (u, v, height), a landing point,
 // lip width, spread and water volume. Time, not height, advances linearly.
 for(const [u,v,y,end,reach,base,width,spread,volume] of [
  [-.39,-.21,3.88,-.71,2.49,.96,1.03,1.42,.82],
  [-.6,-.08,3.88,-.94,2.67,1.06,.42,1.32,.67],
  [-.02,-.19,3.83,.29,2.94,-.38,.31,1.33,.61],
  [.43,-.33,3.74,.68,3.21,-.37,.34,1.74,.46],
  [.98,-.38,3.66,1.46,1.87,1.14,.46,1.36,.55],
  [-1.32,-.36,3.45,-1.66,2.3,1.36,.23,1.39,.38],
  [-.76,2.05,1.46,-1.16,3.59,-.42,.57,1.67,.71],
  [-.54,2.17,1.38,-.29,3.74,-.38,.72,1.57,.93],
  [-1.23,2.11,1.52,-1.72,3.22,-.39,.18,1.81,.41],
  [.96,1.48,1.55,1.26,3.39,-.41,.58,1.47,.63],
  [1.36,1.73,1.29,1.71,3.39,-.38,.21,1.52,.37]]){
  const steps=ceil(width*26),rows=16
  const at=(s,t)=>{
   const rip=sin(s*16+u*14)+.64*cos(s*41+u)
   const x=u+(end-u)*t+width*(s-.5)*(1+(spread-1)*t*t)+.036*rip*t
   const z=v+(reach-v)*t+(.039+.095*t*t)*rip
   return falls(x,z,y+(base-y)*t*t+.026*rip)
  }
  const n=[-.6834,.24,.73]
  for(let j=0;j<steps;j++)for(let k=0;k<rows;k++){
   const l=j/steps,r=(j+1)/steps,t=k/rows,b=(k+1)/rows
   const a=at(l,t),d=at(r,t),e=at(r,b),f=at(l,b)
   tri(a,d,e,[l,t,volume],n,[r,t,volume],[r,b,volume])
   tri(a,e,f,[l,t,volume],n,[r,b,volume],[l,b,volume])
  }
 }
 // Flight is evaluated in the vertex shader. Stagger takeoff and launch
 // velocity, and hide the reset just below the landing surface.
 paint(20)
 for(const [u,v,y,width,count] of [[-.76,2.54,1.19,.57,72],[-.81,3.87,water,.9,119],[.82,3.69,water,.87,83]]){
  for(let k=0;k<count;k++){
   const a=u+r(-width,width),b=v+r(-.26,.28),s=r(.012,.044)
   const h=y-.067-r(0,.089)
   tri(falls(a-s,b,h),falls(a+s,b,h),falls(a,b,h+s*2.21),[r(),r(),r()],up)
  }
 }
 part('Reeds')
 paint()
 for(let j=0;j<142;j++){
  const east=j<94
  let x=east?13:r(1.1,11.88),z=east?r(-26.05,2):-27
  if(east)x-=bank(x,z)
  else z+=bank(x,z)
  x+=east?r(.13,.86):0
  z-=east?0:r(.11,.91)
  if(j%3===0)ledge(x,-.76,z,r(.21,.67),r(.25,.56),r(.52,.95))
  if(j%4===0){
   tuft(x,-.41,z,r(.53,1.07),0x809737)
   for(let k=0;k<3;k++){
    const p=[x+r(-.21,.21),-.4,z+r(-.21,.21)],h=r(.26,.74)*(east && z< -13 && z> -17?.56:.91),q=[p[0]+.13,h,p[2]]
    pipe(p,q,.013,.01,0x96ac36,5)
    pipe(q,[q[0]+.02,h+.147,q[2]],.038,.026,0x9f4c1a,6)
   }
  }
  if(j%5===0)for(let k=0;k<7;k++){
   const u=x+r(.75,2.36),v=z-r(.71,1.97),s=r(.07,.213)
   const c=pick([0x57984f,0x7f9f38,0x7caa56])
   const pt=t=>[u+s*cos(t),water+.023+.012*sin(3*t),v+s*sin(t)]
   for(let l=0;l<10;l++)tri([u,water+.012,v],pt(.58*l),pt(.58*l+.58),rgb(c,.58),up,c,c)
   if(!k)flowers(u,v,water,.136,0xffadd3)
  }
 }
 // Store bed depth and distance to the nearest shoreline segment on the
 // vertices. The material can move foam without scanning rocks each frame.
 part('Lagoon')
 paint(18)
 function depth(x,z){
  let dist=1
  for(const rock of shore){
   if(abs(x-rock.x)>1.32*rock.w+1 || abs(z-rock.z)>1.32*rock.d+1)continue
   const line=rock.line
   for(let j=0;j<line.length;j++){
    const [a,b]=line[j],[c,d]=line[(j+1)%line.length],u=c-a,v=d-b
    const t=min(1,max(0,((x-a)*u+(z-b)*v)/max(.00001,u*u+v*v)))
    dist=min(dist,(x-a-u*t)**2+(z-b-v*t)**2)
   }
  }
  return [min(1,max(0,bank(x,z)*.65)),Math.sqrt(dist),0]
 }
 const lake=new Map()
 function sample(i,j){
  const key=i*145+j
  if(!lake.has(key)){
   const x=i*.25-1.2,z=j*.31-37.5
   lake.set(key,{p:[x,water,z],c:depth(x,z)})
  }
  return lake.get(key)
 }
 for(let i=0;i<118;i++)for(let j=0;j<144;j++){
  if(bank(i*.25-1.2,j*.31-37.5)<-1.2)continue
  const a=sample(i,j),b=sample(i+1,j),c=sample(i+1,j+1),d=sample(i,j+1)
  tri(a.p,b.p,c.p,a.c,up,b.c,c.c)
  tri(a.p,c.p,d.p,a.c,up,c.c,d.c)
 }
}
