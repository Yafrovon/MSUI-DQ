// DEC-102. Shared by the glow and the solid half of a spell, so the two halves of one piece can never drift apart.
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
float spell_motion(inout vec3 spot, vec2 uv, int a_art, float p_phase, int m_motion, int a_action, float p_progress, float c_clock) {
    float s_stagger;
    float p=p_progress;
    s_stagger=1.;
    if (a_art==10) {
        float seed=hash(vec2(p_phase,15.));
        float q=fract(c_clock*(.56+.58*seed)+p_phase);
        spot.y+=2.73*q+.2*seed;
        spot.xz*=1.+.34*sin(q*4.+seed*5.);
        spot.x+=.16*(uv.y-.5)*sin(seed*17.+c_clock*3.);
        spot.x+=.14*sin(q*6.+seed*21.);
        s_stagger=smoothstep(.0,.24,q)*(1.-smoothstep(.54,1.,q));
    } else if (m_motion==1) {
        float u=max(0.,p-.16*p_phase);
        spot.xz*=.35+u*(1.3+p_phase);
        spot.y=spot.y*.23+u*(3.+p_phase*4.)-6.7*u*u;
        s_stagger=smoothstep(.0,.09,u);
    } else if (m_motion==2) {
        float q=a_action==0?p:1.-p;
        if(a_action!=0)q*=1.38;
        spot.y*=smoothstep(.0,.65,q-.27*p_phase);
        spot.xz*=1.+.11*sin(p_phase*36.)*(1.-q);
        s_stagger=smoothstep(.0,.25,q-.18*p_phase);
    } else if (m_motion==3) {
        float u=clamp((p-p_phase)*2.3,.0,1.);
        s_stagger=smoothstep(.0,.28,u)*(1.-smoothstep(.5,1.,u));
        spot.x+=.48*(u-.5);
    } else if(m_motion==4) {
        float q=a_action==0?p:1.-p;
        spot.z+=.21*sin(p_phase*5.+c_clock*7.)*spot.x;
        spot.y+=.29*spot.x*(q-1.);
        s_stagger=smoothstep(.0,.47,q-.2*p_phase);
    } else if(m_motion==5) {
        spot.y+=.14*sin(p_phase*6.-c_clock*7.);
        s_stagger=a_action==0?smoothstep(.0,.35,p-.42*(1.-p_phase)):1.;
    } else if(m_motion==6) {
        float k=floor(c_clock*20.);
        spot.xy+=.087*vec2(hash(spot.xy+k),hash(spot.yx-k));
        s_stagger=.55+.45*hash(vec2(p_phase,k));
    }
    return s_stagger;
}
