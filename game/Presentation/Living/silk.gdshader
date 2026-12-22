shader_type spatial;
render_mode cull_disabled;
uniform vec3 dye:source_color=vec3(.78,.12,.09);
uniform bool curtain=false;
uniform float phase;
void vertex(){
    float w=curtain?UV.y:UV.x;
    float t=TIME+phase;
    float billow=sin(w*7.-t*3.+UV.y*1.25)+.33*sin(w*15.-t*4.);
    VERTEX.z+=w*(.14*billow+.16+.07*sin(2.*t));
    if(curtain) {
        VERTEX.z+=sin(31.416*UV.x)*.043;
        VERTEX.x+=w*w*.105*sin(t*2.);
    }else{
        VERTEX.y+=w*(.082*cos(6.*w-2.6*t)-.13*w);
        VERTEX.x-=.055*w*billow*billow;
    }
}
void fragment(){
    vec2 q=UV;
    if(!curtain && q.x>.91+.09*abs(2.*q.y-1.)) discard;
    if(curtain && q.y>.88 && abs(q.x-.5)<.22*(q.y-.88))discard;
    float edge=min(min(q.x,1.-q.x),min(q.y,1.-q.y));
    float seam=1.-smoothstep(.006,.013,abs(edge-.064));
    float trim=1.-smoothstep(.01,.022,edge);
    vec2 p=(q-.5)*vec2(curtain?.76:1.42,1.);
    float ring=abs(length(p)-.24);
    float sigil=min(abs(abs(p.x)+abs(p.y)-.18),abs(length(p)-.065));
    float gold=max(seam,max(trim,1.-smoothstep(.009,.018,min(ring,sigil))));
    float fold=.82+.18*sin((curtain?q.x*31.416:q.x*9.-TIME*3.));
    ALBEDO=mix(dye,vec3(.92,.55,.135),gold)*fold;
    ROUGHNESS=.83;
    BACKLIGHT=ALBEDO*.22;
}
