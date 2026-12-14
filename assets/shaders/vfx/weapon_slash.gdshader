shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_always, cull_disabled, shadows_disabled, fog_disabled;

uniform float z_bias = 0.015;
uniform int style = 0;
uniform int depth_pass = 0;
uniform float plane_scale_y = 0.34;
uniform float plane_tilt_deg = 0.0;
uniform float sonic_ring_radius_px = 34.0;
uniform int sonic_ring_count = 2;
uniform float facing = 1.0;
uniform vec2 canvas_size = vec2(512.0, 384.0);
uniform vec2 pivot_px = vec2(256.0, 347.0);
uniform float time_s;
uniform float start_s;
uniform float end_s;
uniform float fade_end_s;
uniform float start_angle_deg;
uniform float end_angle_deg;
uniform vec2 center_offset_px;
uniform float radius_px;
uniform float thickness_px;
uniform float intensity = 1.0;
uniform int pixel_quant_steps = 56;
uniform vec4 core_color : source_color;
uniform vec4 mid_color : source_color;
uniform vec4 edge_color : source_color;

// Each column contains one authored key. Row 0 is (center X/Y, radius, unwrapped angle),
// row 1 is its time fraction. RGBAF retains negative offsets and clockwise angles beyond 360°.
uniform sampler2D trace_keys : filter_nearest, repeat_disable;
uniform int trace_count = 0;
uniform bool impact_flash = false;
uniform float impact_flash_start_s = -1.0;
uniform vec2 impact_flash_point_px;
uniform float impact_flash_duration_s;

void vertex() {
    vec3 up = vec3(0.0, 1.0, 0.0);
    vec3 bx = normalize(cross(up, MAIN_CAM_INV_VIEW_MATRIX[2].xyz));
    vec3 bz = normalize(cross(MAIN_CAM_INV_VIEW_MATRIX[0].xyz, up));
    MODELVIEW_MATRIX = VIEW_MATRIX * mat4(
        vec4(bx * length(MODEL_MATRIX[0].xyz), 0.0),
        vec4(up * length(MODEL_MATRIX[1].xyz), 0.0),
        vec4(bz, 0.0), vec4(MODEL_MATRIX[3].xyz + bz * z_bias, 1.0));
}

vec4 trace_pose(float t) {
    if (trace_count < 2) {
        return vec4(center_offset_px, radius_px, mix(start_angle_deg, end_angle_deg, t));
    }
    int i = 0;
    while (i + 2 < trace_count && texelFetch(trace_keys, ivec2(i + 1, 1), 0).r < t) {
        i++;
    }
    float a = texelFetch(trace_keys, ivec2(i, 1), 0).r;
    float b = texelFetch(trace_keys, ivec2(i + 1, 1), 0).r;
    float u = clamp((t - a) / (b - a), 0.0, 1.0);
    vec4 p0 = texelFetch(trace_keys, ivec2(max(i - 1, 0), 0), 0);
    vec4 p1 = texelFetch(trace_keys, ivec2(i, 0), 0);
    vec4 p2 = texelFetch(trace_keys, ivec2(i + 1, 0), 0);
    vec4 p3 = texelFetch(trace_keys, ivec2(min(i + 2, trace_count - 1), 0), 0);
    return p1 + 0.5 * u * ((p2 - p0) + u * ((2.0*p0 - 5.0*p1 + 4.0*p2 - p3)
        + u * (3.0*(p1 - p2) + p3 - p0)));
}

vec4 ribbon_section(int index, int steps, int tail, int head, float fade) {
    vec4 pose = trace_pose(float(index) / float(steps));
    float theta = radians(pose.w);
    vec2 radial = vec2(cos(theta), sin(theta));
    float along = float(index - tail) / float(head - tail);
    // Both horns meet on the authored outer path. The last 16% draws the inner
    // edge back to the moving blade tip, including between held artwork cels.
    float width = thickness_px * smoothstep(0.0, 0.72, along)
        * (1.0 - smoothstep(0.84, 1.0, along)) * (1.0 - 0.86 * fade);
    if (thickness_px >= 38.0) {
        // Two angular cuts in the inner silhouette leave the continuous cutting edge intact.
        width *= 1.0 - 0.48 * max(1.0 - abs(along - 0.57) / 0.075, 0.0)
                     - 0.28 * max(1.0 - abs(along - 0.78) / 0.050, 0.0);
    }
    vec2 outer = pivot_px + pose.xy + radial * pose.z;
    return round(vec4(outer, outer - radial * width));
}

float cross2(vec2 a, vec2 b) { return a.x*b.y - a.y*b.x; }

// Barycentric interpolation across two closed triangles also covers a folded or tapered quad.
float triangle_band(vec2 p, vec2 a, vec2 b, vec2 c, vec3 bands) {
    float area = cross2(b - a, c - a);
    if (abs(area) < 0.0001) { return 2.0; }
    float v = cross2(p - a, c - a) / area;
    float w = cross2(b - a, p - a) / area;
    vec3 weights = vec3(1.0 - v - w, v, w);
    if (min(min(weights.x, weights.y), weights.z) < -0.00001) { return 2.0; }
    return dot(weights, bands);
}

float slash_band(vec2 p) {
    if (time_s < start_s || time_s >= fade_end_s) { return 2.0; }
    int steps = clamp(pixel_quant_steps, 48, 64);
    float sweep = clamp((time_s - start_s) / max(end_s - start_s, 0.00001), 0.0, 1.0);
    float fade = clamp((time_s - end_s) / max(fade_end_s - end_s, 0.00001), 0.0, 1.0);
    // A trace key marks a new sprite cel. Keep the leading point near the
    // held blade, then sweep through the gap as the next cel arrives.
    if (trace_count > 1 && sweep < 1.0) {
        for (int i = 1; i < trace_count; i++) {
            float b = texelFetch(trace_keys, ivec2(i, 1), 0).r;
            if (sweep <= b) {
                float a = texelFetch(trace_keys, ivec2(i - 1, 1), 0).r;
                float phase = (sweep - a) / max(b - a, 0.00001);
                sweep = mix(a, b, 0.08 * phase + 0.92 * smoothstep(0.84, 1.0, phase));
                break;
            }
        }
    }
    int head = int(round(sweep * float(steps)));
    int tail = int(floor(mix(max(0.0, sweep - 0.84), 1.0, fade) * float(steps)));
    if (head <= tail) { return 2.0; }
    vec4 a = ribbon_section(tail, steps, tail, head, fade);
    float band = 2.0;
    for (int i = tail + 1; i <= head; i++) {
        vec4 b = ribbon_section(i, steps, tail, head, fade);
        vec2 lo = min(min(a.xy, a.zw), min(b.xy, b.zw));
        vec2 hi = max(max(a.xy, a.zw), max(b.xy, b.zw));
        if (all(greaterThanEqual(p, lo)) && all(lessThanEqual(p, hi))) {
            band = min(band, triangle_band(p, a.xy, b.xy, b.zw, vec3(0.0, 0.0, 1.0)));
            band = min(band, triangle_band(p, a.xy, b.zw, a.zw, vec3(0.0, 1.0, 1.0)));
        }
        a = b;
    }
    return band;
}

float flash_band(vec2 pixel) {
    float flash_start = impact_flash_start_s >= 0.0 ? impact_flash_start_s : end_s;
    if (!impact_flash || time_s < flash_start || time_s >= flash_start + impact_flash_duration_s) { return 2.0; }
    float remaining = 1.0 - (time_s - flash_start) / impact_flash_duration_s;
    vec2 p = (pixel - impact_flash_point_px) / max(remaining, 0.001);
    vec2 axis = abs(p);
    vec2 diagonal = abs(vec2(p.x + p.y, p.x - p.y)) * 0.707107;
    float cardinal = min(axis.x / 36.0 + axis.y / 3.5, axis.x / 4.0 + axis.y / 27.0);
    float rays = min(diagonal.x / 21.0 + diagonal.y / 2.3, diagonal.x / 2.3 + diagonal.y / 21.0);
    return min(cardinal, rays);
}

// The local X axis follows the blade (or the major axis of the ring).
vec2 local_axes(vec2 p, float angle_deg) {
    vec2 d = p - (pivot_px + center_offset_px);
    float a = radians(angle_deg);
    vec2 axis = vec2(cos(a), sin(a));
    return vec2(dot(d, axis), cross2(axis, d));
}

float oblique_band(vec2 p, float fade) {
    float u_lin = clamp((time_s - start_s) / max(end_s - start_s, 0.0001), 0.0, 1.0);
    float sweep = clamp(u_lin * (1.85 - 0.85 * u_lin), 0.0, 1.0);
    float head_u = 0.96 * sweep;
    float tail_u = head_u * smoothstep(0.0, 1.0, fade);
    vec2 ellipse = local_axes(p, plane_tilt_deg);
    ellipse.y /= plane_scale_y;
    float rad_dist = radius_px - length(ellipse);
    if (rad_dist < 0.0 || rad_dist > thickness_px || head_u <= tail_u) { return 2.0; }
    float theta = atan(ellipse.y, ellipse.x);
    if ((depth_pass > 0 && sin(theta) <= 0.0) || (depth_pass < 0 && sin(theta) > 0.0)) { return 2.0; }
    // Wrap the directed distance, preserving the long sweep across the atan seam.
    float span = radians(end_angle_deg - start_angle_deg);
    float u = mod((theta - radians(start_angle_deg)) * sign(span), TAU) / max(abs(span), 0.0001);
    if (u < tail_u || u > head_u) { return 2.0; }
    float along = (u - tail_u) / (head_u - tail_u);
    float w_arc = thickness_px * pow(max(sin(PI * along), 0.0), 0.75) * (1.0 - 0.88 * fade);
    return rad_dist <= w_arc ? rad_dist / max(w_arc, 0.001) : 2.0;
}

float sonic_band(float along, float across, float tip_a, float fade, bool heavy) {
    float band = 2.0;
    for (int i = 0; i < sonic_ring_count; i++) {
        float pos = sonic_ring_count == 3 ? (i == 0 ? 0.76 : (i == 1 ? 0.44 : 0.14))
                  : (sonic_ring_count == 4 ? 0.82 - float(i) * 0.23 : 0.72 - float(i) * 0.40);
        float rpos = pos * tip_a - 22.0 * (1.0 - fade);
        float r_scale = 1.0 - 0.14 * float(i);
        float ry = sonic_ring_radius_px * r_scale * (0.68 + 0.56 * (1.0 - fade));
        float rx = ry * 0.28;
        float x_shifted = along - rpos + abs(across / max(ry, 1.0)) * (heavy ? 9.0 : 6.0);
        float dist = abs(length(vec2(x_shifted / rx, across / ry)) - 1.0) * ry;
        band = min(band, dist / ((heavy ? 8.0 : 6.0) * (0.12 + 0.88 * fade)));
    }
    return band;
}

float thrust_band(vec2 p, out float opacity) {
    vec2 blade = local_axes(p, start_angle_deg);
    float along = blade.x;
    float across = abs(blade.y);
    opacity = 1.0;
    if (time_s < end_s) {
        float pre = (time_s - start_s) / max(end_s - start_s, 0.0001);
        if (along >= -48.0 && along <= 78.0 * pre && across <= 4.5) {
            return across <= 2.0 ? 0.0 : 0.5;
        }
        return abs(across - 11.0) <= 1.0 && along >= -58.0 && along <= 52.0 * pre ? 0.5 : 2.0;
    }

    float age = time_s - end_s;
    float dur = max(fade_end_s - end_s, 0.001);
    float p_fade = clamp(age / dur, 0.0, 1.0);
    float fade = clamp(1.0 - max(0.0, age - 0.075) / max(dur - 0.075, 0.001), 0.0, 1.0);
    opacity = fade;
    bool heavy = thickness_px > 28.0;
    float tip_a = radius_px * (0.94 + 0.12 * min(1.0, age / 0.085));
    float back_a = -14.0 - (heavy ? 8.0 : 0.0) + (tip_a + 12.0) * (1.0 - fade);
    float half_w = thickness_px * (0.16 + 0.56 * fade);
    float tip = tip_a + 22.0;
    float band = 2.0;
    if (along >= back_a && along <= tip && along >= back_a + 36.0 * (1.0 - across / half_w)) {
        float width = half_w * pow((tip - along) / max(tip - back_a, 0.001), 0.8);
        band = across / max(width, 0.001);
    }
    if (along >= back_a + 20.0 && along <= tip_a + 18.0 &&
        across <= (heavy ? 3.0 : 2.0) * (0.12 + 0.88 * fade)) { band = 0.0; }
    band = min(band, sonic_band(along, across, tip_a, fade, heavy));
    for (int i = 0; i < (heavy ? 3 : 2); i++) {
        float offset = thickness_px * (i == 0 ? 0.94 : (i == 1 ? 1.45 : 1.85));
        float head = tip_a * (0.68 - float(i) * 0.19 + 0.40 * p_fade);
        float length_px = (112.0 - float(i) * 24.0) * (0.12 + 0.88 * fade);
        if (fade > 0.28 && abs(across - offset) <= 1.0 && along >= head - length_px && along <= head) {
            band = min(band, i == 0 ? 0.0 : 0.5);
        }
    }
    if (impact_flash && age <= impact_flash_duration_s) {
        vec2 axis = vec2(abs(along - tip_a - 8.0), across) / max(1.0 - age / impact_flash_duration_s, 0.001);
        float star = min(axis.x / 42.0 + axis.y / 4.0, axis.x / 4.0 + axis.y / 36.0);
        band = min(band, star);
    }
    return band;
}

void fragment() {
    vec2 p = floor(UV * canvas_size) + vec2(0.5);
    p.x = pivot_px.x + facing * (p.x - pivot_px.x);
    if (style == 0) {
        float flash = flash_band(p);
        float band = min(slash_band(p), flash);
        if (band > 1.0) { discard; }
        vec3 color = band < 0.29 ? core_color.rgb : (band < 0.72 ? mid_color.rgb : edge_color.rgb);
        ALBEDO = color * intensity * (flash < 0.29 ? 1.25 : 1.0);
    } else {
        if (time_s < start_s || time_s >= fade_end_s) { discard; }
        p = floor(p * 0.5) * 2.0 + 1.0;
        float opacity;
        float band;
        if (style == 1) {
            float fade = clamp((time_s - end_s) / max(fade_end_s - end_s, 0.0001), 0.0, 1.0);
            opacity = 1.0 - fade;
            band = oblique_band(p, fade);
            if (depth_pass >= 0) { band = min(band, flash_band(p)); }
        } else {
            band = thrust_band(p, opacity);
        }
        // Thin the silhouette continuously instead of punching a moving checkerboard into it.
        if (band > 1.0 || opacity <= 0.035) { discard; }
        vec3 color = band < 0.34 ? core_color.rgb : (band < 0.72 ? mid_color.rgb : edge_color.rgb);
        ALBEDO = color * intensity * mix(0.34, 1.0, opacity) * (depth_pass < 0 ? 0.62 : 1.0);
    }
}
