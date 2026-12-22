shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
uniform sampler2D tex : source_color,filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D relief : hint_normal,filter_linear_mipmap_anisotropic,repeat_enable;
uniform bool has_relief=false;
uniform float anchor;
uniform float extent;
uniform float breeze=1.0;
uniform float cut=0.4;
uniform float flutter=1.0;
uniform bool soft=false;
uniform vec3 hero=vec3(10000.);
uniform vec4 pulse=vec4(0.);
uniform float age=1.;
void vertex(){
 vec3 wp=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
 float h=clamp((VERTEX.y-anchor)/max(0.005,extent),0.,1.);
 float height=length(MODEL_MATRIX[1].xyz)*extent;
 float t=TIME;
 vec2 dir=normalize(vec2(0.91,0.4+0.21*sin(t*.54)));
 float sweep=dot(wp.xz,vec2(.91,.4))*.38;
 float gust=.68+.24*sin(dot(wp.xz,vec2(.16,.084))-1.45*t)+.08*sin(sweep*1.75-t*2.51);
 float wave=sin(wp.x*.50+wp.z*.26-t*2.22)+.42*sin(wp.z*.34-t*3.11+wp.y*.36);
 float fluttering=sin(wp.z*3.3+wp.x*2.5-t*5.7)*cos(wp.x*1.8-t*2.55);
 float flex=breeze*min(height,12.0)*h*h*gust;
 vec2 sway=dir*(.050*wave+.042)+vec2(.006,.014)*sin(t*2.68-wp.z);
 vec3 d=vec3(sway.x,-.004*abs(wave),sway.y)*flex;
 d+=vec3(.008,.011,.006)*flutter*fluttering*breeze*h*min(5.,height);
 if(soft){
     vec2 gap=wp.xz-hero.xz;
     float bend=(1.-smoothstep(.13,1.13,length(gap)))*(1.-smoothstep(.9,2.,abs(wp.y-hero.y)));
     d.xz+=gap/max(.09,length(gap))*.43*bend*h;
     d.y-=bend*h*.17;
     if(age<1.){
         vec2 v=wp.xz-pulse.xz;
         float ring=1.-smoothstep(.15,1.35,abs(length(v)-age*pulse.w));
         d.xz+=v/max(.1,length(v))*ring*(1.-age)*h*.66;
     }
 }
 VERTEX+=(inverse(mat3(MODEL_MATRIX))*d);
}
void fragment(){
 vec4 c=texture(tex,UV);
 if(c.a<cut)discard;
 ALBEDO=c.rgb;
 ROUGHNESS=.84;
 SPECULAR=.14;
 if(has_relief){vec3 n=texture(relief,UV).rgb;NORMAL_MAP=n;NORMAL_MAP_DEPTH=.9;ROUGHNESS=n.b;}
}
