#[compute]
#version 450
layout(local_size_x = 8, local_size_y = 8, local_size_z = 1) in;
layout(rgba16f, set = 0, binding = 0) uniform image2D scene_color;
layout(set = 0, binding = 1) uniform sampler2D source;
layout(push_constant, std430) uniform Params {
	vec4 settings; // size.xy, grid strength, target height
	vec4 paint; // integer pixel width, first block origin.xy, unused
} params;

// The entire village, including moving silhouettes, shares one sampling grid.
vec3 linear_color(vec3 c) {
    return mix(pow((c+.055)/1.055,vec3(2.4)), c/12.92, lessThanEqual(c,vec3(.04045)));
}

void main() {
	int width = int(params.paint.x);
	ivec2 cell = ivec2(gl_GlobalInvocationID.xy) * width + ivec2(params.paint.yz);
	ivec2 pixel = max(ivec2(0),cell);
	ivec2 size = ivec2(params.settings.xy);
	if (any(greaterThanEqual(pixel, size))) return;
	ivec2 extent = min(cell + width, size) - pixel;
    float strength = params.settings.z;
    if (width == 1) strength = 0.;
    vec3 cell_color = vec3(0.);
    float has_actor = 0.;
    if (strength > 0.) {
        float height = params.settings.w;
        vec3 ramp = height >= 540. ? vec3(72.,.16,.57)
                  : height <= 270. ? vec3(40.,.65,.90) : vec3(56.,.31,.73);
        vec3 center = texelFetch(source, pixel + extent/2, 0).rgb;
        center *= center;
        float total = 0.;
        vec3 sum = vec3(0.);
        for (int y = 0; y < extent.y; y++) {
            for (int x = 0; x < extent.x; x++) {
                vec4 sample_color = texelFetch(source,pixel+ivec2(x,y),0);
                has_actor = max(has_actor, sample_color.a);
                vec3 c = sample_color.rgb;
                c *= c;
                vec3 d = abs(c-center)/(.02+max(c,center));
                float w = 1.-ramp.z*smoothstep(.12,.55,max(d.x,max(d.y,d.z)));
                total += w;
                sum += w*c;
            }
        }
        vec3 c = sqrt(sum/total);
        float v = max(c.r,max(c.g,c.b));
        float stepped = mix(v,round(v*ramp.x)/ramp.x,ramp.y);
        cell_color = c*stepped/max(v,1e-5);
    }
    for (int y=0; y<extent.y; y++)
        for (int x=0; x<extent.x; x++) {
            ivec2 at = pixel + ivec2(x,y);
            // Keep the same grid phase, but preserve fine ink and avoid bleeding
            // a bright background into the silhouette or vice versa.
            vec3 c = mix(texelFetch(source,at,0).rgb,cell_color,strength*(1.-.82*has_actor));
            imageStore(scene_color,at,vec4(linear_color(c),1.));
        }
}
