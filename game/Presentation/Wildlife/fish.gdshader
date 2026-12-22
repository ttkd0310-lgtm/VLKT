shader_type spatial;
render_mode cull_disabled;
uniform float bend;
uniform float turn;
uniform float power;
void vertex(){
 float s=clamp((VERTEX.z+.50)/1.07,0.,1.);
 float ph=bend-5.3*s;
 float ang=cos(ph)*power*s*s;
 VERTEX.x+=sin(ph)*(.014+s*s*.148)*power + turn*s*s*.09;
 VERTEX.y+=cos(ph*.48)*s*.013;
 NORMAL.xz=mat2(vec2(cos(ang),-sin(ang)),vec2(sin(ang),cos(ang)))*NORMAL.xz;
}
void fragment(){
 ALBEDO=COLOR.rgb;
 ROUGHNESS=.42; SPECULAR=.32; EMISSION=COLOR.rgb*.21;
}
