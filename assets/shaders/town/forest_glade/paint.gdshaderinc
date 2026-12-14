#include "res://assets/shaders/weather/wet_surface.gdshaderinc"

// Set by the existing time-of-day and weather components. At noon the
// three-dimensional sun projection coincides with the baked reference.
uniform vec3 sun_dir = vec3(.52048, .81325, .26024);
uniform vec3 sky_light = vec3(1.);
uniform float cloud = 0.;
uniform float direct_loss = 0.;
uniform float twilight = 0.;
uniform float shadow_mix = 0.;
uniform float air_density = 0.;
uniform float moon = 1.;
uniform vec2 wind = vec2(1.5,.4);

const vec3 ORIGIN = vec3(1.56, 0.0, 22.62);
const float UNIT = 11.0 / 13.0;
uniform vec3 hero = vec3(0.);
uniform float night = 0.;
uniform float time = 0.;
uniform sampler2D depthSun : filter_nearest, repeat_disable;
uniform sampler2D patterns : filter_linear, repeat_enable;
uniform sampler2D contact : filter_linear, repeat_disable;
uniform sampler2D fox : filter_nearest, repeat_disable;
uniform sampler2D oak : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D bark : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D relief : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D surface : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec4 frameUV = vec4(0.);
uniform vec4 shadow_uv;
#include "res://assets/shaders/town/village_contacts.gdshaderinc"
uniform vec4 lanterns[12];

#include "res://assets/shaders/town/covered_actor.gdshaderinc"
#include "res://assets/shaders/town/forest_glade/sightline.gdshaderinc"

#ifdef FOREGROUND
uniform sampler2D behind : hint_screen_texture, filter_nearest, repeat_disable;
uniform sampler2D behind_depth : hint_depth_texture, filter_nearest, repeat_disable;
#endif

varying vec3 vP;
varying vec3 vN;
varying vec3 vC;
varying float vK;
varying vec2 texcoord;

void vertex() {
 vec3 p = ((MODEL_MATRIX * vec4(VERTEX, 1.)).xyz - ORIGIN)/UNIT;
 float kind = CUSTOM0.w;
 if(kind==3.||kind==4.||kind==11.){
  float sway=.55*sin(p.x*2.+time*1.7+p.z)+.37*sin(p.z*3.4+time*2.8);
  p.x+=sway*(1.+cloud*.28*wind.x)*(kind==3.?min(.06,p.y*.21):.048);
 }

 if(kind==20.){
  // Each droplet starts at a real impact point. RGB carries phase, lift and azimuth.
  vec3 spray=COLOR.rgb*2.;
  float launch=1.45+spray.g*2.26;
  float duration=2.*launch/9.81;
  float age=fract(time/duration+spray.r)*duration;
  p.y+=age*(launch-4.905*age);
  float angle=spray.b*6.2831853;
  p.xz+=age*vec2(cos(angle),sin(angle))*(.43+.43*launch);
 }
 texcoord = vec2(UV.x, 1. - UV.y);
 vP = p;
 vC = COLOR.rgb * 2.;
 vN = normalize(MODEL_NORMAL_MATRIX * NORMAL);
 vK = kind;
 POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(ORIGIN + p*UNIT, 1.);
}

#include "res://assets/shaders/town/forest_glade/canopy.gdshaderinc"
#include "res://assets/shaders/town/forest_glade/valley.gdshaderinc"

// Sample within one of the 4 x 4 painted swatches. Mirror at its borders.
vec3 swatch(float col,float row,vec2 coord){
 vec2 local=1.-abs(mod(coord,2.)-1.);
 return texture(surface,(vec2(col,row)+.024+.952*vec2(local.x,1.-local.y))*.25).rgb;
}
void fragment(){
 vec3 cameraPosition = (CAMERA_POSITION_WORLD - ORIGIN)/UNIT;
 vec3 p=vP,n=normalize(vN),base=vC;
 bool reflected_view=cameraPosition.y<-.31 && !IN_SHADOW_PASS;
 if(reflected_view && p.y<-.31)discard;
 float fade=0.;
 if(!IN_SHADOW_PASS && foreground!=0.)fade=reveal(p,cameraPosition,hero);
#ifdef FOREGROUND
 if(fade<=.001||fade>=.999)discard;
 float background_z=textureLod(behind_depth,SCREEN_UV,0.).r;
 if(FRAGCOORD.z<=background_z)discard;
#else
 if(fade>.001)discard;
#endif
 int materialId=int(vK+.5);
 if(materialId==21){
  vec2 face=vec2(p.x-p.z*.8,p.y+.21*p.z);
  vec2 stone_uv=mix(face,p.xz,smoothstep(.46,.89,abs(n.y)));
  float cracks=noiseAt(stone_uv*4.3);
  float moss=noiseAt(stone_uv*2.8+.37*cracks)+.31*noiseAt(stone_uv*8.);
  base*=.38+1.13*swatch(3.,0.,stone_uv*.79);
  base=mix(base,vec3(.269,.465,.16)*(.58+cracks*.64),
    smoothstep(.97,1.32,moss+.43*n.y)*.83);
  base*=.74+.29*smoothstep(-.34,.38,p.y)+.13*cracks;
 }
 if(materialId==11){
  vec4 sprig=texture(oak,texcoord);
  if(sprig.a<.47) discard;
  base*=.50+.98*sprig.r;
 }
 if(materialId==6){
  vec3 paint=texture(bark,texcoord).rgb;
  vec3 bump=texture(relief,texcoord).rgb*2.-1.;
  vec3 tangent=normalize(cross(n,vec3(.001,1.,.003)));
  n=normalize(n+.48*(tangent*bump.x+cross(tangent,n)*bump.y));
  float moss=smoothstep(.045,.106,paint.g-paint.b-(paint.r-paint.g)*1.27);
  float trail=noiseAt(vec2(texcoord.x*8.2,(1.-texcoord.y)*4.6));
  moss=max(moss,.86*(1.-smoothstep(.16,1.36,p.y)) * smoothstep(.28,.75,trail));
  base*=paint*1.42+.14;
  base=mix(base,vec3(.435,.593,.224)*(.36+paint.g),moss*.93);
 }
 vec2 wall=vec2(p.x+p.z,p.y);
 if(materialId==7){
   base*=swatch(0.,0.,wall*.58)*1.05+.217;
   base*=.79+.21*smoothstep(.34,1.14,p.y);
 }else if(materialId==9||materialId==10){
   vec2 board=materialId==9?wall:wall.yx;
   base*=swatch(1.,0.,board*vec2(1.18,.63))*1.92+.32;
 }else if(materialId==8){
   vec2 a=vec2(p.z,p.x+.3*p.y);
   float worn=swatch(1.,2.,a*.52).r;
   base*=.54+swatch(1.,1.,a*.91)*1.27;
   base=mix(base,vec3(.53,.56,.22),smoothstep(.53,.74,worn)*.52);
 }else if(materialId==12){
   base*=swatch(0.,1.,vec2(p.x+p.z,p.y)*.68)*1.21+.25;
 }else if(materialId==15){
   base*=.64+swatch(1.,3.,wall*1.6)*.93;
 }else if(materialId==2){
   vec3 stone=swatch(3.,0.,p.xz*.72);
   float moss=swatch(1.,2.,p.xz*.82).r;
   base*=.34+1.24*stone;
   base=mix(base,vec3(.48,.59,.26),smoothstep(.45,.68,moss)*.64);
 }else if(materialId==1){
   base*=.49+swatch(3.,3.,p.xz*.51)*1.21;
 }
 float dist=length(cameraPosition-p);
 vec3 L=normalize(mix(vec3(.64,1.,.32),sun_dir,shadow_mix));
 float nl=max(0.,dot(n,L));
 vec3 uvw=sun_coords(p+.023*n);
 float occ=0.;
 for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++)occ+=lightAt(uvw+vec3(float(i),float(j),0.)*.00043,.00054)/9.;
 float dap=dapple(p);
 float sun=mix(occ, .94, shadow_mix)*(.24+.76*dap)*(1.-direct_loss);
 float green=(materialId==3||materialId==4||materialId==11)?1.:0.;
 vec2 uv=p.xz+p.y*vec2(.74,.83);
 if(materialId==6)uv=vec2((p.x+p.z*.63)*3.1,p.y*.48);
 float noise=noiseAt(uv*3.8)*.45+noiseAt(uv*10.)*.25+noiseAt(uv*32.)*.21+noiseAt(uv*90.)*.09;
 base*=.74+floor(noise*12.)*.047;
 if(abs(vK-1.)<.3)base*=.88+.23*noiseAt(p.xz*2.);
 if(materialId==6)base*=.91+.17*noiseAt(uv*7.);
 float ao=texture(contact,(p.xz+vec2(32.,48.))/64.).r;
 ao=mix(.34+.66*ao,1.,smoothstep(.0,.96,p.y));
 vec2 delta=p.xz-hero.xz;
 ao*=1.-.59*exp(-dot(delta*vec2(2.85,5.9),delta*vec2(2.85,5.9)))*(1.-smoothstep(.09,.31,p.y));
 if(p.y<.10)ao*=resident_contact(p.xz);
 // Rotate the live sprite shadow into the current sunlight, keeping feet fixed.
 if(shadow_mix>0. && p.y<.1){
    float a = (atan(sun_dir.z,sun_dir.x)-atan(.32,.64))*shadow_mix;
    delta = mat2(vec2(cos(a),-sin(a)),vec2(sin(a),cos(a)))*delta;
 }
 if(p.y<.1 && frameUV.z>0. && abs(delta.x)<2.3 && abs(delta.y)<.85){
   vec2 q=shadow_uv.xy+vec2(delta.x-delta.y*1.78,-delta.y*2.23)*shadow_uv.zw;
   if(min(q.x,q.y)>0.&&max(q.x,q.y)<1.)
    ao*=1.-texture(fox,frameUV.xy+q*frameUV.zw).a*(.16+.31*sun)*(1.-.5*night)*(1.-cloud*.67);
 }
 // Use the same wetting, puddle and sloped snow masks as the rest of the game.
 vec3 world_p = ORIGIN + p*UNIT;
 vec4 wet = wet_surface_sample(world_p,n);
 float cover = snow_surface_sample(world_p,n);
 if (materialId == 11 || materialId == 3) {
    cover = max(cover,weather_snow*smoothstep(.32,.82,noise)*.95);
 }
 if (materialId != 1 && materialId != 2) wet.y = 0.;
 base *= 1.-wet.x*weather_darkening;
 base = mix(base, snow_surface_color(world_p)*vec3(1.29,1.19,1.07), cover);
 float hemi=.54+.46*n.y;
 vec3 shade=vec3(.42,.53,.68)*(.69+.31*hemi)+vec3(.08,.034,.02)*max(0.,n.x*-1.);
 vec3 light=shade+vec3(.83,.7,.34)*(sun*(.13+.87*nl)+.045);
 light+=green*sun*vec3(.18,.11,.005);
 vec3 c=(mix(base,base*vec3(.98,.87,1.04),green)*light+vec3(.018,.053,.084)*(1.-sun))*ao;
 c=mix(c,c*vec3(.39,.52,.76)+vec3(.026,.036,.087),night);
 c *= sky_light;
 if(cover>.001){
    vec3 powder = vec3(.78,.855,.94)*(.66+.34*ao)*(.86+.14*n.y);
    c = mix(c,powder*(1.-.65*night),cover*.58);
 }
 c = mix(c,c * vec3(.77,.89,1.1) + vec3(.053,.078,.109) * ao*(1.-night*.56),cloud);
 if(wet.x>.001 || wet.y>.001){
    vec3 view_dir = normalize(cameraPosition-p);
    vec3 wet_n = normalize(n+vec3(wet.z,.0,wet.w));
    vec3 reflected = reflect(-view_dir,wet_n);
    float film = wet_film_amount(wet.x)*weather_wet_specular;
    float fresnel = pow(1.-clamp(dot(wet_n,view_dir),0.,1.),3.);
    vec3 water_sky = mix(vec3(.56,.74,.83),vec3(.15,.26,.48),night);
    float leaves = noiseAt(world_p.xz*1.5+reflected.xz*2.5);
    float mirror = (.22+fresnel*.45+leaves*.38)*(1.-weather_puddle_roughness);
    c += water_sky*film*(.035+.26*fresnel)*(1.-weather_wet_roughness);
    c = mix(c,water_sky*mirror+length(wet.zw)*1.1,wet.y*(1.-cover));
 }
 if(materialId>=16 && materialId<=20){
  c=valley_color(materialId,p,vC,cameraPosition,sun,SCREEN_UV,INV_VIEW_MATRIX[0].xz);
 }
 if(materialId==5)c=base*vec3(1.13,1.13,1.04);
 if(materialId==14){
   float glow=smoothstep(.24,.69,noiseAt(wall*1.42));
   c=base*vec3(1.2,1.05,.88)*(.57+.37*glow+.21*night)+vec3(.07,.038,.014);
 }
 for(int i=0;i<12;i++){
  vec4 lamp=lanterns[i];vec3 d=lamp.xyz-p;
  c+=vec3(1.,.42,.089)*(.19+.53*night+.21*cloud)*pow(max(0.,1.-length(d)/lamp.w),2.);
 }
 vec3 pool=p-vec3(-1.74,2.24,-2.28);
 c+=(night+.33*cloud)*vec3(.88,.39,.073)*max(0.,1.-length(pool*vec3(.61,.28,.61)));
 float fog=1.-exp(-(.058+air_density)*max(dist-10.2+air_density*36.,0.));
 vec3 haze=mix(vec3(.38,.7,.72),vec3(.97,.91,.61),smoothstep(13.,37.,dist)*.84);
 vec3 horizon = mix(vec3(1.,.50,.27),vec3(.98,.76,.61),smoothstep(-.4,.4,sun_dir.x));
 haze = mix(haze,horizon,twilight*.85);
 haze = mix(haze,vec3(.62,.74,.80),cloud*.86);
 haze = mix(haze,vec3(.17,.31,.52)*(.74+.26*moon),night);
 if(materialId==5 || materialId==14) fog *= 1.-cloud*.52;
 if(materialId>=16 && materialId<=20){
  float mist=1.-exp(-(.021+air_density)*max(dist-11.+air_density*25.,0.));
  fog=mist;
  haze=mix(haze,vec3(.63,.84,.88),.58*(1.-twilight)*(1.-night)*(1.-cloud));
 }
 if(materialId>=18 && materialId<=21){
  vec3 spray=mix(vec3(.78,.899,.912)*sky_light,vec3(.183,.34,.51),night);
  c=mix(c,spray*(1.-.34*cloud),splash_mist(p));
 }
 c=mix(c,haze,fog);
 if(!reflected_view && !IN_SHADOW_PASS && fade<.72 && p.y>.22){
  vec3 right=normalize(vec3(INV_VIEW_MATRIX[0].x,0.,INV_VIEW_MATRIX[0].z));
  vec3 outline=covered_actor(c,p,cameraPosition,hero,right,1.-night);
  c=mix(outline,c,smoothstep(.03,.72,fade));
 }
 // Palette calculations are display-referred. Godot composites in linear light.
 vec3 painted = mix(pow((max(c, vec3(0.)) + .055)/1.055, vec3(2.4)), c/12.92, lessThanEqual(c, vec3(.04045)));

 // A real directional shadow replaces the fixed projection as the sun travels.
 // Preserve the hand-painted fill through physical exposure changes.
 float moving = shadow_mix*(1.-direct_loss)*.69;
 if(reflected_view || materialId==5 || materialId==14 || (materialId>=16 && materialId<=20)) moving=0.;
#ifdef FOREGROUND
 // Composite the nearest surface against a single opaque copy. This avoids
 // stacking all of the leaves, shingles and back faces into a solid wall.
 vec3 under=textureLod(behind,SCREEN_UV,0.).rgb;
 vec3 blend=mix(sqrt(max(painted,vec3(0.))),sqrt(max(under,vec3(0.))),fade);
 painted=blend*blend;
 moving*=(1.-fade)*(1.-fade);
 ALPHA=1.;
 // Once the view opens, retain the underlying billboard depth for the focus pass.
 // A small positive bias still orders overlapping foreground faces in reverse Z.
 float revealed_z=mix(background_z,FRAGCOORD.z,.0001);
 DEPTH=mix(FRAGCOORD.z,revealed_z,smoothstep(.03,.94,max(foreground,fade)));
#endif
 EMISSION = painted*(1.-moving)*EXPOSURE;
 ALBEDO = painted*moving;
 ROUGHNESS = 1.;
 SPECULAR = 0.;
}

void light() {
 if (LIGHT_IS_DIRECTIONAL && dot(LIGHT,mat3(VIEW_MATRIX)*sun_dir)>.99) {
    DIFFUSE_LIGHT += vec3(ATTENUATION);
 }
}
