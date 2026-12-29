// DEC-102 / PRES-05. The solid half of a spell: stone, crystal, metal, tooth and raised rune. It writes depth, so a
// near edge hides a far one, and it is lit by a key above the eye, by the spell's own heart and by its rim.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_opaque;
uniform vec4 tint : source_color;
uniform float clock;
uniform float progress;
uniform float opacity = 1.0;
uniform float near_fade = 1.0; // a boss's spell thins out against the eye, the player's own does not
uniform float heat = 1.0;
uniform int action;
instance uniform int motion = 0;
varying flat int art;
varying float phase;
varying float stagger;
varying vec3 pos;
varying vec3 heart;
#include "res://shaders/conjuration_motion.gdshaderinc"

void vertex() {
    art=int(UV2.x+.5);
    phase=UV2.y;
    pos=VERTEX;
    stagger=spell_motion(VERTEX,UV,art,phase,motion,action,progress,clock);
    heart=(MODELVIEW_MATRIX*vec4(0.,0.,0.,1.)).xyz;
}
void fragment() {
    vec3 v=normalize(VIEW), n=normalize(NORMAL);
    if (dot(n,v)<-.12) n=-n;
    vec3 c=tint.rgb, hot=mix(c,vec3(1.),.6), gold=vec3(1.,.56,.16);
    vec3 key=normalize(vec3(-.5,.78,.42));
    float lit=max(dot(n,key),0.), sky=.5+.5*n.y;
    float shine=max(dot(n,normalize(key+v)),0.);
    float rim=pow(1.-clamp(dot(n,v),0.,1.),3.);
    vec3 inward=heart-VERTEX;
    float core=max(dot(n,normalize(inward+vec3(0.,0.,.001))),0.)/(1.+dot(inward,inward)*1.6);
    vec2 st=pos.xy*2.6+pos.zy*1.9;
    vec3 col;
    if (art==0) {                                   // stone and iron: dark, chipped, veined with the spell
        float rough=cloud(st*3.1), vein=bell((cloud(st+vec2(clock*.21,-clock*.33))-.47)*30.);
        vec3 body=mix(vec3(.052,.045,.056),vec3(.17,.145,.15),rough);
        col=body*(.3+1.9*lit+.35*sky)+vec3(.8,.85,1.)*pow(shine,26.)*.34*rough
            +c*(vein*1.15+core*1.1+rim*.55);
    } else if (art==2) {                            // crystal: light moves inside it as the eye moves
        vec3 slip=refract(-v,n,.72);
        float deep=cloud(st*1.4+slip.xy*1.7+vec2(clock*.17,-clock*.25));
        float flaw=bell((cloud(st*2.2+slip.yx*2.4)-.5)*17.);
        col=c*(.05+.4*lit+.62*deep*deep+.9*core)+hot*(flaw*.4+rim*.95)+vec3(1.)*pow(shine,70.)*1.5
            +hot*pow(max(dot(n,normalize(vec3(.6,-.35,.7))),0.),18.)*.35;
    } else if (art==1) {                            // the bright metal of an edge or a hoop
        col=c*(.16+.95*lit+.22*sky+.8*core)+hot*(rim*.6+pow(shine,34.)*1.25);
    } else if (art==3) {
        float brush=.85+.3*noise2(st*vec2(5.,31.));
        col=gold*vec3(.62,.5,.4)*(.14+1.2*lit*brush+.25*sky)+vec3(1.,.86,.55)*pow(shine,30.)*1.35+c*(rim*.42+core*.7);
    } else if (art==14) {                           // tooth: UV.y runs from the gum to the point
        float up=UV.y, groove=.5+.5*cos(UV.x*37.7), grain=cloud(vec2(UV.x*9.,up*3.+phase*7.));
        vec3 bone=mix(vec3(.36,.17,.09),vec3(.93,.86,.68),smoothstep(.0,.34,up+.2*(grain-.5)));
        bone=mix(bone,mix(vec3(1.),c,.45),smoothstep(.55,1.,up)*.55);
        float under=smoothstep(.0,.22,up);         // the gum shades its own root
        col=bone*(.1+1.05*lit+.2*sky)*(.78+.22*groove)*(.35+.65*under)
            +vec3(1.,.97,.9)*pow(shine,46.)*1.1+c*(rim*.75+core*.45+.4*pow(up,6.));
    } else if (art==15) {                           // raised rune, burning on top and dark down its sides
        float face=smoothstep(.55,.9,abs(dot(normalize(cross(dFdx(pos),dFdy(pos))),vec3(0.,0.,1.))));
        col=mix(c*(.24+.5*lit),hot*1.75,face)+hot*rim*.3;
    } else {                                        // 16: the void of an eclipse
        float swirl=cloud(st*1.2+vec2(-clock*.12,clock*.2));
        col=vec3(.004,.002,.01)+c*(.05*swirl+pow(rim,1.4)*2.2)+hot*pow(rim,3.5)*1.6+vec3(1.)*pow(shine,90.)*.5;
    }
    // Solids cannot fade. They burn away in grains, with a bright edge.
    float whole=stagger*opacity*mix(1.,smoothstep(.48,1.9,length(VERTEX)),near_fade);
    float grit=.04+.92*clamp(cloud(st*2.3+pos.xz*1.7)*1.5-.25,0.,1.);
    if (whole<grit) discard;
    col=mix(col,mix(c,hot,.35)*1.5,(1.-smoothstep(.0,.11,whole-grit))*step(whole,.985));
    ALBEDO=col*heat;
}
