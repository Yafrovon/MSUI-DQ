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

#include "res://shaders/conjuration_motion.gdshaderinc"
void vertex() {
    art=int(UV2.x+.5);
    phase=UV2.y;
    pos=VERTEX;
    stagger=spell_motion(VERTEX,UV,art,phase,motion,action,progress,clock);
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
    } else if (art==1 || art==3 || art==17) {
        float inner=bell(y*3.);
        vec3 dye=art==3?gold:c;
        col=dye*(.69+1.18*inner)+mix(dye,vec3(1.),.52)*inner*.91;
        a=art!=3?1.-smoothstep(.5,1.,abs(y)):.98;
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
