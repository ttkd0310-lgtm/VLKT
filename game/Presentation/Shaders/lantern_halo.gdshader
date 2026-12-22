shader_type spatial;
render_mode unshaded,blend_add,cull_disabled,depth_draw_never,shadows_disabled;
uniform float lit = 0.0;
void vertex() {
    MODELVIEW_MATRIX = mat4(vec4(1.,0.,0.,0.),vec4(0.,1.,0.,0.),vec4(0.,0.,1.,0.),MODELVIEW_MATRIX[3]);
    MODELVIEW_MATRIX[3].z += .43;
}
void fragment() {
    float r = length(UV-.5)*2.;
    ALBEDO = vec3(1.,.33,.048);
    ALPHA = lit*.36*exp(-5.8*r*r)*(1.-smoothstep(.65,1.,r));
}
