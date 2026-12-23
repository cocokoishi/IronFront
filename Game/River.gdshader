shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled, depth_draw_never;

uniform float zoom=1.;
uniform int style=0;

void fragment(){
    float k=abs(UV.x);
    float close=smoothstep(1.45,5.8,zoom);
    float edge=smoothstep(.48,.93,k);
    vec3 water=mix(vec3(.215,.377,.425),vec3(.103,.223,.268),edge);
    float shine=1.-smoothstep(0.,.23,abs(UV.x+.46));
    ALBEDO=water+vec3(.33,.32,.25)*shine*close;
    float level=smoothstep(1.25+.36*UV.y,3.9+.40*UV.y,zoom);
    if(style==8)level*=.2;
    ALPHA=(.26+.68*level)*(1.-smoothstep(.77,1.,k))*smoothstep(1.05,2.3,zoom);
}
