vec3 sun_coords(vec3 p) {
    vec3 z = normalize(vec3(.64, 1., .32));
    vec3 x = normalize(cross(vec3(0., 1., 0.), z));
    vec3 y = cross(z, x);
    vec3 q = p + vec3(0., 0., 8.);
    return vec3(dot(q, x)/42. + .5, dot(q, y)/42. + .5,
                (length(vec3(25.6, 40., 12.8)) - dot(q, z) - .1)/83.9);
}

float noiseAt(vec2 p){return texture(patterns,p/256.).r;}
float dapple(vec3 p){
 vec2 q=p.xz-mix(vec2(.64,.32),sun_dir.xz/max(sun_dir.y,.28),shadow_mix)*p.y;
 vec2 uv=q*.94+vec2(.052*sin(.53*time+p.z),0.);
 float g=noiseAt(uv)+.54*noiseAt(uv*2.3)+.23*noiseAt(uv*7.)+.14*noiseAt(uv*17.);
 float opening=1.-smoothstep(1.03,2.16,length(q*vec2(.72,1.)));
 return smoothstep(.79,1.14,g+.59*opening);
}
float lightAt(vec3 uv,float bias){
 return step(uv.z-bias,texture(depthSun,uv.xy).r);
}
