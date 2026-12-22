shader_type spatial;
render_mode cull_disabled,shadows_disabled,depth_draw_never,unshaded,blend_mix;
instance uniform vec4 tint=vec4(1.);
instance uniform float ring=0.;
void fragment(){
    vec2 p=UV*2.-1.;
    float d=length(p);
    float mask=1.-smoothstep(.13,.97,d);
    if(ring>.5) mask=1.-smoothstep(.025,.12,abs(d-.79));
    else if(ring<-.5) {
        float heel=length((p-vec2(0.,.5))*vec2(1.4,2.95));
        float sole=length((p+vec2(0.,.32))*vec2(1.12,1.58));
        mask=1.-smoothstep(.69,1.,min(heel,sole));
    }
    ALBEDO=tint.rgb;
    ALPHA=tint.a*mask;
}
