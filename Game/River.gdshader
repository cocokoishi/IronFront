shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled, depth_draw_never;

const float chart_width=1600.;
uniform float zoom=1.;
uniform int style=0;
uniform sampler2DArray frontier_distance : filter_linear, repeat_disable;
varying float ink_radius;
varying float presence;
varying float main_channel;
varying vec2 chart;

void vertex(){
    float family=round(UV2.y);
    main_channel=family<1.5?1.:0.;
    float approach=smoothstep(.32,2.65,zoom);
    float minimum=family<1.5?1.01+.35*approach:family<2.5?.99:family<3.5?.76:.59;
    if(family<1.5)presence=.59+.40*smoothstep(.27,1.36,zoom);
    else if(family<2.5)presence=.94*smoothstep(.57,1.86,zoom);
    else if(family<3.5)presence=.90*smoothstep(2.35,4.53,zoom);
    else presence=.85*smoothstep(4.60,7.59,zoom);

    // Preserve a cartographic hairline when zoomed out. Towards ground
    // level the actual relative stroke weights dominate width instead.
    float radius=length(vec2(UV.y*zoom,minimum));
    // Leave at least half a raster pixel outside each ink edge, even
    // in the small viewport used during a software camera gesture.
    float outer=radius+max(.75,.5*chart_width/VIEWPORT_SIZE.x);
    ink_radius=radius/outer;
    VERTEX+=NORMAL*(UV2.x*(outer/zoom-abs(UV.x)));
    UV.x=sign(UV.x);
    chart=VERTEX.xz;
    // Vertices of a reach share its fade. Skip rasterizing hidden forks.
    if(presence==0.)VERTEX=vec3(0.);
}

void fragment(){
    float k=abs(UV.x);
    float aa=clamp(.57*fwidth(UV.x),.048,.63);
    float coverage=1.-smoothstep(ink_radius-aa,ink_radius+aa,k);
    float unresolved=0.;
    if(chart_width>1.5*VIEWPORT_SIZE.x){
        // Integrate a narrow channel over a pixel along the projected
        // normal. This keeps its contrast as it crosses the pixel grid.
        float pixel=max(.0001,length(vec2(dFdx(UV.x),dFdy(UV.x))));
        float radius=ink_radius/pixel;
        unresolved=1.-smoothstep(.50,1.03,radius);
        float footprint=clamp(min(2.*radius,.5+radius-k/pixel),0.,1.);
        coverage=mix(coverage,footprint,unresolved);
    }
    float near_view=smoothstep(2.6,9.4,zoom);
    float r=k/ink_radius;
    vec3 water=mix(vec3(.151,.447,.681),vec3(.252,.593,.807),main_channel);
    water=mix(water,vec3(.125,.391,.523),near_view*.81);
    vec3 bank=vec3(.023,.109,.194);
    // The integrated bank and glint profiles average .265 and .165.
    // When the banks cannot be distinguished, use those means so tiny
    // pans don't alternate between a dark bank and a bright reflection.
    float edges=mix(smoothstep(.49,.98,r),.265,unresolved);
    water=mix(water,bank,edges*(.72+.21*near_view));
    float reflected=1.-smoothstep(.04,.29,abs(UV.x/ink_radius+.42));
    water+=vec3(.269,.236,.154)*mix(reflected,.165,unresolved)*near_view;

    float opacity=presence*coverage;
    if(style==0){
        // Reuse the terrain's distance field. A river along a political
        // frontier must leave the underlying dark national casing readable.
        vec2 tile=floor(chart/512.);
        vec2 sample_uv=(mod(chart,512.)+vec2(1.))/514.;
        float edge=textureLod(frontier_distance,vec3(sample_uv,tile.x+16.*tile.y),0.).r*15.9375;
        opacity*=.58+.42*smoothstep(.51,3.6,edge*zoom);
    }else if(style==8)opacity*=.26;
    else if(style!=1 && style!=5)opacity*=.79;
    ALBEDO=water;
    ALPHA=opacity;
}
