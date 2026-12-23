shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled, world_vertex_coords;

uniform sampler2D coast : filter_nearest, repeat_disable;
uniform sampler2D wave_slope : filter_linear_mipmap, repeat_enable;
uniform float phase;
varying vec2 chart;
varying vec2 tilt;

void vertex(){
    chart=VERTEX.xz;
    vec2 a=vec2(.19,.28),b=vec2(-.39,.24),c=vec2(.038,-.094);
    vec3 p=vec3(dot(chart,a)-phase*1.56,dot(chart,b)-phase*2.1,dot(chart,c)+phase*.81);
    vec3 d=cos(p)*vec3(.115,.072,.156);
    VERTEX.y+=dot(sin(p),vec3(.115,.072,.156));
    tilt=d.x*a+d.y*b+d.z*c;
}
void fragment(){
    vec2 land=texelFetch(coast,ivec2(clamp(chart,vec2(0.),vec2(8191.,4607.))),0).rg;
    if(max(land.x,land.y)>.001)discard;
    vec2 u=chart*.0142;
    vec2 bend=texture(wave_slope,u+phase*vec2(.012,.032)).rg-.5;
    vec2 fine=texture(wave_slope,vec2(u.y-u.x,u.y+u.x)*1.9+phase*vec2(.053,-.049)).rg-.5;
    vec2 detail=texture(wave_slope,u*6.33+phase*vec2(.088,.06)).rg-.5;
    vec2 s=tilt+bend*.62+fine*.34+detail*.24;
    float deep=clamp(.49+s.y*1.2-s.x*.39,0.,1.);
    vec3 water=mix(vec3(.052,.151,.225),vec3(.183,.367,.427),deep);
    vec2 lobe=s-vec2(-.075,.29);
    float light=dot(lobe,lobe);
    float glitter=.22*max(0.,1.-light*21.)+.48*max(0.,1.-light*195.);
    float spray=smoothstep(.295,.47,s.y);
    ALBEDO=water+vec3(.78,.89,.92)*(glitter+spray*.37);
}
