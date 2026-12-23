shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled, depth_draw_opaque;

uniform sampler2D sea_zones : filter_linear, repeat_disable, hint_default_black;
uniform sampler2D atlas : filter_linear, repeat_disable;
uniform sampler2D frontiers : filter_nearest, repeat_disable;
uniform sampler2D surface_data : filter_linear, repeat_disable;
uniform sampler2D belligerents : filter_nearest, repeat_disable;
uniform sampler2D ink : filter_nearest, repeat_disable;
uniform sampler2D farmland : filter_linear_mipmap, repeat_enable;
uniform bool in_motion=false;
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
// A near border is shared by two controllers, even where the nearest
// tactical edge changes in the middle of a cell. Give all four corners
// the *same* reference side before interpolation to avoid a jagged seam.
float border_sample(ivec2 at,float controller) {
    at=clamp(at,ivec2(0),ivec2(map_size)-1);
    vec4 cell=round(texelFetch(atlas,at,0)*255.);
    vec4 nearby=round(texelFetch(frontiers,at,0)*255.);
    float own=lookup(cell.x+256.*cell.y).a;
    float one=lookup(nearby.r+256.*nearby.g).a;
    float two=lookup(nearby.b+256.*nearby.a).a;
    float d=one!=own ? abs(cell.b-128.)/16. : (two!=own ? cell.a/32. : 7.75);
    return (own==controller?1.:-1.)*min(2.75,d);
}
float border_line(vec2 pixel,float controller) {
    ivec2 p=ivec2(floor(pixel-.5));
    vec2 t=fract(pixel-.5);
    float a=mix(border_sample(p,controller),border_sample(p+ivec2(1,0),controller),t.x);
    float b=mix(border_sample(p+ivec2(0,1),controller),border_sample(p+ivec2(1,1),controller),t.x);
    return abs(mix(a,b,t.y));
}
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
    d.x=max(d.x,center_d-.57);
    float zoom=clamp(magnification,.38,3.45);
    float fine=smoothstep(.4,1.6,magnification);
    vec3 result;
    if(id<.5){
        float depth=clamp((local.r-.34)*1.42,.0,1.);
        float shelf=local.g*local.g;
        vec3 sea=mix(vec3(.054,.134,.282),vec3(.086,.219,.431),depth);
        float approach=smoothstep(1.6,6.,magnification);
        sea=mix(sea,vec3(.115,.30,.385),approach*(.33+.5*shelf));
        result=sea*(1.-.2*shelf-.19*shelf*shelf);
        result+=noise*.009;
        if(approach>.01){
            float foam=smoothstep(.7,1.,shelf)*(1.-smoothstep(1.4,3.2,d.x));
            float ripples=sin(pixel.x*3.+pixel.y*17.+noise*1.2)*.006;
            result+=vec3(.55,.91,1.)*approach*(.14*foam+ripples);
        }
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
        float coastline=d.x;
        if(!in_motion && magnification>3.45 && center_d<1.5)coastline=border_line(pixel,0.);
        float shore=1.-smoothstep(.0,1.6,coastline*zoom);
        result=mix(result,vec3(.034,.045,.103),shore);
    }else{
        vec4 paint=lookup(id);
        vec4 detail=plane(id,1);
        float shade=(local.r-.502)*1.27+(COLOR.r-.5)*.5;
        float aridity=local.g;
        float cold=smoothstep(43.,68.,abs(84.-pixel.y/32.))*.20+smoothstep(.3,.97,COLOR.g)*.38;
        float closeup=smoothstep(2.28,8.4,magnification);
        bool landscape=map_style==0 || map_style==1;
        float detail_level=map_style==1?smoothstep(.52,3.4,magnification):closeup;
        float grain=0.;
        vec3 land=mix(vec3(.30,.395,.276),vec3(.538,.55,.381),smoothstep(.05,.64,aridity));
        land=mix(land,vec3(.765,.61,.41),smoothstep(.56,.94,aridity));
        float stone=smoothstep(.13,.45,COLOR.g);
        if(landscape && detail_level>.001){
            // Mirrored textures and a rotated, lower-frequency second scale
            // keep the patchwork continuous across mesh and political seams.
            vec2 parcel=pixel*vec2(.0074,.00625);
            vec2 cut=1.-abs(fract(parcel*.5)*2.-1.);
            vec3 crop=texture(farmland,cut).rgb;
            vec2 alternate=mat2(vec2(.32,-.51),vec2(.51,.32))*parcel;
            vec2 fold=1.-abs(fract(alternate*.5)*2.-1.);
            vec3 brush=in_motion?crop: texture(farmland,fold).rgb;
            float arid=smoothstep(.55,.78,aridity);
            float soil=(1.-arid)*(1.-stone);
            float scrub=dot(brush,vec3(.35,.5,.15))-.396;
            grain=(dot(crop,vec3(.36,.53,.11))-.422)*.65+scrub*.53;
            land=mix(land,crop*vec3(1.,1.13,1.17),soil*.58);
            vec3 forest=vec3(.20,.303,.214)+brush*.27;
            land=mix(land,forest,(1.-smoothstep(-.09,.03,scrub))*.68*(1.-arid));
            land+=grain*.245;
        }
        land=mix(land,vec3(.506,.473,.402)+grain*.54,stone);
        land=mix(land,vec3(.876,.867,.802),smoothstep(.53,.91,COLOR.g));
        float sunlight=clamp(shade,-.37,.44);
        float frost=smoothstep(.1,.61,cold)*season;
        if(map_style==1){
            result=mix(land,paint.rgb,.045);
            result=mix(result,vec3(.818,.846,.831)+grain*.3,frost*.86);
            result*=1.+sunlight*.9;
            result+=noise*.031;
        }else{
            float relief=map_style==0?.19+.64*closeup:.28+.43*closeup;
            vec3 local_ink=paint.rgb;
            if(map_style==0){
                local_ink=mix(paint.rgb,land,.57*closeup);
                local_ink+=grain*.18*closeup;
            }
            result=mix(local_ink,vec3(.85,.883,.903)+grain*.21,frost*(.073+.45*closeup));
            result*=1.+sunlight*relief;
            result+=noise*.019+(aridity-.48)*.012;
            if(detail.a>.6){
                float stripe=smoothstep(.31,.47,abs(fract((pixel.x+pixel.y)*.115)-.5));
                result=mix(result,detail.rgb,.065+stripe*.21);
            }
        }
        if(id==selected)result=mix(result,vec3(1.,.80,.36),.33);
        if(d.x<7.3){
            vec4 encoded=round(texelFetch(frontiers,at,0)*255.);
            vec2 near_id=encoded.rb+encoded.ga*256.;
            // At a junction the nearest border can be internal. Consider the
            // second candidate too, so the national casing runs continuously.
            float neighbor_a=lookup(near_id.x).a;
            float neighbor_b=lookup(near_id.y).a;
            bool first=neighbor_a!=paint.a;
            bool second=neighbor_b!=paint.a;
            float national=first?d.x:(second?d.y:20.);
            float texel=first?center_d:(second?region.a/32.:20.);
            if(!in_motion && magnification>3.45 && texel<2.75)national=border_line(pixel,paint.a);
            float edge=first?near_id.x:near_id.y;
            bool ocean=edge<.5;
            // There are three independent scales of information: the
            // political controller, the administrative area, and the local
            // maneuver cell. Reveal the latter gradually during approach.
            float amount=smoothstep(1.85,3.8,magnification);
            if(map_style==3 || map_style==5)amount=max(amount,.67);
            vec4 current=plane(id,2);
            vec4 adjacent=plane(near_id.x,2);
            float field=1.-smoothstep(.06,1.06,d.x*mix(zoom,magnification,closeup*.41));
            float subregion=any(notEqual(current.ba,adjacent.ba))?.19:0.;
            float weight=any(notEqual(current.rg,adjacent.rg))?.51*fine:max(amount*.39,subregion*fine);
            result=mix(result,vec3(.026,.030,.089),field*weight);
            float thickness=clamp(1.15+zoom*1.35,1.48,4.9);
            if(map_style!=0)thickness*=.76;
            float line=national*mix(zoom,magnification,closeup*.58);
            float rim=1.-smoothstep(thickness-.52,thickness+.72,line);
            float stain=1.-smoothstep(thickness,thickness+1.4,line);
            float core=1.-smoothstep(.12*thickness,.12*thickness+1.26,line);
            vec3 dark=vec3(.033,.040,.104);
            result=mix(result,dark,.09*stain+.33*rim);
            result=mix(result,dark,(ocean?.55:.84)*core);
            if(map_style==0 && !ocean && closeup>0.) {
                float inner=1.-smoothstep(.16,1.25,abs(line-thickness*.63));
                result=mix(result,paint.rgb,.45*inner*closeup);
            }
            if(!ocean && (first || second) && (map_style==0 || map_style==5 || map_style==1 || map_style==3)){
                float other=first?neighbor_a:neighbor_b;
                ivec2 tags=ivec2(round(vec2(paint.a,other)*255.));
                float facing=texelFetch(belligerents,tags,0).r;
                if(facing>.01){
                    // The warm centre marks actual hostile contact. The
                    // two shoulders indicate the player's side and its enemy.
                    bool home=facing>.84;
                    bool distant=facing<.45;
                    vec3 side=home?vec3(.40,.81,.61):distant?vec3(.95,.58,.27):vec3(.94,.26,.15);
                    float width=mix(1.27,3.88,smoothstep(.55,6.8,magnification));
                    if(map_style==5)width*=1.43;
                    float accent=1.-smoothstep(width*.45,width*1.48,line);
                    float bright=1.-smoothstep(.22,.96,line);
                    result=mix(result,side,accent*(distant?.65:.88));
                    result=mix(result,vec3(1.,.825,.52),bright*.92);
                }
            }
            float marked=selected==id?d.x:(near_id.x==selected?d.x:(near_id.y==selected?d.y:20.));
            result=mix(result,vec3(1.,.84,.45),1.-smoothstep(.35,2.15,marked*zoom));
        }
    }
    ALBEDO=clamp(result,vec3(.0),vec3(1.));
}
