shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled, depth_draw_opaque;

uniform sampler2D sea_zones : filter_linear, repeat_disable, hint_default_black;
uniform sampler2D atlas : filter_linear, repeat_disable;
uniform sampler2D frontiers : filter_nearest, repeat_disable;
uniform sampler2DArray frontier_distance : filter_linear, repeat_disable;
uniform sampler2D surface_data : filter_linear, repeat_disable;
uniform sampler2D belligerents : filter_nearest, repeat_disable;
uniform sampler2D ink : filter_nearest, repeat_disable;
uniform sampler2D farmland : filter_linear_mipmap, repeat_enable;
uniform sampler2D parcel_marks : filter_nearest_mipmap, repeat_disable;
uniform bool coarse_fields=false;
uniform bool in_motion=false;
uniform float magnification = 1.0;
uniform float selected = -1.0;
uniform vec2 season=vec2(0.);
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
    return mix(a,b,t.y);
}
// A texel may contain land or water, but the depth and hillshade in its
// survey channels measure different things. Interpolate each side separately
// at the reconstructed coastline so the sea cannot bleed into the land.
vec4 shore_sample(ivec2 at) {
    at=clamp(at,ivec2(0),ivec2(map_size)-1);
    vec4 cell=round(texelFetch(atlas,at,0)*255.);
    vec4 adjacent=round(texelFetch(frontiers,at,0)*255.);
    bool sea=cell.r+cell.g<.5;
    float depth=sea || adjacent.r+adjacent.g<.5?abs(cell.b-128.)/16.:
        (adjacent.b+adjacent.a<.5?cell.a/32.:2.);
    return vec4(clamp(depth,.075,2.)*(sea?1.:-1.),texelFetch(surface_data,at,0).rg,sea?1.:0.);
}
vec3 shoreline(vec2 pixel){
    ivec2 p=ivec2(floor(pixel-.5));
    vec2 f=fract(pixel-.5);
    vec4 weights=vec4(1.-f.x,f.x,1.-f.x,f.x)*vec4(1.-f.y,1.-f.y,f.y,f.y);
    vec4 a=shore_sample(p),b=shore_sample(p+ivec2(1,0));
    vec4 c=shore_sample(p+ivec2(0,1)),d=shore_sample(p+ivec2(1,1));
    float signed_d=dot(weights,vec4(a.x,b.x,c.x,d.x));
    vec4 wet=vec4(a.w,b.w,c.w,d.w);
    weights*=signed_d>0.?wet:1.-wet;
    vec2 channels=(a.yz*weights.x+b.yz*weights.y+c.yz*weights.z+d.yz*weights.w)/
        max(.001,dot(weights,vec4(1.)));
    return vec3(signed_d,channels);
}

float speckle(vec2 p) {
    vec3 a = fract(vec3(p.xyx) * vec3(.1031,.1030,.0973));
    a += dot(a,a.yzx + 33.33);
    return fract((a.x+a.y)*a.z);
}

// Every scale of the political view uses the same national pigment.
// Relief adds value variation, never the hue of the field underneath.
vec3 country_ink(vec3 base){
    float luma=dot(base,vec3(.24,.63,.13));
    return mix(vec3(luma),base,1.035)*.978+vec3(.000,.001,.008);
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
    vec2 near_id=vec2(0.);
    if(d.x<7.3 && (id>.5 || center_d<1.76)){
        vec4 encoded=round(texelFetch(frontiers,at,0)*255.);
        near_id=encoded.rb+encoded.ga*256.;
    }
    float contour_blend=smoothstep(1.12,2.19,magnification);
    bool coast=contour_blend>.0 && center_d<1.75 && (id<.5?near_id.x>.5:
        near_id.x<.5 || (near_id.y<.5 && region.a<56.));
    float shore_distance=d.x;
    if(coast){
        vec3 coast_info=shoreline(pixel);
        float raw_distance=id<.5?d.x:(near_id.x<.5?-d.x:-d.y);
        float signed_d=mix(raw_distance,coast_info.x,contour_blend);
        shore_distance=abs(signed_d);
        local=mix(local,coast_info.yz,contour_blend);
        if(signed_d>0.)id=0.;
        else if(id<.5){id=near_id.x;near_id=vec2(0.);}
    }
    vec3 result;
    float shoulder=16.;
    if(map_style==0){
        // The extra texel on all four edges is shared between adjacent
        // pages. A page update never leaves a visible tile seam.
        vec2 tile=floor(pixel/512.);
        vec2 sample_uv=(mod(pixel,512.)+vec2(1.))/514.;
        shoulder=textureLod(frontier_distance,vec3(sample_uv,tile.x+16.*tile.y),0.).r*15.9375;
    }
    if(id<.5){
        // The first survey channel contains bathymetry and the second the
        // physical distance to shore. Use both, so a shallow bank remains
        // visible even in a strait where open water is only a few cells wide.
        float depth=clamp((local.r-.29)*1.56,0.,1.);
        float shelf=local.g*smoothstep(.025,.989,local.g);
        float approach=smoothstep(1.2,6.8,magnification);
        // A deep blue chart, with deeper shadows under the shoreline.
        float bank=smoothstep(.68,.993,shelf);
        vec3 sea=mix(vec3(.045,.117,.258),vec3(.072,.196,.39),depth);
        result=mix(sea,vec3(.035,.094,.224),bank*.78);
        result+=noise*(.008+.004*approach);
        float proximity=1.-smoothstep(.0,7.5,map_style==0?shoulder:shore_distance);
        result=mix(result,vec3(.014,.031,.10),proximity*.46);
        vec2 zone_tex=texture(sea_zones,UV).rg;
        float edge=zone_tex.g*12.;
        float border=1.-smoothstep(.05,1.30,edge*min(zoom,1.8));
        if(map_style==8) {
            ivec2 cell=clamp(ivec2(UV*vec2(4096.,2304.)),ivec2(0),ivec2(4095,2303));
            float zone=round(texelFetch(sea_zones,cell,0).r*255.0);
            result=mix(result,lookup(32640.+zone).rgb,.72)+shelf*.048;
            result=mix(result,vec3(.82,.85,.8),border*.46);
        }else{
            result*=1.-.282*border;
        }
        float shore=1.-smoothstep(.0,1.38,shore_distance*mix(zoom,magnification,approach*.61));
        result=mix(result,vec3(.013,.024,.078),shore*.83);
    }else{
        vec4 paint=lookup(id);
        vec4 detail=plane(id,1);
        float raw=local.r-.502;
        float shade=raw*(1.75-1.42*abs(raw))+(COLOR.r-.5)*.41;
        float aridity=local.g;
        float cold=smoothstep(43.,68.,abs(84.-pixel.y/32.))*.20+smoothstep(.3,.97,COLOR.g)*.38;
        // The country wash and physical relief overlap for several zoom
        // levels. No camera switch changes the character of the surface.
        float closeup=.66*smoothstep(1.05,6.75,magnification)+.34*smoothstep(3.72,10.7,magnification);
        bool landscape=map_style==0 || map_style==1;
        vec4 condition=landscape?plane(id,3):vec4(0.);
        float winter=pixel.y<2688.?season.x:season.y;
        float detail_level=map_style==1?smoothstep(.48,3.4,magnification):.21*fine+.79*closeup;
        float grain=0.;
        vec3 land=vec3(0.);
        if(map_style==1){
            land=mix(vec3(.289,.369,.274),vec3(.544,.539,.383),smoothstep(.06,.64,aridity));
            land=mix(land,vec3(.736,.605,.43),smoothstep(.54,.918,aridity));
        }
        float stone=smoothstep(.105,.47,COLOR.g);
        // The country wash needs less texture work while the software
        // lens is in transit. Keep its relief and coast samples unchanged.
        bool travel=coarse_fields && in_motion;
        if(landscape && detail_level>.001 && !(travel && magnification<4.2)){
            // World-aligned fields with a second, rotated woodland layer.
            // Neither sample is attached to a mesh tile or country border.
            vec2 parcel=pixel*vec2(.0074,.00625);
            vec2 cut=1.-abs(fract(parcel*.5)*2.-1.);
            vec2 alternate=mat2(vec2(.32,-.51),vec2(.51,.32))*parcel;
            vec2 fold=1.-abs(fract(alternate*.5)*2.-1.);
            vec3 crop,brush;
            // At chart scales the two textures only contribute a faint
            // luminance mark. Keep both layers and their mip transitions,
            // without bilinear filtering every tap of each mip on the CPU.
            if(coarse_fields){
                crop=texture(parcel_marks,cut).rgb;
                brush=travel && magnification<9.?vec3(.396):texture(parcel_marks,fold).rgb;
            }else{
                crop=texture(farmland,cut).rgb;
                brush=texture(farmland,fold).rgb;
            }
            float scrub=dot(brush,vec3(.35,.5,.15))-.396;
            grain=((dot(crop,vec3(.36,.53,.11))-.422)*.62+scrub*.45)*detail_level;
            if(map_style==1){
                float arid=smoothstep(.55,.78,aridity);
                float soil=(1.-arid)*(1.-stone);
                land=mix(land,crop*vec3(.975,1.086,1.21),soil*.54*detail_level);
                vec3 forest=vec3(.188,.267,.196)+brush*.27;
                float tree_cover=(1.-smoothstep(-.08,.045,scrub))*.63;
                tree_cover=mix(tree_cover,.85,condition.r*.52);
                land=mix(land,forest,tree_cover*(1.-arid)*detail_level);
                land=mix(land,vec3(.686,.576,.424)+grain*.19,condition.a*.43*detail_level);
                land+=grain*.233;
            }
        }
        float sunlight=clamp(shade,-.391,.413);
        // Wet fields darken while exposed ridges keep the snow. Use the
        // same local weather as the battle report in either hemisphere.
        float snow=condition.b*detail_level*(.26+.17*stone+.14*smoothstep(-.08,.14,grain));
        float frost=max(snow,smoothstep(.095,.59,cold)*winter);
        if(map_style==1){
            land=mix(land,vec3(.496,.464,.401)+grain*.37,stone);
            land=mix(land,vec3(.851,.856,.807),smoothstep(.53,.91,COLOR.g));
            land*=1.-condition.g*detail_level*.136;
            result=mix(land,country_ink(paint.rgb),.042);
            result=mix(result,vec3(.818,.846,.831)+grain*.25,frost*.82);
            result*=1.+sunlight*.87;
            result+=noise*.026;
        }else{
            if(map_style==0){
                float relief=.155+.162*closeup;
                result=country_ink(paint.rgb);
                float variation=grain*(.054+.056*closeup)+noise*(.009+.004*closeup);
                result+=variation+(aridity-.48)*.008;
                result=mix(result,vec3(.848,.877,.919),frost*(.028+.085*closeup));
                result*=1.+sunlight*relief-.039*condition.g*closeup;
            }else{
                result=mix(paint.rgb,vec3(.827,.86,.858)+grain*.21,frost*(.078+.403*closeup));
                result*=1.+sunlight*(.28+.43*closeup);
                result+=noise*.023+(aridity-.48)*.014;
            }
            if(detail.a>.6){
                float stripe=smoothstep(.31,.47,abs(fract((pixel.x+pixel.y)*.115)-.5));
                vec3 previous=map_style==0?country_ink(detail.rgb):detail.rgb;
                result=mix(result,previous,.064+stripe*.215);
            }
        }
        if(map_style==0 && shoulder<9.5){
            float scale=mix(zoom,magnification,.61*closeup);
            float span=clamp(zoom*3.53,1.49,6.97)+closeup*1.18;
            float line=shoulder*scale;
            float AA=max(.7,.21*scale);
            float band=1.-smoothstep(span-AA,span+AA,line);
            float feather=1.-smoothstep(span*.55,span+1.60,line);
            vec3 recess=mix(result*vec3(.41,.38,.48),vec3(.017,.022,.079),.43);
            result=mix(result,recess,band*.461+feather*.133);
        }
        if(id==selected)result=mix(result,vec3(1.,.80,.36),.33);
        if(d.x<7.3){
            // At a junction the nearest border can be internal. Consider the
            // second candidate too, so the national casing runs continuously.
            float neighbor_a=lookup(near_id.x).a;
            float neighbor_b=lookup(near_id.y).a;
            bool first=neighbor_a!=paint.a;
            bool second=neighbor_b!=paint.a;
            float edge=first?near_id.x:near_id.y;
            bool ocean=edge<.5;
            vec3 dark=vec3(.074,.088,.091);
            // Look up district and hub identities only inside their stroke.
            float distance_to_field=d.x*mix(zoom,magnification,closeup*.52);
            if(distance_to_field<1.19){
                // There are three independent scales of information: the
                // political controller, the administrative area, and the local
                // maneuver cell. Reveal the latter gradually during approach.
                float amount=smoothstep(2.12,4.36,magnification);
                if(map_style==3 || map_style==5)amount=max(amount,.67);
                vec4 current=plane(id,2);
                vec4 adjacent=plane(near_id.x,2);
                float field=1.-smoothstep(.05,1.18,distance_to_field);
                bool district=any(notEqual(current.rg,adjacent.rg));
                bool town=any(notEqual(current.ba,adjacent.ba));
                float weight=district?.48:town?.36:amount*.248;
                if(map_style==0)weight*=mix(.43,1.,fine);
                else weight*=mix(.48,1.,fine);
                result=mix(result,vec3(.018,.037,.115),field*weight*(ocean?.24:1.));
            }
            // Interior administrative edges need no international casing.
            if(first || second){
                float national=first?d.x:d.y;
                float texel=first?center_d:region.a/32.;
                if(ocean && coast)national=shore_distance;
                else if(contour_blend>.0 && texel<(in_motion?1.08:1.75))
                    national=mix(national,border_line(pixel,paint.a),contour_blend);
                float signed_line=national*mix(zoom,magnification,.61*closeup);
                float line=ocean?max(signed_line,0.):abs(signed_line);
                if(map_style==0){
                    float mid=1.-smoothstep(.0,clamp(zoom*.93,.96,2.83),line);
                    result=mix(result,vec3(.019,.026,.086),mid*(ocean?.47:.76));
                }else{
                    float width=(.73+.55*fine+.53*closeup)*.86;
                    float core=1.-smoothstep(width*.17,width+.43,line);
                    result=mix(result,dark,.28*(1.-smoothstep(.0,width*2.61,line)));
                    result=mix(result,dark,(ocean?.57:.91)*core);
                }
                if(!ocean && (map_style==0 || map_style==5 || map_style==1 || map_style==3)){
                    float other=first?neighbor_a:neighbor_b;
                    ivec2 tags=ivec2(round(vec2(paint.a,other)*255.));
                    float facing=texelFetch(belligerents,tags,0).r;
                    if(facing>.01){
                        // The warm centre marks actual hostile contact. The
                        // two shoulders indicate the player's side and its enemy.
                        bool home=facing>.84;
                        bool distant=facing<.45;
                        // Use the signed sub-pixel contour for the two facing
                        // colors as well as their centre. The nearest texel may
                        // lie on the opposite bank around a tight bend.
                        vec3 ally=vec3(.354,.651,.538),hostile=vec3(.791,.292,.193);
                        float strength=smoothstep(-.7,.7,home?signed_line:-signed_line);
                        vec3 side=distant?vec3(.782,.485,.265):mix(hostile,ally,strength);
                        float ribbon=mix(1.23,3.26,smoothstep(.42,6.47,magnification));
                        if(map_style==5)ribbon*=1.36;
                        float accent=1.-smoothstep(ribbon*.61,ribbon*1.37,line);
                        float bright=1.-smoothstep(.083,1.013,line);
                        result=mix(result,side,accent*(distant?.62:.853));
                        result=mix(result,vec3(.986,.817,.544),bright*.86);
                    }
                }
            }
            if(selected>.5){
                float marked=selected==id?d.x:(near_id.x==selected?d.x:(near_id.y==selected?d.y:20.));
                result=mix(result,vec3(.98,.834,.484),1.-smoothstep(.27,2.06,marked*mix(zoom,magnification,closeup*.61)));
            }
        }
    }
    ALBEDO=clamp(result,vec3(.0),vec3(1.));
}
