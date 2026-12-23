shader_type spatial;
render_mode cull_disabled, ambient_light_disabled, specular_disabled, fog_disabled;

// The atlas contains a painted sRGB palette. Light in that palette like the
// room and forest, then hand linear colour to the same camera pass.
uniform sampler2D fox : filter_nearest, repeat_disable;
uniform sampler2D patterns : filter_linear, repeat_enable;
uniform vec4 frameUV;
uniform float sweep_pivot = 0.;
uniform bool interior = false;
uniform float day = 1.;
uniform float dusk = 0.;
uniform vec2 bounds;
uniform vec4 lamps[8];
uniform sampler2D depthSun : filter_nearest, repeat_disable;
uniform vec3 sun_dir;
uniform vec3 sky_light;
uniform float cloud;
uniform float direct_loss;
uniform float twilight;
uniform float shadow_mix;
uniform float night;
uniform float time;
uniform vec4 lanterns[12];

#include "res://assets/shaders/town/forest_glade/canopy.gdshaderinc"
#include "res://assets/shaders/town/hearth/window.gdshaderinc"

varying vec3 wp;
varying vec3 right;

void vertex(){
 // Fixed-Y billboard. Mirroring is already encoded in AnimatedSprite3D's UVs.
 right=normalize(cross(vec3(0.,1.,0.),MAIN_CAM_INV_VIEW_MATRIX[2].xyz));
 wp=MODEL_MATRIX[3].xyz+right*VERTEX.x*length(MODEL_MATRIX[0].xyz)
    +vec3(0.,VERTEX.y*length(MODEL_MATRIX[1].xyz),0.);
 POSITION=PROJECTION_MATRIX*VIEW_MATRIX*vec4(wp,1.);
}

float coverage(vec2 uv){
 vec2 q=(uv-frameUV.xy)/frameUV.zw;
 if(min(q.x,q.y)<0.||max(q.x,q.y)>=1.)return 0.;
 return textureLod(fox,uv,0.).a;
}
// Estimate the direction of the silhouette at two radii. Only the lit side
// picks up the rim, without drawing a line outside the original cutout.
vec2 contour(vec2 coord,vec2 px){
 return vec2(coverage(coord-vec2(px.x,0.))-coverage(coord+vec2(px.x,0.)),
             coverage(coord+vec2(0.,px.y))-coverage(coord-vec2(0.,px.y)));
}

vec3 room_light(vec3 ink,vec3 p,vec3 n,float rim,float top){
 vec3 w=vec3(-p.x,1.49-p.y,.26-p.z-bounds.y);
 float cool=1./(1.+.48*dot(w,w));
 float window=through_window(p);
 vec3 tint=mix(vec3(.33,.57,1.),vec3(1.,.919,.641),day);
 tint=mix(tint,vec3(1.,.51,.266),dusk);
 vec3 light=mix(vec3(.492,.516,.663),vec3(.772,.731,.735),day)*(.82+.19*top+.102*n.y);
 vec3 rimlight=tint*(.53*cool+.277*window+.046)*rim*(.62+.34*n.y);
 light+=tint*(.54*cool+.365*window)*(.49+.42*top);
 light+=vec3(.068,.039,.027)*(1.-top);
 float pulse=flame();
 for(int i=0;i<8;i++){
  vec4 l=lamps[i];
  if(l.w<.001)continue;
  vec3 d=l.xyz-p;
  float falloff=l.w*l.w/(.123*l.w+.846*dot(d,d));
  vec3 warm=vec3(1.,.532,.177)*min(1.78,falloff)*(l.w>1.?pulse:1.);
  float side=max(0.,dot(n,normalize(d)));
  light+=warm*(.114+.259*side);
  rimlight+=warm*(.041+.42*side)*rim;
 }
 light=light/(1.+max(vec3(0.),light-1.01)*.49);
 return ink*light+rimlight*(.41+ink*.6)+vec3(.023,.014,.016);
}

vec3 forest_light(vec3 ink,vec3 p,vec3 n,float rim,float top){
 vec3 coord=sun_coords(p);
 float visible=0.;
 for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)
  visible+=lightAt(coord+vec3(float(x),float(y),0.)*.00065,.00054)/9.;
 float direct=mix(visible,.94,shadow_mix)*(.24+.76*dapple(p))*(1.-direct_loss)*(1.-night);
 vec3 sun=normalize(mix(vec3(.64,1.,.32),sun_dir,shadow_mix));
 float side=max(0.,dot(n,sun));
 vec3 tint=mix(vec3(1.,.835,.51),vec3(1.,.516,.272),twilight);
 vec3 sky=mix(vec3(.786,.753,.769),vec3(.542,.574,.746),night);
 sky*=mix(vec3(1.),vec3(1.08,1.,1.06),cloud);
 vec3 light=(sky*(.76+.27*top+.073*n.y)+tint*direct*(.145+.367*side+.089*top))*sky_light;
 vec3 edge=tint*direct*(.105+.338*side);
 edge+=mix(vec3(.094,.143,.132),vec3(.159,.288,.47),night)*(.35+.53*max(0.,n.y));
 for(int i=0;i<12;i++){
  vec4 l=lanterns[i];
  vec3 d=l.xyz-p;
  float a=clamp(1.-length(d)/max(.001,l.w*2.7),0.,1.);
  vec3 warm=vec3(1.,.51,.16)*a*a*(.32+1.94*night+.53*cloud);
  float lit=max(0.,dot(n,normalize(d)));
  light+=warm*(.34+.73*lit);
  edge+=warm*(.31+lit);
 }
 vec3 bounce=mix(vec3(.038,.045,.053),vec3(.038,.051,.101),night);
 vec3 lit=ink*light+bounce*(1.-direct*.53)+edge*rim*(.59+.41*ink);
 // Keep small facial marks legible when the sun breaks through the canopy.
 float peak=max(lit.r,max(lit.g,lit.b));
 return lit/(1.+max(0.,peak-.86)*.58);
}

void fragment(){
 vec2 px=1./vec2(textureSize(fox,0));
 px.x*=sign(dFdx(UV.x));
 vec4 texel=textureLod(fox,UV,0.);
 if(texel.a<.49)discard;
 // Project only the part below the feet onto the lane along the view ray.
 // One centimetre of clearance covers the uneven paving. Keep the original
 // silhouette and let nearer scenery occlude it normally.
 DEPTH=FRAGCOORD.z;
 float contact_y=NODE_POSITION_WORLD.y-sweep_pivot+.012;
 if(sweep_pivot>0. && !IN_SHADOW_PASS && PROJECTION_MATRIX[3][3]==0.
     && wp.y<contact_y && CAMERA_POSITION_WORLD.y>contact_y+.1){
  float t=(contact_y-wp.y)/(CAMERA_POSITION_WORLD.y-wp.y);
  vec3 contact=mix(wp,CAMERA_POSITION_WORLD,t);
  vec4 clip=PROJECTION_MATRIX*VIEW_MATRIX*vec4(contact,1.);
  DEPTH=(clip.z/clip.w-CLIP_SPACE_FAR)/(1.-CLIP_SPACE_FAR);
 }
 vec2 slope=contour(UV,px*3.)*.64+contour(UV,px*9.)*.36;
 vec3 front=cross(right,vec3(0.,1.,0.));
 vec3 n=normalize(front*.64+right*slope.x+vec3(0.,slope.y+.169,0.));
 float rim=min(1.,length(slope));
 vec3 ink=texel.rgb;
 float top=smoothstep(.025,1.25,wp.y);
 ink=mix(ink,vec3(dot(ink,vec3(.28,.62,.10))),.062);
 ink=max(vec3(0.),(ink-.49)*1.22+.463)*(.929+.09*top);
 ink*=1.-.21*rim;
 vec3 c;
 float moving=0.;
 if(interior){
  c=room_light(ink,wp,n,rim,top);
 }else{
  vec3 p=(wp-vec3(1.56,0.,22.62))*(13./11.);
  c=forest_light(ink,p,n,rim,top);
  moving=shadow_mix*(1.-direct_loss)*.47;
 }
 vec3 painted=pow(max(c,vec3(0.)),vec3(2.2));
 EMISSION=painted*(1.-moving)*EXPOSURE;
 ALBEDO=painted*moving;
 ROUGHNESS=1.;
 SPECULAR=0.;
}

void light(){
 if(LIGHT_IS_DIRECTIONAL&&dot(LIGHT,mat3(VIEW_MATRIX)*sun_dir)>.99)
  DIFFUSE_LIGHT+=vec3(ATTENUATION);
}
