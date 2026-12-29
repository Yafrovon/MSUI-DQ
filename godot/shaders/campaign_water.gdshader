shader_type spatial;
// DEC-112. Textured branch of MSUIClient/Shaders/water.frag, adapted for the FPS atlas and Y-up world.
// The BLP frames are linear highlight masks. Applying sRGB decoding to their dark RGB destroys the ripples.
render_mode unshaded, fog_disabled, blend_mix, cull_disabled, depth_draw_never;
global uniform vec3 wow_ambient;
global uniform vec3 wow_diffuse;
global uniform vec3 wow_sun;
global uniform vec3 wow_fog;
global uniform float wow_fog_start;
global uniform float wow_fog_end;
uniform sampler2DArray water_frames : filter_linear_mipmap, repeat_enable;
uniform sampler2D wake_mask : filter_linear, repeat_disable;
uniform sampler2D ring_mask : filter_linear, repeat_disable;
uniform int frames = 30;
uniform int kind = 0;
uniform vec3 near_color = vec3(0.1, 0.26, 0.26);
uniform vec3 far_color = vec3(0.05, 0.15, 0.16);
uniform int foam_count = 0;
uniform vec4 foam_pose[24];
uniform vec4 foam_shape[24];
varying vec3 world;
varying float water_depth;
void vertex() {
    world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    water_depth = UV2.x;
}
vec3 foam(vec3 p) {
    vec3 sum = vec3(0.0);
    for (int i = 0; i < foam_count; i++) {
        vec4 a = foam_pose[i];
        vec4 b = foam_shape[i];
        vec2 d = p.xz - a.xy;
        if (abs(p.y - b.w) > 0.5 || max(abs(d.x), abs(d.y)) > b.x * 1.415) continue;
        vec2 uv = vec2(-a.z * d.x + a.w * d.y, -a.w * d.x - a.z * d.y) / (2.0 * b.x) + 0.5;
        if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) continue;
        vec4 mask = b.z > 0.5 ? texture(ring_mask, uv) : texture(wake_mask, uv);
        sum += mask.rgb * mask.a * b.y * 0.9;
    }
    return sum;
}
void fragment() {
    float frame = mod(floor(TIME * 12.0), float(frames));
    vec3 highlight = texture(water_frames, vec3(-world.zx * 0.16, frame)).rgb * 4.0;
    float depth = 1.0 - exp(-max(water_depth, 0.0) * 0.12);
    vec3 col = mix(near_color, far_color, depth) + highlight;
    col *= mix(1.0, 0.78, depth);
    col *= 0.90 + wow_ambient * 0.60 + wow_diffuse * max(wow_sun.y, 0.0) * 0.30;
    vec3 eye = CAMERA_POSITION_WORLD - world;
    if (foam_count > 0 && dot(eye, eye) < 1600.0) col += foam(world);
    float sheen = pow(1.0 - clamp(normalize(eye).y, 0.0, 1.0), 5.0);
    col = mix(col, wow_fog, sheen * 0.14);
    float fog = clamp((length(eye) - wow_fog_start) / max(1.0, wow_fog_end - wow_fog_start), 0.0, 1.0);
    // The reference adds the 8-bit highlight to the DBC colour in display space.
    // Forward+ expects a linear ALBEDO. Convert once, after adding the small masks.
    vec3 linear_col = mix(col / 12.92, pow((col + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), col));
    ALBEDO = mix(linear_col, wow_fog, fog);
    ALPHA = mix(kind == 1 ? 0.75 : 0.50, 1.0, depth) * mix(0.85, 1.0, smoothstep(0.0, 1.2, water_depth));
}
