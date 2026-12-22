shader_type spatial;
render_mode blend_mix,unshaded,cull_disabled,depth_draw_never,shadows_disabled;
uniform float density=.51;
void fragment(){
 float d=length(UV-.5)*2.;
 ALPHA=density*(1.-smoothstep(.12,.99,d));
 ALBEDO=vec3(.008,.014,.006);
}
