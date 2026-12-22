shader_type spatial;
render_mode cull_disabled,unshaded,depth_draw_never,shadows_disabled;
uniform float age=0.;
void fragment(){
 vec2 d=UV-0.5;
 float r=length(d)+.007*sin(dot(d,vec2(43.,32.))+age*5.);
 float u=r-.43*age;
 float lines=exp(-abs(u)*120.)+.5*exp(-abs(u+.071)*180.);
 ALBEDO=vec3(.68,1.,.97);
 ALPHA=.52*lines*smoothstep(0.,.17,age)*(1.-smoothstep(.45,.99,age));
}
