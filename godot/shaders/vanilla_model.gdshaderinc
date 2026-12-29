// Borrowed from SuperUI-ARPG: godot/shaders/vanilla_model.gdshaderinc (FPS-LAW PIPE-02).
global uniform float wow_stream_time;
#include "res://shaders/interior_cut.gdshaderinc"
uniform float stream_start = -1.0;
global uniform vec3 wow_ambient;
global uniform vec3 wow_diffuse;
global uniform vec3 wow_sun;
global uniform vec3 wow_fog;
global uniform float wow_fog_start;
global uniform float wow_fog_end;
global uniform float wow_baked; // FPS fork (DEC-109): 1 everywhere but the Scourge city
uniform sampler2D albedo_texture : hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec4 tint = vec4(1.0);
uniform bool use_vertex_color = false;
uniform bool unlit = false;
uniform int wmo_batch=0;
uniform int fog_policy = 0;
uniform bool unfogged=false;
uniform bool modulate2x = false;
uniform float cutoff = 0.5;
// FPS (DEC-047): an unlit M2 batch is a light source in the 2004 art (lamp crystals, candle flames, runes); written above 1.0
// it blooms in the glow pass, so at distance it reads as a light and not as a flat yellow quad. 0 = off.
uniform float emissive_boost = 0.0;
uniform float cut_height = 1000000.0;
uniform bool cut_limited = false;
uniform bool world_object = false;
uniform bool section_bridge = false;
uniform mat4 cut_to_local;
uniform vec3 cut_min;
uniform vec3 cut_max;
varying vec3 world_normal;
varying vec3 world_position;
void vertex() {
    world_normal = normalize(MODEL_NORMAL_MATRIX * NORMAL);
    world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
vec3 linear_from_gamma(vec3 v) { return mix(v / 12.92, pow((v + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), v)); }
void fragment() {
    if (stream_start >= 0.0) {
        float appear = clamp((wow_stream_time-stream_start)/0.4,0.0,1.0);
        float noise = fract(sin(dot(FRAGCOORD.xy,vec2(12.9898,78.233)))*43758.5453);
        if(noise>appear) discard;
    }
    vec3 cut_point=(cut_to_local*vec4(world_position,1.0)).xyz;
    bool inside_cut=!cut_limited||(cut_point.x>=cut_min.x&&cut_point.x<=cut_max.x&&cut_point.z>=cut_min.z&&cut_point.z<=cut_max.z);
    if(wow_cut_style==0 && !wow_cut_bypass && cut_height < 999999.0 && inside_cut && cut_roof(world_position, world_normal)) discard;
    if(wow_cut_style==0 && !wow_cut_bypass && world_object && cut_in_occupied_volume(world_position) && cut_roof(world_position,world_normal)) discard;
    if(!wow_cut_bypass && world_object && !section_bridge && cut_sight(world_position,world_normal)) discard;
    vec4 texel = texture(albedo_texture, UV) * tint;
    if (use_vertex_color && wmo_batch==0) texel *= COLOR;
    vec3 n = normalize(world_normal);
    vec3 light = wow_diffuse * max(dot(n, wow_sun), 0.0) + wow_ambient * mix(0.62, 1.0, n.y * 0.5 + 0.5);
    if(wmo_batch>0){light=wow_ambient+wow_diffuse*max(dot(n,wow_sun),0.0);vec3 baked=COLOR.rgb*2.0*wow_baked;if(wmo_batch==1)light=mix(baked,light,COLOR.a);else if(wmo_batch==2)light=mix(baked,light+baked,COLOR.a);}
    vec3 lit = texel.rgb * (unlit ? vec3(1.0) : light);
    float distance_to_camera = length(world_position - CAMERA_POSITION_WORLD);
    float fog = clamp((distance_to_camera-wow_fog_start)/max(1.0,wow_fog_end-wow_fog_start),0.0,1.0);
    // Blend-neutral fog keeps the black border of lamp/glow quads invisible.
    vec3 fog_target=fog_policy==1?vec3(0.0):fog_policy==2?vec3(1.0):fog_policy==3?vec3(.5):wow_fog;
    lit = mix(lit, fog_target, unfogged?0.0:fog);
    if(modulate2x)lit*=2.0;
    // DEC-067: preserve the casing; emit only from bright source texels.
    ALBEDO = OUTPUT_IS_SRGB ? lit : linear_from_gamma(lit);
    float source_luminance = dot(texel.rgb, vec3(0.2126, 0.7152, 0.0722));
    EMISSION = ALBEDO * emissive_boost * smoothstep(0.7, 0.95, source_luminance);
    if(wow_cut_debug) ALBEDO=world_object&&cut_in_occupied_volume(world_position)?(cut_roof(world_position,world_normal)?vec3(1,0,1):vec3(0,1,0)):vec3(0);
