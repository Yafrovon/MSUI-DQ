// PRES-05. Linear HDR. Masks use the Workshop's cloud, vein, rune,
// quill and starburst vocabulary, evaluated in moving object coordinates.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_mix;
uniform vec4 tint : source_color;
uniform float clock;
uniform float progress;
uniform float opacity = 1.0;
uniform int action; // 0 windup, 1 release, 2 flying
instance uniform int motion = 0; // 1 fracture, 2 crown, 3 slash, 4 wing, 5 links, 6 lightning
varying flat int art;
varying float phase;
varying float stagger;
varying vec3 pos;

float hash(vec2 p) {
    vec3 q = fract(p.xyx*vec3(.1031,.103,.0973));
    q += dot(q,q.yzx+33.33);
    return fract((q.x+q.y)*q.z);
}
float noise2(vec2 p) {
    vec2 i = floor(p), u=fract(p);
    u=u*u*(3.-2.*u);
    return mix(mix(hash(i),hash(i+vec2(1,0)),u.x),
               mix(hash(i+vec2(0,1)),hash(i+vec2(1)),u.x),u.y);
}
float cloud(vec2 p) {
    return .5*noise2(p)+.27*noise2(p*2.+vec2(-p.y,p.x))
        +.15*noise2(4.*p+vec2(2.*p.y,-2.*p.x))+.08*noise2(11.*p);
}

float bell(float x) {return exp(-x*x);}
void vertex() {
    art=int(UV2.x+.5);
    phase=UV2.y;
    pos=VERTEX;
    float p=progress;
    stagger=1.;
    if (art==10) {
        float seed=hash(vec2(phase,15.));
        float q=fract(clock*(.56+.58*seed)+phase);
        VERTEX.y+=2.73*q+.2*seed;
        VERTEX.xz*=1.+.34*sin(q*4.+seed*5.);
        VERTEX.x+=.16*(UV.y-.5)*sin(seed*17.+clock*3.);
        VERTEX.x+=.14*sin(q*6.+seed*21.);
        stagger=smoothstep(.0,.24,q)*(1.-smoothstep(.54,1.,q));
    } else if (motion==1) {
        float u=max(0.,p-.16*phase);
        VERTEX.xz*=.35+u*(1.3+phase);
        VERTEX.y=VERTEX.y*.23+u*(3.+phase*4.)-6.7*u*u;
        stagger=smoothstep(.0,.09,u);
    } else if (motion==2) {
        float q=action==0?p:1.-p;
        if(action!=0)q*=1.38;
        VERTEX.y*=smoothstep(.0,.65,q-.27*phase);
        VERTEX.xz*=1.+.11*sin(phase*36.)*(1.-q);
        stagger=smoothstep(.0,.25,q-.18*phase);
    } else if (motion==3) {
        float u=clamp((p-phase)*2.3,.0,1.);
        stagger=smoothstep(.0,.28,u)*(1.-smoothstep(.5,1.,u));
        VERTEX.x+=.48*(u-.5);
    } else if(motion==4) {
        float q=action==0?p:1.-p;
        VERTEX.z+=.21*sin(phase*5.+clock*7.)*VERTEX.x;
        VERTEX.y+=.29*VERTEX.x*(q-1.);
        stagger=smoothstep(.0,.47,q-.2*phase);
    } else if(motion==5) {
        VERTEX.y+=.14*sin(phase*6.-clock*7.);
        stagger=action==0?smoothstep(.0,.35,p-.42*(1.-phase)):1.;
    } else if(motion==6) {
        float k=floor(clock*20.);
        VERTEX.xy+=.087*vec2(hash(VERTEX.xy+k),hash(VERTEX.yx-k));
        stagger=.55+.45*hash(vec2(phase,k));
    }
}
void fragment() {
    vec2 p=UV*2.-1.;
    float x=p.x,y=p.y,r=length(p);
    float t=clock;
    float a=1.;
    vec3 c=tint.rgb;
    vec3 hot=mix(c,vec3(1.),.63);
    vec3 gold=vec3(1.,.525,.085);
    vec3 col=c;
    if (art==0 || art==2) {
        vec3 n=normalize(NORMAL);
        float fres=pow(1.-abs(dot(n,normalize(VIEW))),2.);
        vec2 st=pos.xy*3.+pos.zy*1.72;
        float veins=cloud(st+vec2(t*.34,-t*.57));
        float seam=bell((veins-.47)*31.);
        float facet=abs(dot(n,normalize(vec3(.6,.5,1.))));
        float gleam=pow(facet,11.);
        if(art==0) {
            float edge=max(abs(x),abs(y));
            float bevel=bell((edge-.88)*31.);
            float diamond=bell((abs(x)+abs(y)-.81)*19.);
            col=mix(vec3(.012,.004,.014),c*.39,veins*facet)+c*(seam*1.22+fres*.49)
                +hot*gleam*.25+gold*(.42*bevel+.22*diamond);
        } else {
            float ridge=bell(x*15.);
            float stripe=bell((veins-.57)*17.);
            col=c*(.065+.48*facet+veins*.44+.83*seam)+hot*(fres*.37+.61*gleam+ridge*.24)
                +vec3(.03,.09,.18)*stripe;
            a=.95;
        }
    } else if (art==1 || art==3) {
        float inner=bell(y*3.);
        vec3 dye=art==3?gold:c;
        col=dye*(.69+1.18*inner)+mix(dye,vec3(1.),.52)*inner*.91;
        a=art==1?1.-smoothstep(.5,1.,abs(y)):.98;
    } else if (art==4) {
        // Alternating carved strokes and diamonds, bounded by two fine fillets.
        float s=UV.x*32.;
        float u=fract(s)*2.-1.;
        float signum=step(.5,hash(vec2(floor(s),.73)))*2.-1.;
        float stroke=min(abs(abs(u)+.58*abs(y)-.47),abs(u-.32*y*signum));
        float ink=1.-smoothstep(.048,.105,stroke);
        ink*=1.-smoothstep(.55,.81,abs(y));
        ink+=bell((abs(y)-.9)*21.);
        col=c*(.11+ink*1.26)+hot*ink*.42;
        a=.24+ink*.73;
    } else if (art==5) {
        float star=bell(x*22.)*bell(y*2.9)+bell(y*30.)*bell(x*2.);
        float glow=bell(r*2.3);
        col=c*.96+hot*(star*1.32+bell(r*9.)*1.6);
        a=glow*.46+star*.9+bell(r*6.);
    } else if (art==6) {
        float halo=pow(clamp(r,0.,1.),6.);
        float edge=bell((r-.975)*62.);
        col=vec3(.003,.001,.008)+c*(halo*.49+edge*2.71)+hot*.67*edge;
        a=1.-smoothstep(.985,1.,r);
    } else if (art==7) {
        float ang=atan(y,x);
        vec2 d=vec2(cos(ang+r*1.8-t),sin(ang+r*1.8-t));
        float v=cloud(d*6.4+vec2(r*4.-t*1.9,t*.45));
        float fl=cloud(d*16.+r*2.7-t*2.);
        float rays=pow(abs(sin(ang*29.+3.*fl)),4.);
        float corona=bell((r-.64)*mix(4.,16.,v));
        col=c*(.72+2.7*v)+hot*bell((r-.636)*61.);
        a=corona*(.45+fl*.63+rays*.48)*(1.-smoothstep(.8,1.,r));
    } else if (art==8) {
        float shaft=y-.18*(1.-x*x);
        float rib=x-abs(shaft)*.57;
        float grain=cloud(vec2(6.*shaft,47.*rib));
        float width=pow(max(0.,1.-x*x),.55)*(.68+.16*x);
        float edge=width-abs(shaft)-.16*grain;
        float barb=pow(abs(sin(34.*rib+grain)),12.);
        a=smoothstep(.0,.061,edge)*.94;
        float power=.1+grain*.39+.32*barb+.41*bell(edge*18.)+.74*bell(shaft*23.);
        col=mix(gold,c,UV.x)*power*1.38+hot*.24*UV.x;
    } else if (art==9) {
        vec2 q=p*4.7;
        float v=cloud(q);
        float split=abs(cloud(q+v*1.6)-.44);
        float hotLine=bell(split*59.);
        float shock=bell((r-.9)*33.);
        col=c*(hotLine*2.3+shock*1.7)+hot*hotLine*.68;
        a=(.52+hotLine+shock)*smoothstep(.0,.55,v)*(1.-smoothstep(.59,1.,r));
    } else {
        if (art==10) {
            col=c*2.+hot*1.18;
            a=bell(x*1.7)*bell(y*1.54);
        } else if (art==12) {
            float h=motion==4?UV.x:UV.y;
            float side=motion==4?y:x;
            // Advect the fine ridges upward through a slower curl. Erode the
            // sides and bottom before reaching the edge of a standing sheet.
            vec2 q=vec2(side*2.6+phase*37.,h*2.35-t*2.57);
            float flow=cloud(q);
            float v=cloud(q*2.42+vec2(flow*2.91,-t*.63));
            float fleck=cloud(q*4.7+vec2(v*2.3,flow*2.));
            float tongue=abs(side+.54*(flow-.5)+.17*sin(h*9.+phase*75.-3.*t));
            float fuel=.69-.83*h-.67*tongue+.9*(flow-.45)+.57*(v-.52)+.27*(fleck-.45);
            float flame=smoothstep(.04,.79,fuel);
            float ridge=bell((fuel-.14)*21.)*.38+.45*bell((v-.39)*14.);
            col=mix(c*vec3(.85,.28,.13),vec3(1.55,.39,.02),flame)
                +vec3(1.,.68,.09)*(ridge+pow(flame,3.)*.86);
            a=smoothstep(.01,.19,fuel)*smoothstep(.0,.17,h)*(1.-smoothstep(.73,1.,h))
                *(.31+.57*v)*(1.-smoothstep(.53,.96,abs(side)));
        } else if (art==13) {
            float diamond=abs(x)+abs(y);
            float bolt=abs(x-.78*y+(y>0.?.155:-.155));
            float mark=max(bell(bolt*11.)*(1.-smoothstep(.49,.54,abs(y))),
                bell(y*17.)*(1.-smoothstep(.18,.22,abs(x))));
            a=mark+.84*bell((diamond-.71)*29.)+.36*bell((diamond-.84)*46.);
            col=c*1.42+hot*mark*.73;
        } else {
            float dist=(y+.12*sin(11.*UV.x)*(1.-UV.x))/(.25+.55*pow(UV.x,.6));
            float grain=cloud(vec2(6.*x-3.*t,6.*dist+1.7*sin(12.*UV.x)));
            float thread=pow(abs(sin(18.*dist+12.*UV.x+7.*grain)),14.);
            col=c*(.82+grain*.73)+hot*bell(dist*6.)*.68;
            a=bell(dist*1.61)*(1.-smoothstep(.61,1.,abs(x)))*(.27+grain*.89+thread*.65);
        }
    }
    // Leave the camera clear when dodging through an attack.
    ALBEDO=col;
    ALPHA=clamp(a,0.,1.)*stagger*opacity*smoothstep(.48,1.9,length(VERTEX));
}
