// PRES-01. The 1.12 sky: five colour bands of the zone's LightIntBand rows from overhead to the horizon, its cloud colours
// and cloud density. "storm" replaces it for the Scourge attack: low rolling cloud lit from beneath, and lightning inside it.
shader_type sky;
render_mode use_half_res_pass;
uniform vec3 top; uniform vec3 middle; uniform vec3 band1; uniform vec3 band2; uniform vec3 smog; uniform vec3 fog;
uniform vec3 sun_color; uniform vec3 cloud_light; uniform vec3 cloud_dark; uniform vec3 sun_dir;
uniform float cloud_density = 0.5;
uniform float storm = 0.0;
uniform vec3 storm_glow = vec3(0.30, 0.42, 0.16);
uniform vec3 storm_from = vec3(0.0, 0.0, -1.0);
uniform float flash = 0.0;
uniform vec2 flash_at = vec2(0.0);
vec3 linear(vec3 v) { return mix(v / 12.92, pow((v + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), v)); }
uniform sampler2D clouds : repeat_enable, filter_linear_mipmap;
float fbm(vec2 p) { return textureLod(clouds, p * 0.11, 0.0).r * 0.72 + textureLod(clouds, p * 0.37 + 0.31, 0.0).r * 0.28; }
void sky() {
    if (AT_HALF_RES_PASS) {
        vec3 d = EYEDIR; float up = max(d.y, 0.0);
        vec2 plane = d.xz / (up + 0.12);
        if (storm < 0.5) {
            float n = fbm(plane * 1.1 + TIME * 0.006);
            float cover = smoothstep(1.0 - cloud_density * 0.85, 1.05, n + 0.28);
            float lit = smoothstep(0.35, 0.8, fbm(plane * 1.1 + sun_dir.xz * 0.16 + TIME * 0.006));
            COLOR = mix(cloud_dark, cloud_light, 1.0 - lit * 0.6);
            ALPHA = cover * smoothstep(0.02, 0.22, d.y);
        } else {
            // Two decks: a slow ceiling and a torn, faster one under it. Both turn about the thing that called them.
            float r = length(plane); float turn = 0.9 / (0.6 + r) + TIME * 0.012;
            vec2 q = mat2(vec2(cos(turn), sin(turn)), vec2(-sin(turn), cos(turn))) * plane;
            vec2 warp = vec2(fbm(q * 0.7 + TIME * 0.02), fbm(q * 0.7 + 7.3 - TIME * 0.017));
            float high = fbm(q * 0.9 + warp * 1.4);
            float low = fbm(q * 2.3 - warp * 1.1 + TIME * 0.035);
            float body = mix(high, low, 0.45);
            vec3 c = mix(vec3(0.016, 0.020, 0.024), vec3(0.150, 0.165, 0.150), smoothstep(0.30, 0.78, body));
            float side = pow(max(dot(normalize(d + vec3(0, 0.12, 0)), normalize(storm_from)), 0.0), 3.0);
            c += storm_glow * (0.10 + 0.55 * side) * smoothstep(0.62, 0.30, body) * (1.0 - up * 0.55);
            float bolt = exp(-dot(plane - flash_at, plane - flash_at) * 0.7) * flash;
            c += vec3(0.62, 0.74, 0.70) * bolt * smoothstep(0.35, 0.75, low);
            COLOR = c; ALPHA = 1.0;
        }
    } else {
        float h = clamp(EYEDIR.y, 0.0, 1.0);
        vec3 c = mix(smog, band2, smoothstep(0.0, 0.06, h));
        c = mix(c, band1, smoothstep(0.04, 0.18, h));
        c = mix(c, middle, smoothstep(0.14, 0.42, h));
        c = mix(c, top, smoothstep(0.38, 0.95, h));
        float s = max(dot(EYEDIR, normalize(sun_dir)), 0.0);
        c += sun_color * (pow(s, 900.0) * 1.6 + pow(s, 24.0) * 0.16) * (1.0 - storm);
        vec4 cloud = HALF_RES_COLOR;
        c = mix(c, cloud.rgb, cloud.a);
        c = mix(fog, c, smoothstep(-0.02, mix(0.10, 0.16, storm), EYEDIR.y));
        COLOR = linear(c);
    }
}
