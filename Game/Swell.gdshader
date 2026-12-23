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
// Keep the moving sheet just seaward of the smooth shoreline on the
// political terrain. A nearest-texel mask would reintroduce square steps.
float clearance(ivec2 cell){
    vec4 sample_at=texelFetch(coast,clamp(cell,ivec2(0),ivec2(8191,4607)),0);
    float distance_at=clamp(abs(255.*sample_at.b-128.)/16.,.075,2.);
    return max(sample_at.r,sample_at.g)>.001?-distance_at:distance_at;
}
void fragment(){
    float waterline=clearance(ivec2(floor(chart)));
    if(abs(waterline)<1.62){
        ivec2 p=ivec2(floor(chart-.5));
        vec2 f=fract(chart-.5);
        float a=mix(clearance(p),clearance(p+ivec2(1,0)),f.x);
        float b=mix(clearance(p+ivec2(0,1)),clearance(p+ivec2(1,1)),f.x);
        waterline=mix(a,b,f.y);
    }
    if(waterline<.18)discard;
    vec2 u=chart*.0142;
    vec2 bend=texture(wave_slope,u+phase*vec2(.012,.032)).rg-.5;
    vec2 fine=texture(wave_slope,vec2(u.y-u.x,u.y+u.x)*1.9+phase*vec2(.053,-.049)).rg-.5;
    vec2 detail=texture(wave_slope,u*6.33+phase*vec2(.088,.06)).rg-.5;
    vec2 s=tilt+bend*.62+fine*.34+detail*.24;
    float deep=clamp(.49+s.y*1.2-s.x*.39,0.,1.);
    vec3 water=mix(vec3(.024,.076,.185),vec3(.112,.227,.455),deep);
    vec2 lobe=s-vec2(-.075,.29);
    float light=dot(lobe,lobe);
    float glitter=.22*max(0.,1.-light*21.)+.48*max(0.,1.-light*195.);
    float spray=smoothstep(.295,.47,s.y);
    float shallows=1.-smoothstep(.26,1.85,waterline);
    water=mix(water,vec3(.033,.093,.245),shallows*.57);
    float shore_foam=(1.-smoothstep(.21,.59,waterline))*(.11+.12*deep);
    ALBEDO=water+vec3(.78,.89,.92)*(glitter*.59+spray*.23+shore_foam*.75);
}
