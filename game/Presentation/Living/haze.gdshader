shader_type spatial;
render_mode blend_mix,depth_draw_never,cull_disabled,unshaded,shadows_disabled;
uniform float phase;
uniform float power=1.;
varying float strength;
void vertex(){
    float k=float(INSTANCE_ID);
    float t=TIME+phase;
    float age=fract(k/17.+t*.187);
    vec3 center=MODEL_MATRIX[3].xyz;
    center+=vec3(age*age*2.63+.34*age*sin(1.7*t+age*8.),age*4.55,.31*age*cos(2.*age+t));
    vec3 to_eye=(VIEW_MATRIX*vec4(center,1.)).xyz;
    MODELVIEW_MATRIX=mat4(vec4(1.,0.,0.,0.),vec4(0.,1.,0.,0.),vec4(0.,0.,1.,0.),vec4(to_eye,1.));
    VERTEX.xy*=.57+age*2.3;
    strength=power*smoothstep(0.,.18,age)*(1.-smoothstep(.14,1.,age));
}
void fragment(){
    vec2 d=UV-.5;
    float v=length(d)+.046*sin(20.*d.x+TIME)*sin(14.*d.y+TIME*1.7);
    ALBEDO=vec3(.65,.671,.69);
    ALPHA=.103*strength*(1.-smoothstep(.03,.46,v));
}
