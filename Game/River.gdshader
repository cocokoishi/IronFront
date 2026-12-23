shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled, depth_draw_never;

uniform float zoom=1.;
uniform int style=0;

void fragment(){
    float k=abs(UV.x);
    float close=smoothstep(1.45,5.8,zoom);
    float edge=smoothstep(.43,.91,k);
    float trunk=1.-smoothstep(1.,5.,UV.y);
    vec3 water=mix(vec3(.235,.399,.448),vec3(.126,.223,.248),edge);
    float shine=1.-smoothstep(.0,.21,abs(UV.x+.52));
    ALBEDO=water+vec3(.24,.23,.184)*shine*close;
    float level=smoothstep(.91+.33*UV.y,3.3+.44*UV.y,zoom);
    if(style==8)level*=.2;
    ALPHA=(.32+.58*level+.082*trunk)*(1.-smoothstep(.69,1.,k))*smoothstep(.9,2.26,zoom);
}
