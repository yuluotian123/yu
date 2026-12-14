#[compute]
#version 450
layout(local_size_x = 8, local_size_y = 8) in;
layout(rgba16f, set = 0, binding = 0) uniform writeonly image2D destination;
layout(set = 0, binding = 1) uniform sampler2D colorMap;
layout(set = 0, binding = 2) uniform sampler2D depthMap;
layout(set = 0, binding = 3) uniform sampler2D patterns;
layout(set = 0, binding = 4) uniform sampler2D depthSun;
struct SpritePlane { vec4 bounds; vec4 depth; };
layout(std430, set = 0, binding = 7) readonly buffer CharacterPlanes { SpritePlane sprites[]; };
layout(push_constant, std430) uniform Params {
    mat4 toWorld;
    vec4 camera; // position in glade space, focus distance
    vec4 frame; // resolution, seconds, night
    vec4 weather; // cloud cover, twilight, east-west sun direction, sprite count
} pc;
#define res pc.frame.xy
#define time pc.frame.z
#define night pc.frame.w
#define eye pc.camera.xyz
#define focus pc.camera.w

vec3 sun_coords(vec3 p) {
    vec3 z = normalize(vec3(.64, 1., .32));
    vec3 x = normalize(cross(vec3(0., 1., 0.), z));
    vec3 y = cross(z, x);
    vec3 q = p + vec3(0., 0., 8.);
    return vec3(dot(q, x)/42. + .5, dot(q, y)/42. + .5,
                (length(vec3(25.6, 40., 12.8)) - dot(q, z) - .1)/83.9);
}

// The surface shader and these samples both use the original painted palette.
vec3 display_color(vec2 uv) {
    vec3 c = max(vec3(0.),textureLod(colorMap, uv, 0.).rgb);
    return mix(1.055 * pow(c, vec3(1./2.4)) - .055, 12.92*c, lessThanEqual(c, vec3(.0031308)));
}
float noiseAt(vec2 p){ return textureLod(patterns, fract(p/256.), 0.).r; }
float dapple(vec3 p){
 vec2 q=p.xz-vec2(.64,.32)*p.y;
 vec2 uv=q*.94+vec2(.052*sin(.53*time+p.z),0.);
 float g=noiseAt(uv)+.54*noiseAt(uv*2.3)+.23*noiseAt(uv*7.)+.14*noiseAt(uv*17.);
 float opening=1.-smoothstep(1.03,2.16,length(q*vec2(.72,1.)));
 return smoothstep(.79,1.14,g+.59*opening);
}

float lightAt(vec3 uv, float bias) {
    ivec2 size = textureSize(depthSun,0);
    ivec2 uvp = clamp(ivec2(uv.xy * vec2(size)),ivec2(0),size-1);
    return step(uv.z-bias, texelFetch(depthSun,uvp,0).r);
}

// Only the opaque texels of the current pose write this plane's depth.
bool actor_at(vec2 ndc, float depth) {
 for(int i=0;i<int(pc.weather.w);i++){
  SpritePlane plane=sprites[i];
  if(any(lessThan(ndc,plane.bounds.xy)) || any(greaterThan(ndc,plane.bounds.zw))) continue;
  float z=dot(plane.depth.xy,ndc)+plane.depth.z;
  // Faded leaves keep a small positive reverse-Z bias to sort overlapping faces.
  float tolerance=max(2e-7,abs(z)*.0016)+dot(abs(plane.depth.xy),2./res);
  if(abs(z-depth)<tolerance) return true;
 }
 return false;
}

void main(){
 ivec2 pixel = ivec2(gl_GlobalInvocationID.xy);
 if(any(greaterThanEqual(pixel,ivec2(res)))) return;
 vec2 tc = (vec2(pixel)+.5)/res;
 float depth=texelFetch(depthMap,pixel,0).r;
 bool actor=actor_at(tc*2.-1.,depth);
 vec4 hit = pc.toWorld*vec4(tc*2.-1.,depth,1.);
 vec3 ray = hit.xyz/max(.000001,hit.w)-eye;
 float dist=length(ray);
 vec3 c=display_color(tc);
 float coc=actor?0.:clamp(abs(1.-focus/dist)-.18,0.,1.7);
 // Keep the far bank soft while retaining the smaller breaks in the current.
 vec3 world=eye+ray;
 float basin=smoothstep(11.,14.,world.x)*(1.-smoothstep(23.,27.,world.x))
            *smoothstep(-26.,-22.,world.z)*(1.-smoothstep(3.8,5.3,world.y));
 coc*=1.-.64*basin;
 vec3 bloom=vec3(0.),blur=vec3(0.);
 for(int i=0;i<16;i++){
  float t=float(i)*2.39996;
  vec2 off=vec2(cos(t),sin(t))*sqrt(float(i)+.2)*vec2(res.y/res.x,1.);
  vec3 s=display_color(tc+off*.0037);
  bloom+=max(s-.775,0.);
  blur+=display_color(tc+off*coc*.0015);
 }
 c=mix(c,blur/16.,smoothstep(.005,.21,coc)*.94);
 float jitter=fract(52.982*fract(dot(vec2(tc.x,1.-tc.y)*res,vec2(.06711056,.00583715))));
 float shaft=0.;
 float clear = (1.-pc.weather.x)*(1.-pc.weather.x);
 vec3 sun_tint = mix(vec3(1.,.89,.55), vec3(1.35,.58,.24), pc.weather.y);
 float drift = pc.weather.z-.52048;
 vec3 dir=ray/dist;
 for(int i=0;i<24;i++){
  float l=(float(i)+jitter)/24.*min(dist,27.);
  vec3 a=eye+dir*l;
  vec3 u=sun_coords(a);
  shaft+=lightAt(u,.0002)*dapple(a)*smoothstep(3.,11.,l);
 }
 shaft*=min(dist,27.)/24.;
 c+=sun_tint*clear*shaft*.015*(1.-.92*night);
 float band=dot(normalize(ray),vec3(1.,-.67,0.))+.009*sin(time*.53)+drift*.33;
 float beam=exp(-pow(abs(band-.136)*27.,2.))*.56+exp(-pow(abs(band-.225)*58.,2.))*.25+exp(-pow(abs(band-.364)*13.,2.))*.52;
 c+=mix(vec3(1.,.93,.59),sun_tint,pc.weather.y)*clear*beam*smoothstep(7.,14.,dist)*.17*(1.-night);
 float rayAge=1.-exp(-max(0.,dist-6.)*.17);
 float halo=pow(max(0.,1.-length((tc-vec2(.74,0.))*vec2(1.56,1.08))),2.);
 c+=clear*rayAge*vec3(.95,.67,.22)*halo*.23*(1.-night);
 
 c+=bloom*(.058+.07*night)*(actor?.26:1.);
 c=clamp((c-.4)*1.106+.392,0.,3.);
 c=c-min(max(c-.82,0.),vec3(1.))*.26;
 vec2 v=(tc-.5)*vec2(.92,1.);
 c*=1.-.41*smoothstep(.105,.54,dot(v,v));
 // The intermediate reference buffer is an 8-bit target.
 imageStore(destination, pixel, vec4(round(clamp(c,0.,1.)*255.)/255.,float(actor)));
}
