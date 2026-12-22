shader_type spatial;
render_mode unshaded;
uniform float lit = 0.0;
void fragment() {
    float h = UV.y;
    float rib = pow(abs(cos(UV.x * 37.6991)), 30.);
    float band = smoothstep(.006,.014,abs(abs(h-.5)-.284));
    float rings = .93 + .07*cos(245.0*h);
    float pattern = (.32 + .68*band)*(1.0-.49*rib)*rings;
    float center = pow(max(0.,sin(h*3.14159)),3.);
    ALBEDO = vec3(.68,.018,.009)*pattern*(.45+.55*max(0.,NORMAL.y))*(1.-lit);
    ALBEDO += lit*pattern*mix(vec3(.79,.028,.006),vec3(2.87,.455,.041),center);

}
