shader_type spatial;
render_mode cull_disabled;
uniform float current;
uniform float wind;
void vertex(){
 float p=INSTANCE_CUSTOM.x;
 float seed=INSTANCE_CUSTOM.z;
 float age=fract(p+current*(.081+.052*seed));
 float a=6.283*age;
 float y=age*age;
 vec3 spin=vec3(cos(a*3.+p*5.),sin(a*3.+p*5.),cos(a*5.));
 vec3 dir=normalize(spin);
 vec3 tangent=normalize(cross(vec3(0.,1.,0.),dir));
 vec3 up=cross(tangent,dir);
 vec2 uv=VERTEX.xz;
 VERTEX=(dir*uv.x+tangent*uv.y)*smoothstep(0.,.055,age)*(1.-smoothstep(.93,1.,age));
 VERTEX+=vec3((sin(a*1.6+seed*13.)*.51+age*2.25)*wind,-age*INSTANCE_CUSTOM.y,sin(a*2.+p*7.)*.47+age*.38*wind);
 NORMAL=up;
}
void fragment(){
 vec2 q=(UV-.5)*2.;
 float u=abs(q.y+.23*sin(q.x*3.1));
 if(u>pow(max(.001,1.-abs(q.x)),.68)*.94)discard;
 ALBEDO=COLOR.rgb*(.9+q.x*.22);
 EMISSION=ALBEDO*.32;
 ROUGHNESS=.9;
}
