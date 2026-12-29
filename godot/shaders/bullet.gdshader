// DEC-101 / PRES-05. The Workshop's Slug, Ironbolt, Scattershot and Starforge, drawn for a first-person eye.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_add, shadows_disabled;
uniform int kind; // 0 streak, 1 glow, 2 circle, 3 fire, 4 crescent
uniform vec4 tint : source_color;
uniform float p;      // 0..1 through this piece's life
uniform float clock;
uniform float seed;
uniform float gain = 1.0;
varying vec2 at;
varying float swell;

float hash(vec2 v) { vec3 q=fract(v.xyx*vec3(.1031,.103,.0973)); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float noise2(vec2 v) { vec2 i=floor(v),u=fract(v); u=u*u*(3.-2.*u);
    return mix(mix(hash(i),hash(i+vec2(1,0)),u.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1)),u.x),u.y); }
void vertex() {
    at=UV*2.-1.;
    if (kind==0) {
        // A ribbon that turns about its own flight so it is never seen edge on.
        vec3 axis=normalize(MODEL_MATRIX[2].xyz);
        vec3 on=(MODEL_MATRIX*vec4(0.,0.,VERTEX.z,1.)).xyz;
        vec3 side=normalize(cross(axis,CAMERA_POSITION_WORLD-on)+vec3(1e-5));
        VERTEX=(inverse(MODEL_MATRIX)*vec4(on+side*VERTEX.x*length(MODEL_MATRIX[0].xyz),1.)).xyz;
    } else if (kind==1) {
        vec3 on=MODEL_MATRIX[3].xyz;
        float s=length(MODEL_MATRIX[0].xyz);
        VERTEX=(inverse(MODEL_MATRIX)*vec4(on+(INV_VIEW_MATRIX[0].xyz*VERTEX.x+INV_VIEW_MATRIX[1].xyz*VERTEX.y)*s,1.)).xyz;
    } else if (kind==3) {
        // DEC-102. A fireball has lobes. Push the skin out in clumps and let the hollows burn deeper.
        vec3 q=NORMAL*3.1+vec3(seed,clock*1.9,-seed);
        swell=sin(q.x*1.7+sin(q.y*2.1))*sin(q.y*1.9+q.z)*sin(q.z*2.3+1.3*sin(q.x));
        VERTEX*=1.+.3*swell;
    }
}
void fragment() {
    vec3 c=tint.rgb, hot=mix(c,vec3(1.),.55), col=c;
    float a=0., r=length(at), ang=atan(at.y,at.x);
    if (kind==0) {
        float u=UV.y, v=abs(at.x);                       // u: tail 0, head 1
        float body=pow(max(0.,1.-v),2.2)*pow(u,1.35);
        float core=smoothstep(.42,.0,v)*smoothstep(.45,1.,u);
        float grain=.72+.28*noise2(vec2(at.x*3.+seed*9.,u*13.-clock*21.));
        a=(body*.85*grain+core)*(1.-p);
        col=mix(c,hot,core);
    } else if (kind==1) {
        float star=pow(max(0.,1.-abs(at.x*at.y)*22.),3.)*max(0.,1.-r);
        float halo=pow(max(0.,1.-r),2.6);
        a=(halo+.8*star)*(1.-p);
        col=mix(c,hot,clamp(halo*1.4+star*.4,0.,1.));
    } else if (kind==2) {
        // A thin double ring with rune strokes between, turning as it opens.
        float w=.018+.03*(1.-p);
        float ring=exp(-pow((r-.86)/w,2.))+.7*exp(-pow((r-.62)/(w*.7),2.));
        float cell=ang/6.28318*14.+clock*1.4+seed;
        float id=floor(cell); vec2 g=vec2(fract(cell)-.5,(r-.74)*7.);
        float stroke=smoothstep(.09,.03,abs(g.x+(.35-hash(vec2(id,3.)))*g.y))*step(abs(g.y),.62)*step(.3,hash(vec2(id,seed)));
        stroke+=smoothstep(.12,.04,abs(g.y-(hash(vec2(id,7.))-.5)*.8))*step(abs(g.x),.3)*step(.45,hash(vec2(id,11.)));
        a=(ring+.75*stroke*step(.6,r)*step(r,.9))*(1.-p*p);
        col=mix(c,hot,.35*ring);
    } else if (kind==3) {
        vec3 n=normalize(NORMAL);
        float rim=1.-abs(dot(n,normalize(VIEW)));
        float boil=noise2(UV*vec2(9.,5.)+vec2(clock*1.7,-clock*2.9)+seed)*.6+noise2(UV*vec2(21.,12.)-clock*3.1)*.4;
        float burn=smoothstep(p*1.05-.12,p*1.05+.22,boil);
        a=burn*(1.-.55*rim)*(1.-p*p);
        float fold=smoothstep(-.55,.6,swell);
        a*=.55+.6*fold;
        col=mix(c*vec3(.6,.36,.3),mix(c*.9,hot,smoothstep(.45,.85,boil)*(1.-p)),fold);
    } else {
        // A swept blade edge: bright at the lip, torn behind it, wiping from right to left.
        float along=UV.x, lip=UV.y;
        float front=smoothstep(p*2.1-1.05,p*2.1-.05,along)*smoothstep(p*2.6+.02,p*2.6-.25,along);
        float edge=pow(lip,3.4)+.8*exp(-pow((lip-.94)/.05,2.));
        float torn=.6+.4*noise2(vec2(along*16.+seed*5.,lip*4.-clock*4.));
        a=front*edge*torn*smoothstep(0.,.12,along)*smoothstep(1.,.86,along);
        col=mix(c,hot,smoothstep(.75,1.,lip));
    }
    ALBEDO=col*(.95+.6*gain);
    ALPHA=clamp(a*gain,0.,1.);
}
