shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled, depth_draw_opaque;

uniform sampler2D sea_zones : filter_nearest, repeat_disable, hint_default_black;
uniform sampler2D atlas : filter_nearest, repeat_disable;
uniform sampler2D surface_data : filter_linear, repeat_disable;
uniform sampler2D ink : filter_nearest, repeat_disable;
uniform float magnification = 1.0;
uniform float selected = -1.0;
uniform float season = 0.0;
uniform int map_style = 0;
uniform vec2 map_size = vec2(8192.0,4608.0);

float region(vec2 uv) {
    vec2 packed = texture(atlas, clamp(uv, vec2(0.000001), vec2(0.999999))).rg;
    return dot(round(packed * 255.0),vec2(1.0,256.0));
}
vec4 lookup(float area) {
    return texture(ink,vec2((area + .5)/2048.0,0.25));
}
float speckle(vec2 p) {
    vec3 a = fract(vec3(p.xyx) * vec3(.1031,.1030,.0973));
    a += dot(a,a.yzx + 33.33);
    return fract((a.x+a.y)*a.z);
}

void fragment(){
    vec2 pixel = UV*map_size;
    float id=region(UV);
    vec2 local = texture(surface_data,UV).rg;
    vec2 d = vec2(clamp(1.15/magnification,0.52,2.6))/map_size;
    float l=region(UV-vec2(d.x,0.0));
    float r=region(UV+vec2(d.x,0.0));
    float t=region(UV-vec2(0.0,d.y));
    float b=region(UV+vec2(0.0,d.y));
    float noise=speckle(floor(pixel*1.8))-.5;
    vec3 result;
    if(id<.5){
        vec3 deep=vec3(.097,.192,.245);
        vec3 shoal=vec3(.237,.392,.432);
        result=mix(deep,shoal,clamp((local.r-.33)*1.13+.32*local.g,0.,1.));
        float coast=pow(local.g,4.);
        result+=vec3(.042,.051,.042)*coast;
        float contour=abs(fract(local.g*4.0)-.5);
        result+=.016*step(.442,contour)*step(.25,local.g);
        vec2 chart=abs(fract(vec2(UV.x*36.0, (84.-pixel.y/32.)/10.)+.5)-.5);
        float grid=1.-step(.68, min(chart.x*227.56,chart.y*320.)*magnification);
        result+=grid*.046+noise*.014;
        if(map_style==8) {
            float zone=round(texture(sea_zones,UV).r*255.0);
            vec3 naval=lookup(1920.+zone).rgb;
            result=mix(result,naval,.67)+coast*.048;
            vec2 step_uv=max(vec2(1.3)/map_size/magnification,vec2(.0009,.0016));
            float h=round(texture(sea_zones,UV+vec2(step_uv.x,0.)).r*255.);
            float v=round(texture(sea_zones,UV+vec2(0.,step_uv.y)).r*255.);
            if(h!=zone || v!=zone)result=mix(result,vec3(.82,.85,.8),.36);
        }
        if(max(max(l,r),max(t,b))>.5)result=vec3(.44,.58,.57);
    }else{
        vec4 paint=lookup(id);
        vec4 detail=texture(ink,vec2((id+.5)/2048.,.75));
        float shade=(local.r-.502)*1.27+(COLOR.r-.5)*.5;
        float aridity=local.g;
        vec3 land=mix(vec3(.265,.357,.264),vec3(.553,.554,.37),smoothstep(.05,.68,aridity));
        land=mix(land,vec3(.745,.594,.39),smoothstep(.61,.99,aridity));
        land=mix(land,vec3(.60,.55,.48),smoothstep(.16,.53,COLOR.g));
        land=mix(land,vec3(.90,.89,.82),smoothstep(.52,.91,COLOR.g));
        if(map_style==1){
            result=land*.95+paint.rgb*.05;
        }else{
            float hill=smoothstep(.05,.8,COLOR.g);
            result=mix(paint.rgb,land,.115+.24*hill);
        }
        float cold=smoothstep(43.,68.,abs(84.-pixel.y/32.))*.20+smoothstep(.3,.97,COLOR.g)*.38;
        result=mix(result,vec3(.825,.858,.839),cold*season);
        result*=1.+clamp(shade,-.51,.43);
        result+=noise*.039+(aridity-.44)*.023;
        if(detail.a>.6){
            float stripe=step(.62,fract((pixel.x+pixel.y)/8.));
            result=mix(result,detail.rgb,stripe*.36);
        }
        if(local.r<.09)result=mix(result,vec3(.17,.32,.39),.82);
        if(id==selected)result=mix(result,vec3(.99,.82,.45),.37);
        if(l!=id || r!=id || t!=id || b!=id){
            float peer= l!=id?l:(r!=id?r:(t!=id?t:b));
            bool coast=peer<.5;
            bool national=coast || lookup(peer).a!=paint.a;
            if(id==selected || peer==selected)result=vec3(1.,.851,.446);
            else if(coast)result*=.52;
            else if(national)result=mix(result,vec3(.078,.076,.068),.68);
            else result*=1.-smoothstep(.44,2.1,magnification)*.195;
        }
    }
    ALBEDO=clamp(result,vec3(.0),vec3(1.));
}

