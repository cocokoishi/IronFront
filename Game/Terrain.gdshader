shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled, depth_draw_opaque;

uniform sampler2D sea_zones : filter_linear, repeat_disable, hint_default_black;
uniform sampler2D atlas : filter_linear, repeat_disable;
uniform sampler2D frontiers : filter_nearest, repeat_disable;
uniform sampler2D surface_data : filter_linear, repeat_disable;
uniform sampler2D ink : filter_nearest, repeat_disable;
uniform float magnification = 1.0;
uniform float selected = -1.0;
uniform float season = 0.0;
uniform int map_style = 0;
uniform vec2 map_size = vec2(8192.0,4608.0);

vec4 plane(float area,int page) {
    int cell=int(area);
    return texelFetch(ink,ivec2(cell%1024,cell/1024+page*32),0);
}
vec4 lookup(float area) { return plane(area,0); }
float speckle(vec2 p) {
    vec3 a = fract(vec3(p.xyx) * vec3(.1031,.1030,.0973));
    a += dot(a,a.yzx + 33.33);
    return fract((a.x+a.y)*a.z);
}

void fragment(){
    vec2 pixel=UV*map_size;
    ivec2 at=clamp(ivec2(pixel),ivec2(0),ivec2(map_size)-1);
    vec4 region=round(texelFetch(atlas,at,0)*255.);
    float id=region.x+region.y*256.;
    vec2 local=texture(surface_data,UV).rg;
    float noise=speckle(floor(pixel*1.65))-.5;
    // Two edges per pixel. Correct sign flips on the medial axis of a
    // district using the unfiltered distance at its nearest cell center.
    vec2 contour=texture(atlas,UV).ba*255.;
    float center_d=abs(region.b-128.)/16.;
    vec2 d=vec2(abs(contour.x-128.)/16.,contour.y/32.);
    if(center_d>.72 && d.x<center_d-.71)d.x=center_d;
    float zoom=clamp(magnification,.38,3.45);
    float fine=smoothstep(.4,1.6,magnification);
    vec3 result;
    if(id<.5){
        float depth=clamp((local.r-.34)*1.42,.0,1.);
        float shelf=local.g*local.g;
        vec3 sea=mix(vec3(.054,.134,.282),vec3(.086,.219,.431),depth);
        result=sea*(1.-.21*shelf-.24*shelf*shelf);
        result+=noise*.009;
        vec2 zone_tex=texture(sea_zones,UV).rg;
        float edge=zone_tex.g*12.;
        float border=1.-smoothstep(.05,1.30,edge*min(zoom,1.8));
        if(map_style==8) {
            ivec2 cell=clamp(ivec2(UV*vec2(4096.,2304.)),ivec2(0),ivec2(4095,2303));
            float zone=round(texelFetch(sea_zones,cell,0).r*255.0);
            result=mix(result,lookup(32640.+zone).rgb,.72)+shelf*.048;
            result=mix(result,vec3(.82,.85,.8),border*.46);
        }else{
            result*=1.-.33*border;
        }
        float shore=1.-smoothstep(.0,1.6,d.x*zoom);
        result=mix(result,vec3(.034,.045,.103),shore);
    }else{
        vec4 paint=lookup(id);
        vec4 detail=plane(id,1);
        float shade=(local.r-.502)*1.27+(COLOR.r-.5)*.5;
        float aridity=local.g;
        float cold=smoothstep(43.,68.,abs(84.-pixel.y/32.))*.20+smoothstep(.3,.97,COLOR.g)*.38;
        float closeup=smoothstep(2.,6.5,magnification);
        if(map_style==1){
            vec3 land=mix(vec3(.265,.357,.264),vec3(.553,.554,.37),smoothstep(.05,.68,aridity));
            land=mix(land,vec3(.745,.594,.39),smoothstep(.61,.99,aridity));
            land=mix(land,vec3(.60,.55,.48),smoothstep(.16,.53,COLOR.g));
            land=mix(land,vec3(.90,.89,.82),smoothstep(.52,.91,COLOR.g));
            result=mix(land,paint.rgb,.05);
            result=mix(result,vec3(.825,.858,.839),cold*season);
            result*=1.+clamp(shade,-.51,.43);
            result+=noise*.039+(aridity-.44)*.023;
            if(local.r<.09)result=mix(result,vec3(.17,.32,.39),.82);
        }else{
            // Keep the national field readable at strategic scale. Raking
            // light and winter cover emerge on approach to the 3D surface.
            float relief=map_style==0?.145+.54*closeup:.30+.40*closeup;
            result=mix(paint.rgb,vec3(.89,.915,.968),cold*season*(.10+.5*closeup));
            result*=1.+clamp(shade,-.50,.48)*relief;
            result+=noise*.018+(aridity-.48)*.014;
            if(detail.a>.6){
                float stripe=smoothstep(.38,.49,abs(fract((pixel.x+pixel.y)*.120)-.5));
                result=mix(result,detail.rgb,.08+stripe*.25);
            }
            if(local.r<.09)result=mix(result,vec3(.13,.25,.47),.48*closeup);
        }
        if(id==selected)result=mix(result,vec3(1.,.80,.36),.33);
        if(d.x<7.3){
            vec4 encoded=round(texelFetch(frontiers,at,0)*255.);
            vec2 near_id=encoded.rb+encoded.ga*256.;
            // At a junction the nearest border can be internal. Consider the
            // second candidate too, so the national casing runs continuously.
            bool first=lookup(near_id.x).a!=paint.a;
            bool second=lookup(near_id.y).a!=paint.a;
            float national=first?d.x:(second?d.y:20.);
            float edge=first?near_id.x:near_id.y;
            bool ocean=edge<.5;
            // There are three independent scales of information: the
            // political controller, the administrative area, and the local
            // maneuver cell. Reveal the latter gradually during approach.
            float amount=smoothstep(1.85,3.8,magnification);
            if(map_style==3 || map_style==5)amount=max(amount,.67);
            vec4 current=plane(id,2);
            vec4 adjacent=plane(near_id.x,2);
            float field=1.-smoothstep(.07,1.06,d.x*zoom);
            float subregion=any(notEqual(current.ba,adjacent.ba))?.19:0.;
            float weight=any(notEqual(current.rg,adjacent.rg))?.51*fine:max(amount*.39,subregion*fine);
            result=mix(result,vec3(.026,.030,.089),field*weight);
            float thickness=clamp(1.35+zoom*1.72,1.6,6.1);
            if(map_style!=0)thickness*=.76;
            float line=national*zoom;
            float rim=1.-smoothstep(thickness-.52,thickness+.72,line);
            float stain=1.-smoothstep(thickness,thickness+1.4,line);
            float core=1.-smoothstep(.12*thickness,.12*thickness+1.26,line);
            vec3 dark=vec3(.033,.040,.104);
            result=mix(result,dark,.09*stain+.33*rim);
            result=mix(result,dark,(ocean?.64:.86)*core);
            float marked=selected==id?d.x:(near_id.x==selected?d.x:(near_id.y==selected?d.y:20.));
            result=mix(result,vec3(1.,.84,.45),1.-smoothstep(.35,2.15,marked*zoom));
        }
    }
    ALBEDO=clamp(result,vec3(.0),vec3(1.));
}
