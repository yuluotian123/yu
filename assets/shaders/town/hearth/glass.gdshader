shader_type spatial;
render_mode unshaded, fog_disabled, cull_disabled, depth_draw_never, depth_test_disabled;

uniform sampler2D scene : hint_screen_texture, repeat_disable, filter_linear_mipmap;
uniform sampler2D depth : hint_depth_texture, repeat_disable, filter_nearest;
uniform sampler2D noise_map : repeat_enable, filter_linear;
uniform float back_wall = -2.5;
uniform float day = 1.;
uniform float dusk = 0.;
uniform vec3 hero = vec3(0.,.5,0.);
#include "res://assets/shaders/town/village_contacts.gdshaderinc"

void vertex(){
 POSITION=vec4(VERTEX.xy,1.,1.);
}

float hash(vec2 x){return fract(52.982*fract(dot(x,vec2(.06711056,.00583715))));}
float motes(vec2 uv,float speed){
 vec2 cell=floor(uv);
 float seed=hash(cell);
 vec2 p=fract(uv)-.5-.35*sin(vec2(seed*12.,seed*44.)+TIME*speed);
 return (1.-smoothstep(.004,.064,length(p)))*smoothstep(.68,.96,seed)*(.5+.5*sin(TIME*1.3+seed*77.));
}

bool on_billboard(vec2 offset, vec2 front){
 return dot(offset,offset)<1.44 && abs(dot(offset,front))<.003;
}

void fragment(){
 vec2 res=VIEWPORT_SIZE;
 float grid=clamp(floor(res.y/390.+.5),2.,12.);
 // Anchor the subtle pixel grid on the centre of the room as the camera moves.
 vec4 mark=PROJECTION_MATRIX*VIEW_MATRIX*vec4(0.,0.,0.,1.);
 vec2 origin=round((mark.xy/mark.w*vec2(.5,-.5)+.5)*res);
 vec2 uv=(floor((SCREEN_UV*res-origin)/grid)*grid+origin+grid*.5)/res;
 float d=textureLod(depth,uv,0.).r;
 vec4 p=INV_PROJECTION_MATRIX*vec4(uv*2.-1.,d,1.);
 p/=p.w;
 vec3 pos=(INV_VIEW_MATRIX*p).xyz;
 // A small footprint keeps thin lines readable inside the same cell as the room.
 vec3 base=textureLod(scene,uv,max(0.,log2(grid)-.92)).rgb;
 vec3 centerTexel=texelFetch(scene,ivec2(clamp(uv*res,vec2(0.),res-1.)),0).rgb;
 vec3 c=mix(base,centerTexel,.49);
 float z=-p.z;
 float center=-(VIEW_MATRIX*vec4(hero,1.)).z;
 float coc=smoothstep(1.16,2.76,center-z)*2.66+smoothstep(2.21,4.16,z-center)*1.29;
 c=mix(c,textureLod(scene,uv,coc).rgb,smoothstep(.1,1.,coc));
 vec3 glow=textureLod(scene,uv,3.05).rgb*.39+textureLod(scene,uv,4.8).rgb*.39+textureLod(scene,uv,6.01).rgb*.22;
 c+=max(vec3(0.),glow-.31)*.309+glow*.062;
 // Clip the light volume against real geometry. The fanlight silhouette and
 // the crossbars in this projection match the projected light in the surface shader.
 vec3 ray=normalize(pos-CAMERA_POSITION_WORLD);
 vec3 start=CAMERA_POSITION_WORLD;
 float span=min(10.,length(pos-start));
 float sun=0.;
 for(int i=0;i<12;i++){
  vec3 q=start+ray*(span*(float(i)+.5)/12.);
  float f=q.z-back_wall-.207;
  vec2 st=q.xy+vec2(.39,.605)*f;
  float s=length(vec2(st.x,max(0.,st.y-1.63)));
  float k=smoothstep(.76,.97,st.y)*(1.-smoothstep(.649,.815,s))*smoothstep(.0,.17,f);
  k*=.43+.57*smoothstep(.011,.075,min(abs(abs(st.x)-.256),abs(st.y-1.243)));
  sun+=k*texture(noise_map,st*.039+.003*sin(TIME*.457)).r*exp(-max(0.,f)*.54);
 }
 sun*=.096*span;
 vec2 floating=(uv-.5)*vec2(res.x/res.y,1.)-.119*CAMERA_POSITION_WORLD.xy+vec2(0.,.005)*TIME;
 float dust=motes(floating*11.,.46)+motes(floating*18.+.35,.314);
 vec3 tint=mix(vec3(.166,.341,.718),vec3(1.,.861,.496),day);
 tint=mix(tint,vec3(1.,.455,.144),dusk);
 c+=tint*(sun*(.084+.138*day)+dust*(.091+.45*sun));
 // Test the native depth, since a whole grid cell can straddle a face and a window.
 float z0=textureLod(depth,SCREEN_UV,0.).r;
 vec4 sample_pos=INV_PROJECTION_MATRIX*vec4(SCREEN_UV*2.-1.,z0,1.);
 vec3 point=(INV_VIEW_MATRIX*(sample_pos/sample_pos.w)).xyz;
 vec2 front=normalize(INV_VIEW_MATRIX[2].xz);
 bool actor=on_billboard(point.xz-hero.xz,front);
 for(int i=0;i<resident_count;i++) actor=actor||on_billboard(point.xz-residents[i],front);
 if(actor && point.y>.014 && point.y<2.6){
  vec3 ink=texelFetch(scene,ivec2(FRAGCOORD.xy),0).rgb;
  c=mix(c,ink+glow*.011+tint*sun*.034,.86);
 }
 float radial=length((uv-.5)*vec2(1.29,1.));
 c*=1.012-.44*smoothstep(.315,.808,radial);
 c=mix(vec3(dot(c,vec3(.29,.601,.109))),c,1.041);
 vec3 knee=max(c-.676,vec3(0.));
 c=min(c,vec3(.676))+knee/(1.+knee*2.89);
 ALBEDO=max(c,vec3(.0));
}
