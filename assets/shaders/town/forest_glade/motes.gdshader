shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never, fog_disabled;

uniform float cloud = 0.;
uniform float time = 0.;
uniform float night = 0.;
varying float intensity;

void vertex() {
    vec3 p = VERTEX;
    float f = p.x*2.5 + p.z*1.9;
    p += vec3(sin(f+time*.52), .44*cos(f+time*.63), .6*sin(f+time*.54));
    vec4 pos = MODELVIEW_MATRIX*vec4(p,1.);
    float depth = max(.01, -pos.z*13./11.);
    intensity = (.5+.5*sin(time*1.51+f))*(.44+.83*night)*smoothstep(2.,6.,depth);
    float size = clamp((.041+.036*sin(f)+night*.045)*VIEWPORT_SIZE.y/depth, 1.,17.);
    POSITION = PROJECTION_MATRIX*pos;
    POSITION.xy += (UV-.5)*2.*size*POSITION.w/VIEWPORT_SIZE;
}

void fragment() {
    float amount = intensity*(1.-smoothstep(.06,.49,length(UV-.5)));
    ALBEDO = vec3(1.,.76,.16);
    ALPHA = amount*(1.-cloud);
}
