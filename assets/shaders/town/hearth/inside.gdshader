shader_type spatial;
render_mode cull_disabled, ambient_light_disabled, specular_disabled, fog_disabled, shadows_disabled;

uniform sampler2D patterns : repeat_enable, filter_linear;
uniform sampler2D surface : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D relief : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D cavity : repeat_disable, filter_linear;
uniform bool use_normal_texture = true;
uniform vec3 accents[3];
uniform vec4 lamps[8];
uniform vec4 frameUV = vec4(0.);
uniform vec4 shadow_uv;
#include "res://assets/shaders/town/village_contacts.gdshaderinc"
uniform sampler2D fox : filter_nearest, repeat_disable;
#include "res://assets/shaders/town/covered_actor.gdshaderinc"
uniform vec2 bounds = vec2(3.1,2.5);
uniform float day = 1.;
uniform vec3 hero = vec3(0., .5, 0.);
uniform float dusk = 0.;

varying vec3 wp;
varying vec3 wn;
varying vec3 paint;
varying flat float layer;

void vertex(){
 vec3 p=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
 layer=CUSTOM0.x;
 if(layer==11.){
  float f=sin(6.*TIME+19.*p.x+11.*p.z)+.48*cos(14.*TIME+8.*p.y);
  float w=p.y>.731?.019:max(0.,p.y-.30);
  p.x+=.09*f*w;
  p.y+=.21*f*w;
  VERTEX=(inverse(MODEL_MATRIX)*vec4(p,1.)).xyz;
 }
 wp=p;
 wn=normalize(MODEL_NORMAL_MATRIX*NORMAL);
 paint=COLOR.rgb;
}

#include "res://assets/shaders/town/hearth/window.gdshaderinc"

vec2 cavity_slice(vec2 coord,float slice){
 vec2 corner=vec2(mod(slice,8.),floor(slice/8.));
 return texture(cavity,(corner+coord)/vec2(8.,12.)).rg;
}
vec2 ao(vec3 p){
 vec3 uvw=clamp(p*16.+vec3(56.,5.,48.),vec3(.51),vec3(111.49,63.49,94.49));
 float z=uvw.z-.5;
 vec2 uv=uvw.xy/vec2(112.,64.);
 return mix(cavity_slice(uv,floor(z)),cavity_slice(uv,floor(z)+1.),fract(z));
}
float diamond(vec2 q){return abs(q.x)+abs(q.y);}
vec3 embroidery(vec2 coord,vec3 ground){
 vec2 uv=abs(floor((coord-.5)*vec2(128.,206.)+.5))/vec2(64.,103.);
 vec3 gold=accents[2], ivory=vec3(1.,.855,.592), deep=accents[1]*.55;
 float edge=max(uv.x,uv.y);
 vec3 col=ground*.78;
 float loz=diamond(fract(uv*vec2(4.,6.))-.5);
 if(loz<.126)col=ground*1.2;
 if(edge>.64){
  col=deep;
  float e=min(1.-uv.x,(1.-uv.y)*1.5);
  float tile=abs(fract(dot(uv,vec2(4.,6.)))-.5);
  if(e<.052||abs(edge-.668)<.016||abs(edge-.703)<.011||abs(edge-.921)<.017)col=gold;
  float border=abs(edge-.812);
  if(border+tile*.23<.079)col=ivory;
  if(border+tile*.23<.043)col=ground;
 }else{
  vec2 p=uv*vec2(1.,1.43);
  float d=diamond(p);
  if(abs(d-.586)<.026||abs(d-.76)<.016)col=gold;
  float flower=min(d,max(p.x,p.y)*1.36);
  if(flower<.47)col=ivory;
  if(flower<.423)col=deep;
  if(flower<.325)col=accents[1];
  if(d<.229||min(p.x,p.y)<.026&&d<.346)col=gold;
  if(d<.135)col=ground;
  if(d<.046)col=ivory;
  float leaf=diamond(p-vec2(.435,.617));
  if(leaf<.104)col=gold;
  if(leaf<.064)col=ground;
 }
 return col;
}
void fragment(){
 vec3 p=wp,n=normalize(wn),toEye=normalize(CAMERA_POSITION_WORLD-p);
 if(dot(n,toEye)<0.)n=-n;
 int k=int(layer+.5);
 vec3 c=paint;
 vec2 st=abs(n.y)>.69?p.xz:vec2(abs(n.x)>.67?p.z:p.x,p.y);
 vec2 uv=st*1.7;
 float variation=fbm(uv*5.);
 if(k>=1&&k<=5){
  if(k==1)uv=vec2(st.y,-st.x);
  if(k==2)uv=vec2(st.x,st.y);
  if(k==3)uv=abs(n.y)>.65?st:st.yx;
  vec2 tile=k==4?vec2(0.):k==5?vec2(0.,1.):vec2(1.,0.);
  vec2 offset=(k<4?vec2(.012*sin(uv.y*9.+5.*variation)+.027*variation,0.):vec2(0.));
  vec2 scale=k<4?vec2(3.3,.81):vec2(.93);
  vec2 f=abs(fract((uv+offset)*scale*.5)*2.-1.);
  vec2 sample_uv=(tile+.012+.975*f)*.25;
  vec3 swatch=texture(surface,sample_uv).rgb;
  c*=vec3(.65+.31*variation)+swatch*.4;
  if(k<4){
   float grain=fbm((uv+offset)*vec2(83.,3.7));
   c*=.80+.42*grain;
   c*=1.-.17*smoothstep(.82,.94,sin(uv.x*291.+grain*7.+3.*sin(uv.y*12.)));
  }
  if(use_normal_texture){
   vec2 relief_slope=texture(relief,sample_uv).xy*2.-1.;
   n=normalize(n+vec3(relief_slope.x,relief_slope.y,relief_slope.x)*.37);
  }
 }else if(k==8){
  c=embroidery(UV,c);
 }else if(k==14){
  vec2 pattern=abs(fract(UV*vec2(4.,5.))-.5);
  if(min(pattern.x,pattern.y)<.105)c=mix(c,accents[2],.54);
  if(abs(diamond(pattern)-.321)<.026)c=vec3(1.,.832,.52);
  if(abs(UV.y-.888)<.021||abs(UV.y-.931)<.009)c=accents[2];
 }else if(k==17){
  float u=abs(fract(st.x*2.2)-.5)+abs(fract(st.y*2.33)-.5);
  if(abs(u-.45)<.08||u<.13)c=accents[2];
 }
 if(k==7||k==8||k==14||k==15||k==17){
  c*=.955+.052*sin(st.x*341.)+.037*cos(st.y*300.)+.09*variation;
 }
 vec2 a=ao(p+n*.118);
 float relief_ao=clamp(1.16-.76*a.r-1.05*a.g,.44,1.);
 vec3 light=mix(vec3(.33,.375,.508),vec3(.685,.663,.689),day)*(.885+.172*n.y+.094*n.z);
 float z=p.z+bounds.y;
 vec3 towards=vec3(-p.x,1.49-p.y,.26-z);
 float cool=1./(1.+.48*dot(towards,towards));
 light+=mix(vec3(.165,.34,.712),vec3(.88,1.08,.982),day)*cool*(.45+1.09*max(0.,dot(n,normalize(towards))));
 float direct=through_window(p)*max(.07,dot(n,normalize(vec3(.39,.605,-1.))));
 light+=mix(vec3(.31,.493,.918),vec3(1.26,1.187,.831),day)*direct*(.8+.49*day);
 light*=mix(vec3(1.),vec3(1.15,.772,.689),dusk);
 float shine=0.;
 vec3 halo=vec3(0.);
 float flicker=flame();
 for(int i=0;i<8;i++){
  vec4 l=lamps[i];
  if(l.w<.001)continue;
  vec3 d=l.xyz-p;
  float d2=dot(d,d);
  float fac=l.w*l.w/(.123*l.w+.846*d2);
  float lambert=max(0.,dot(n,normalize(d)));
  float spec=max(0.,dot(n,normalize(toEye+normalize(d))));
  float firelight=(l.w>1.?flicker:1.);
  light+=vec3(1.,.61,.273)*(.081+.291*lambert)*fac*firelight;
  shine+=fac*pow(spec,25.)*.59;
  halo+=vec3(1.,.53,.229)*.033*fac*firelight;
 }
 light*=relief_ao;
 vec3 shaded=c*light;
 if(k==6||k==13){
  shaded*=1.-.35*smoothstep(1.,2.,light.r);
  float rim=pow(1.-max(0.,dot(n,toEye)),3.);
  shaded+=vec3(1.,.779,.44)*min(shine,1.)*(k==6?.38:.22);
  shaded+=vec3(.98,.846,.625)*rim*.263;
 }
 if(k==9)shaded+=c*vec3(.21,.28,.1)*(.47+cool)*day;
 if(k==10)shaded=vec3(1.68,1.14,.616);
 if(k==11||k==16)shaded=c*(k==11?1.97:1.24)*flicker;
 if(k==12){
  vec2 q=p.xy*6.+vec2(sin(TIME*.49)*.154,0.);
  float b=fbm(q)+.56*(p.y-1.046);
  vec3 garden=mix(vec3(.397,.72,.344),vec3(.986,1.181,.892),smoothstep(.22,.98,b));
  garden+=smoothstep(.745,1.09,b)*.371;
  shaded=mix(vec3(.188,.402,.668)*(.56+b*.495),garden,day);
  shaded=mix(shaded,vec3(1.475,.752,.26),dusk);
  shaded+=smoothstep(.764,.832,brush(q*4.))*vec3(.37,.335,.164);
 }
 shaded+=halo;
 if(p.y<.05)shaded*=resident_contact(p.xz);
 // Project the current animation away from the window onto the lit planks and rug.
 vec2 feet=p.xz-hero.xz;
 if(p.y<.05 && frameUV.z>0. && length(feet)<2.4){
  vec2 delta=feet*vec2(2.98,4.99);
  float contact=.50*exp(-dot(delta,delta));
  float h=feet.y*.78;
  vec2 q=shadow_uv.xy+vec2(feet.x+.39*feet.y,h)*shadow_uv.zw;
  float shadow=0.;
  if(h>0.&&min(q.x,q.y)>0.&&max(q.x,q.y)<1.){
   vec2 uvShadow=frameUV.xy+q*frameUV.zw;
   float cast=texture(fox,uvShadow).a;
   shadow=cast*(.055+.078*day+.267*direct)*smoothstep(0.,.08,h)*(1.-smoothstep(.92,1.55,h));
  }
  shaded*=(1.-contact)*(1.-shadow);
 }
 vec3 right=normalize(vec3(INV_VIEW_MATRIX[0].x,0.,INV_VIEW_MATRIX[0].z));
 shaded=covered_actor(shaded,p,CAMERA_POSITION_WORLD,hero-vec3(0.,.468,0.),right,day);
 ALBEDO=vec3(0.);
 EMISSION=pow(max(shaded,vec3(0.)),vec3(2.2))*EXPOSURE;
}
