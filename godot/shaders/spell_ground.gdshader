// PRES-05. Soft broken filaments within the authoritative hit radius.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled;
uniform vec4 tint : source_color;
uniform float age;
uniform float seconds;
uniform bool gathering;
uniform bool frost;
uniform bool shadow;

float hash(vec2 p) {
    vec3 a = fract(p.xyx*vec3(.1031,.1030,.0973));
    a += dot(a,a.yzx+33.33);
    return fract((a.x+a.y)*a.z);
}
float noise2(vec2 p) {
    vec2 cell = floor(p);
    vec2 u = fract(p);
    u = u*u*(3.-2.*u);
    return mix(mix(hash(cell),hash(cell+vec2(1,0)),u.x),
               mix(hash(cell+vec2(0,1)),hash(cell+vec2(1,1)),u.x),u.y);
}
void fragment() {
    vec2 p = UV*2.-1.;
    float r = length(p);
    if (r > 1.) discard;
    float t = age;
    float life = clamp(t/max(seconds,.001),0.,1.);
    float a = (shadow ? t*1.5 : .35*t) * (1.2-r);
    vec2 curl = mat2(vec2(cos(a),sin(a)),vec2(-sin(a),cos(a))) * p;
    vec2 domain = (frost ? p : curl)*(5.+cos(t*1.4)*.44);
    float n = noise2(domain);
    float fine = noise2(domain*3.1+n*2.9-vec2(0.,t*.94));
    float filament = abs(.67*n+.33*fine-.53);
    float line = 1.-smoothstep(.006,.077,filament);
    float angle = atan(p.y,p.x);
    float spokes = abs(sin(angle*6.+sin(angle*18.)*.12));
    if (frost) line = max(line*.54,1.-smoothstep(.0,.064,spokes));
    float rim = 1.-smoothstep(.003,.038,abs(r-.969));
    float flare = gathering ? 1.-smoothstep(.008,.1,abs(r-(1.-life))) : 0.;
    float heat = gathering ? life*life : .7+.25*sin(t*6.+n*4.);
    float energy = line*heat*(gathering ? .5 : .84) + rim*.94 + flare*.76;
    float grain = .18+.82*smoothstep(.02,.78,fine);
    ALBEDO = tint.rgb*(.45+2.3*energy)+vec3(.86,.73,.53)*pow(line,5.)*.32;
    ALPHA = (.12+energy)*grain*(1.-smoothstep(.983,1.,r));
    if (!gathering) ALPHA *= 1.-smoothstep(.89,1.,life);
}
