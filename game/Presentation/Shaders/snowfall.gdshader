shader_type spatial;
render_mode unshaded,blend_mix,cull_disabled,depth_draw_never,shadows_disabled;
uniform float width_m;
uniform float strength;
uniform float seconds;
varying float opacity;
float seed(float a) { return fract(sin(a*5.233)*17918.917); }

void vertex() {
    float id = float(INSTANCE_ID);
    float a = seed(id+5.3);
    float b = seed(id+11.7);
    float t = seconds;
    float phase = fract(seed(id+3.17)+t*(.082+.075*a));
    vec3 origin = MODEL_MATRIX[3].xyz;
    vec2 base = vec2(seed(id+1.2),seed(id+8.8));
    vec2 drift = vec2(4.7,1.6)*phase + vec2(.64*sin(t*1.27+b*38.),.57*cos(t*.97+a*60.));
    vec2 xz = (fract(base+(drift-origin.xz)/width_m+.5)-.5)*width_m;
    vec3 pos = vec3(xz.x,14.-18.*phase,xz.y);
    float near_fade = smoothstep(3.8,10.,length(CAMERA_POSITION_WORLD-origin-pos));
    float size = (.035+.075*b)*(.9+.1*cos(t*4.+a*27.));
    VERTEX = pos + (INV_VIEW_MATRIX[0].xyz*VERTEX.x + INV_VIEW_MATRIX[1].xyz*VERTEX.y)*size;
    opacity = strength*(.58+.35*a)*near_fade*smoothstep(.0,.17,phase)*(1.-smoothstep(.8,1.,phase));
}
void fragment() {
    float d = length(UV*2.-1.);
    ALBEDO = vec3(.86,.94,1.);
    ALPHA = opacity*(1.-smoothstep(.15,1.,d));
}
