shader_type spatial;
render_mode unshaded,blend_mix,cull_disabled,depth_draw_never,shadows_disabled;
uniform float width_m;
uniform float strength;
uniform float seconds;
varying float intensity;
float seed(float n) { return fract(sin(n*7.63)*21891.473); }
void vertex() {
    float id = float(INSTANCE_ID);
    vec2 home = vec2(seed(id+1.5),seed(id+8.25));
    vec3 origin = MODEL_MATRIX[3].xyz;
    float variation = seed(id+46.5);
    float fall = fract(seconds * (1.05 + .37*variation) + seed(id+.36));
    vec2 drift = vec2(3.75,-.84)*fall;
    vec2 offset = fract(home+(drift-origin.xz)/width_m+.5)-.5;
    float y = 15.-fall*19.;
    vec3 tail = vec3(-.123,.62,.029) * (.48+.64*variation);
    vec3 line = vec3(VERTEX.x*.018,0.,0.) + tail*VERTEX.y;
    VERTEX = vec3(offset.x*width_m,y,offset.y*width_m) + line;
    float near_fade = smoothstep(3.5, 11., length(CAMERA_POSITION_WORLD-(origin+VERTEX)));
    intensity = near_fade*strength*(.17+.27*variation)*smoothstep(.0,.16,fall)*(1.-smoothstep(.78,1.,fall));
}
void fragment() {
    float a = max(0.,1.-abs(UV.y*2.-1.));
    ALBEDO = vec3(.62,.79,1.);
    ALPHA = intensity*a*(1.-smoothstep(.12,.5,abs(UV.x-.5)));
}
