// PRES-05 / DEC-095. A source creature worn as an apparition: its own skin and clips, lit from within,
// written in and burnt away by the same erosion the Workshop uses for its conjured bodies.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_always, cull_back;
uniform vec4 tint : source_color;
uniform sampler2D skin : source_color, hint_default_white, repeat_enable;
uniform float form = 1.0; // 0 nothing, 1 whole
uniform float clock;
uniform float stream = 0.0; // how far the hide smears back along a run
varying vec3 pos;

float hash(vec3 p) {
    p = fract(p*vec3(.1031,.1030,.0973));
    p += dot(p,p.yzx+33.33);
    return fract((p.x+p.y)*p.z);
}
float noise3(vec3 p) {
    vec3 i = floor(p), u = fract(p);
    u = u*u*(3.-2.*u);
    return mix(mix(mix(hash(i),hash(i+vec3(1,0,0)),u.x),mix(hash(i+vec3(0,1,0)),hash(i+vec3(1,1,0)),u.x),u.y),
        mix(mix(hash(i+vec3(0,0,1)),hash(i+vec3(1,0,1)),u.x),mix(hash(i+vec3(0,1,1)),hash(i+vec3(1,1,1)),u.x),u.y),u.z);
}
void vertex() {
    pos = VERTEX;
    // Source models face +X, so the hide always tears backwards.
    float tear = noise3(vec3(VERTEX.x*2.+clock*7.,VERTEX.yz*4.3));
    VERTEX.x -= stream*tear*tear*(.35+max(0.,VERTEX.y));
    VERTEX.y += stream*.16*tear*tear;
}
void fragment() {
    float n = .64*noise3(pos*4.1+vec3(clock*1.4,-clock*.8,0.))+.36*noise3(pos*11.3-vec3(clock*2.1,0.,clock));
    float left = form*1.24-.1-n;
    if (left < 0.) discard;
    float burn = 1.-smoothstep(.0,.15,left);
    float lum = dot(texture(skin,UV).rgb,vec3(.3,.59,.11));
    float fres = pow(1.-clamp(dot(normalize(NORMAL),normalize(VIEW)),0.,1.),2.1);
    float vein = exp(-pow((n-.5)*19.,2.));
    vec3 hot = mix(tint.rgb,vec3(1.,.93,.8),.6);
    ALBEDO = tint.rgb*(.07+.95*lum+1.75*fres+.8*vein)+hot*(burn*2.2+fres*fres*.7);
    ALPHA = clamp(.44+.5*lum+.62*fres+burn,0.,1.)*smoothstep(.4,1.5,length(VERTEX));
}
