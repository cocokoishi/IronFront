using Godot;
using IronFront.Core;

namespace IronFront.Game;
public partial class IronFront
{
    // Small map standards, deliberately simplified. Neutral tricolour for
    // Germany; the simulation does not use the insignia of the Nazi regime.
    private void PaintStandard(string tag,float x,float y,float w,float h)
    {
        Color ivory=new("e6e1cc"),red=new("b63f36"),blue=new("264875"),black=new("202933"),
            green=new("357354"),yellow=new("efc149"),orange=new("d08039"),navy=new("1e385e"),
            sky=new("63a5c7"),scarlet=new("bb3029"),crimson=new("922e37"),gold=new("e7ac3d");
        Vector2 At(float u,float v)=>new(x+w*u,y+h*v);
        void Disc(float u,float v,float r,Color ink)=>Dot(x+w*u,y+h*v,h*r,ink);
        void Patch(float u,float v,float a,float b,Color ink)=>Box(x+w*u,y+h*v,w*a,h*b,ink);
        void Bar(float u,float v,float a,float b,Color ink,float thick=.035f)=>
            Stroke(x+w*u,y+h*v,x+w*a,y+h*b,ink,Math.Max(.45f,h*thick));
        void Burst(float u,float v,float r,Color ink,int rays=5,float ratio=.46f)
        {
            Vector2[] points=new Vector2[rays*2];var at=At(u,v);
            for(int i=0;i<points.Length;i++)
                points[i]=at+Vector2.Up.Rotated(i*Mathf.Pi/rays)*(h*r*(i%2==0?1:ratio));
            _pen.DrawColoredPolygon(points,ink);
        }
        void Shield(float u,float v,float size,Color ink)
        {
            var c=At(u,v);float a=h*size;
            _pen.DrawColoredPolygon([c+new Vector2(-.78f,-1)*a,c+new Vector2(.78f,-1)*a,
                c+new Vector2(.78f,.45f)*a,c+new Vector2(0,1)*a,c+new Vector2(-.78f,.45f)*a],ink);
        }
        void Blade(float v,Color ink)
        {
            _pen.DrawColoredPolygon([At(.24f,v),At(.64f,v),At(.64f,v+.06f),At(.36f,v+.06f),At(.29f,v+.043f)],ink);
            Patch(.64f,v-.04f,.021f,.13f,ink);Patch(.66f,v,.095f,.04f,ink);
        }
        void Lion(float u,float v,float scale,Color ink)
        {
            float R(float t)=>u+t*scale;
            float Y(float t)=>v+t*scale;
            Bar(R(-.05f),Y(.025f),R(.045f),Y(.02f),ink,.092f*scale);
            Disc(R(-.06f),Y(-.018f),.064f*scale,ink);
            Bar(R(.052f),Y(.033f),R(.081f),Y(-.068f),ink,.022f*scale);
            Bar(R(.08f),Y(-.06f),R(.11f),Y(-.046f),ink,.022f*scale);
            Bar(R(-.043f),Y(.031f),R(-.06f),Y(.126f),ink,.032f*scale);
            Bar(R(.035f),Y(.036f),R(.052f),Y(.124f),ink,.033f*scale);
        }
        void Band(params Color[] inks)
        {
            for(int i=0;i<inks.Length;i++)Box(x,y+h*i/inks.Length,w,h/inks.Length+.4f,inks[i]);
        }
        void Vertical(params Color[] inks)
        {
            for(int i=0;i<inks.Length;i++)Box(x+w*i/inks.Length,y,w/inks.Length+.4f,h,inks[i]);
        }
        void Cross(Color a, Color b)
        {
            Band(a);Box(x+w*.31f,y,w*.15f,h,b);Box(x,y+h*.4f,w,h*.2f,b);
        }
        void Union(float u,float v)
        {
            Box(x,y,u,v,navy);
            Stroke(x+1,y+1,x+u-1,y+v-1,ivory,v*.17f);Stroke(x+u-1,y+1,x+1,y+v-1,ivory,v*.17f);
            Stroke(x+1,y+1,x+u-1,y+v-1,red,v*.072f);Stroke(x+u-1,y+1,x+1,y+v-1,red,v*.072f);
            Box(x+u*.39f,y,u*.22f,v,ivory);Box(x,y+v*.33f,u,v*.34f,ivory);
            Box(x+u*.43f,y,u*.14f,v,red);Box(x,y+v*.4f,u,v*.2f,red);
        }
        void Roundel(Color bg,Color disc,float r=.31f)
        {
            Band(bg);Dot(x+w*.5f,y+h*.5f,h*r,disc);
        }
        switch(tag)
        {
            case "GER":Band(black,ivory,red);break;
            case "VIC":
            case "FRA":Vertical(blue,ivory,red);break;
            case "POL":Band(ivory,red);break;
            case "ITA":Vertical(green,ivory,red);Box(x+w*.43f,y+h*.31f,w*.14f,h*.36f,red);Box(x+w*.48f,y+h*.31f,w*.04f,h*.36f,ivory);Box(x+w*.43f,y+h*.43f,w*.14f,h*.08f,ivory);break;
            case "SOV":
                Band(scarlet);Burst(.229f,.169f,.107f,yellow);Burst(.229f,.169f,.067f,scarlet);
                _pen.DrawArc(At(.215f,.405f),h*.14f,-.85f,2.94f,21,yellow,h*.044f,true);
                Bar(.138f,.592f,.19f,.491f,yellow,.046f);
                Bar(.177f,.332f,.298f,.54f,yellow,.04f);Bar(.141f,.39f,.212f,.278f,yellow,.065f);
                break;
            case "PRC":
                Band(scarlet);Burst(.45f,.48f,.328f,yellow);Patch(.028f,.07f,.053f,.86f,ivory);break;
            case "USA":
                Band(ivory);
                for(int i=0;i<7;i++)Box(x,y+h*i*2/13,w,h/13,red);
                Box(x,y,w*.46f,h*7/13,blue);
                for(int i=0;i<8;i++)for(int j=0;j<6;j++)
                    Burst((i+.5f)*.46f/8,(j+.5f)*7/78,.036f,ivory);
                break;
            case "ENG":Union(w,h);break;
            case "AST":case "NZL":
                Band(navy);Union(w*.5f,h*.5f);
                if(tag=="AST")
                {
                    Burst(.25f,.746f,.18f,ivory,7);
                    Burst(.75f,.17f,.09f,ivory,7);Burst(.63f,.43f,.09f,ivory,7);
                    Burst(.87f,.36f,.09f,ivory,7);Burst(.75f,.805f,.09f,ivory,7);
                    Burst(.81f,.56f,.052f,ivory);
                }
                else foreach(var (u,v) in new[]{(.74f,.17f),(.61f,.43f),(.87f,.36f),(.74f,.79f)})
                {
                    Burst(u,v,.113f,ivory);Burst(u,v,.079f,red);
                }
                break;
            case "CAN":case "RAJ":
                Band(red);Union(w*.5f,h*.5f);
                if(tag=="CAN")
                {
                    Shield(.745f,.52f,.24f,ivory);Patch(.636f,.31f,.11f,.135f,red);
                    Patch(.745f,.31f,.106f,.135f,gold);Patch(.636f,.45f,.11f,.127f,blue);
                    Patch(.75f,.45f,.1f,.127f,blue);
                    for(int i=0;i<3;i++)Burst(.69f+i*.055f,.612f,.044f,green,7,.64f);
                }
                else
                {
                    Burst(.749f,.562f,.282f,gold,20,.75f);
                    Disc(.749f,.562f,.188f,sky);Disc(.749f,.562f,.148f,navy);Burst(.749f,.562f,.132f,ivory);
                }
                break;
            case "MAL":
                Band(ivory,red,yellow,black);Disc(.5f,.5f,.262f,ivory);Lion(.5f,.5f,1.48f,black);
                break;
            case "CHI":case "GXC":case "YUN":case "SHX":case "SIC":case "YUE":case "NIN":case "XSM":
                Band(red);Box(x,y,w*.52f,h*.54f,blue);
                Burst(.26f,.27f,.217f,ivory,12,.51f);Disc(.26f,.27f,.12f,blue);Disc(.26f,.27f,.1f,ivory);break;
            case "MAN":
                Band(yellow);Patch(0,0,.5f,.13f,red);Patch(0,.13f,.5f,.13f,blue);
                Patch(0,.26f,.5f,.13f,ivory);Patch(0,.39f,.5f,.13f,black);break;
            case "EHB":Band(red,yellow,blue,ivory,black);break;
            case "SIK":Band(scarlet);Burst(.5f,.5f,.34f,yellow,6,.575f);break;
            case "MON":
                Band(red);
                Patch(.342f,.36f,.064f,.505f,yellow);Patch(.594f,.36f,.064f,.505f,yellow);
                Disc(.5f,.243f,.089f,yellow);Burst(.5f,.111f,.065f,yellow,6,.65f);
                Tri(At(.425f,.36f),At(.575f,.36f),At(.5f,.436f),yellow);
                Tri(At(.425f,.8f),At(.575f,.8f),At(.5f,.878f),yellow);
                Patch(.425f,.45f,.15f,.034f,yellow);Patch(.425f,.74f,.15f,.034f,yellow);
                Disc(.5f,.612f,.11f,yellow);Disc(.5f,.557f,.025f,red);Disc(.5f,.667f,.025f,red);
                break;
            case "TAN":
                Band(crimson);Disc(.5f,.5f,.3f,gold);Disc(.5f,.5f,.258f,sky);
                Tri(At(.34f,.568f),At(.48f,.31f),At(.65f,.568f),ivory);
                Patch(.382f,.562f,.238f,.08f,green);Burst(.5f,.47f,.107f,red);break;
            case "TIB":
                Band(navy);
                for(int i=0;i<6;i++)Tri(At(.5f,.92f),At(i/6f,0),At((i+.5f)/6,0),red);
                Disc(.5f,.414f,.137f,yellow);
                Tri(At(.05f,1),At(.5f,.42f),At(.95f,1),ivory);
                Diamond(x+w/2,y+h*.774f,h*.107f,green);
                Patch(0,0,1,.048f,gold);Patch(0,.952f,1,.048f,gold);Patch(0,0,.03f,1,gold);break;
            case "NEP":
                Band(Ink);
                Tri(At(.146f,.026f),At(.146f,.6f),At(.794f,.6f),blue);
                Tri(At(.146f,.303f),At(.146f,.966f),At(.87f,.966f),blue);
                Tri(At(.177f,.106f),At(.177f,.556f),At(.675f,.556f),crimson);
                Tri(At(.177f,.371f),At(.177f,.922f),At(.756f,.922f),crimson);
                Disc(.31f,.391f,.089f,ivory);Disc(.31f,.348f,.082f,crimson);
                Burst(.317f,.745f,.13f,ivory,12,.67f);break;
            case "BHU":
                Band(new Color("88362a"));Disc(.5f,.5f,.311f,gold);Disc(.5f,.5f,.266f,crimson);
                Bar(.414f,.354f,.586f,.646f,yellow,.057f);Bar(.414f,.646f,.586f,.354f,yellow,.057f);
                Disc(.5f,.5f,.065f,ivory);break;
            case "JAP":Roundel(ivory,red);break;
            case "SLO":Band(ivory,blue,red);break;
            case "CRO":
                Band(red,ivory,blue);Shield(.5f,.5f,.235f,ivory);
                for(int i=0;i<5;i++)for(int j=0;j<4;j++)
                    if((i+j)%2==1)Patch(.4f+i*.04f,.3f+j*.095f,.04f,.095f,red);
                break;
            case "CZE":Band(ivory,red);Tri(new(x,y),new(x,y+h),new(x+w*.47f,y+h/2),blue);break;
            case "ROM":Vertical(blue,yellow,red);break;
            case "BEL":Vertical(black,yellow,red);break;
            case "HOL":case "YUG":case "BUL":case "HUN":case "AUS":
                if(tag=="HOL")Band(red,ivory,blue);
                else if(tag=="YUG")Band(blue,ivory,red);
                else if(tag=="BUL")Band(ivory,green,red);
                else Band(red,ivory,tag=="AUS"?red:green);break;
            case "NOR":case "DEN":case "FIN":case "SWE":case "GRE":
                if(tag=="SWE")Cross(blue,yellow);
                else if(tag=="FIN")Cross(ivory,blue);
                else if(tag=="GRE")Cross(blue,ivory);
                else {Cross(red,ivory);if(tag=="NOR"){Box(x+w*.35f,y,w*.07f,h,blue);Box(x,y+h*.45f,w,h*.1f,blue);}}break;
            case "BRA":Band(green);_pen.DrawColoredPolygon([new Vector2(x+w*.06f,y+h/2),new(x+w*.5f,y+h*.05f),new(x+w*.94f,y+h/2),new(x+w/2,y+h*.95f)],yellow);Dot(x+w/2,y+h/2,h*.25f,blue);break;
            case "LUX":Band(red,ivory,sky);break;
            case "LIT":Band(yellow,green,red);break;
            case "EST":Band(blue,black,ivory);break;
            case "LAT":Band(red,red,ivory,red,red);break;
            case "IRE":Vertical(green,ivory,orange);break;
            case "SWI":Band(red);Box(x+w*.43f,y+h*.16f,w*.14f,h*.68f,ivory);Box(x+w*.29f,y+h*.39f,w*.42f,h*.22f,ivory);break;
            case "TUR":Band(red);Dot(x+w*.4f,y+h*.5f,h*.3f,ivory);Dot(x+w*.47f,y+h*.5f,h*.24f,red);Star(x+w*.66f,y+h*.5f,h*.15f,ivory);break;
            case "SPR":Band(red,yellow,new Color("753c67"));break;
            case "SPA":Band(red,yellow,yellow,red);break;
            case "POR":Vertical(green,red,red);Dot(x+w/3,y+h*.5f,h*.23f,yellow);break;
            case "MEX":Vertical(green,ivory,red);Dot(x+w*.5f,y+h*.5f,h*.15f,Brass);break;
            case "ARG":Band(Blue,ivory,Blue);Star(x+w*.5f,y+h*.5f,h*.17f,yellow);break;
            case "ETH":Band(green,yellow,red);break;
            case "ALB":
                Band(scarlet);Shield(.5f,.5f,.244f,black);
                for(int i=0;i<2;i++)
                {
                    float dir=i==0?-1:1;
                    for(int k=0;k<4;k++)
                        Bar(.5f+dir*.042f,.44f+k*.063f,.5f+dir*(.223f-.013f*k),.24f+k*.115f,black,.069f);
                    Bar(.5f+dir*.025f,.468f,.5f+dir*.043f,.207f,black,.072f);
                    Disc(.5f+dir*.06f,.24f,.063f,black);
                    Bar(.5f,.68f,.5f+dir*.083f,.84f,black,.05f);
                }
                break;
            case "SAF":
                Band(orange,ivory,blue);
                Patch(.352f,.427f,.086f,.146f,navy);Bar(.352f,.5f,.438f,.5f,red,.027f);
                for(int i=0;i<5;i++)Patch(.453f,.394f+.041f*i,.091f,.041f,i%2==0?orange:ivory);
                Patch(.56f,.427f,.085f,.146f,green);Patch(.58f,.427f,.065f,.05f,red);
                Patch(.58f,.477f,.065f,.05f,ivory);Patch(.58f,.527f,.065f,.046f,blue);
                break;
            case "EGY":
                Band(green);Disc(.455f,.5f,.315f,ivory);Disc(.509f,.5f,.257f,green);
                Burst(.53f,.35f,.07f,ivory);Burst(.45f,.5f,.07f,ivory);Burst(.53f,.65f,.07f,ivory);break;
            case "INS":Band(red,ivory,blue);break;
            case "SIA":Band(red,ivory,navy,navy,ivory,red);break;
            case "PHI":
                Band(blue,red);Tri(At(0,0),At(.52f,.5f),At(0,1),ivory);
                Burst(.17f,.5f,.16f,gold,8,.48f);Disc(.17f,.5f,.083f,gold);
                Burst(.067f,.17f,.049f,gold);Burst(.067f,.83f,.049f,gold);Burst(.39f,.5f,.049f,gold);break;
            case "AFG":
                Vertical(black,red,green);Ring(x+w*.5f,y+h*.5f,h*.211f,ivory,.032f*h);
                Patch(.425f,.55f,.15f,.04f,ivory);Patch(.442f,.416f,.116f,.103f,ivory);
                Disc(.5f,.408f,.07f,ivory);Patch(.48f,.473f,.04f,.051f,red);break;
            case "PER":
                Band(green,ivory,red);Burst(.497f,.461f,.148f,gold,13,.73f);Lion(.491f,.482f,1.21f,orange);break;
            case "IRQ":
                Band(black,ivory,green);
                _pen.DrawColoredPolygon([At(0,0),At(.288f,.326f),At(.288f,.674f),At(0,1)],red);
                Burst(.117f,.33f,.089f,ivory,7);Burst(.117f,.67f,.089f,ivory,7);break;
            case "SAU":Band(green);Blade(.642f,ivory);Patch(.262f,.336f,.46f,.053f,ivory);break;
            case "OMA":Band(red);break;
            case "YEM":
                Band(crimson);Blade(.64f,ivory);
                for(int i=0;i<5;i++)Burst(.295f+i*.103f,.36f,.072f,ivory);break;
            case "LIB":
                Band(red,ivory,red,ivory,red,ivory,red,ivory,red,ivory,red);
                Patch(0,0,.296f,5f/11,blue);Burst(.147f,.23f,.146f,ivory);break;
            case "CHL":
                Band(ivory,red);Patch(0,0,.322f,.5f,blue);Burst(.161f,.25f,.146f,ivory);break;
            case "COL":case "ECU":
                Band(yellow,yellow,blue,red);
                if(tag=="ECU"){Shield(.5f,.502f,.19f,green);Disc(.5f,.484f,.119f,sky);Burst(.5f,.405f,.061f,gold);}
                break;
            case "VEN":
                Band(yellow,blue,red);
                for(int i=0;i<7;i++)
                {
                    float angle=Mathf.Pi*(i-3)/7;
                    Burst(.5f+.194f*Mathf.Sin(angle),.615f-.185f*Mathf.Cos(angle),.055f,ivory);
                }
                break;
            case "PRU":Vertical(red,ivory,red);break;
            case "BOL":Band(red,yellow,green);break;
            case "PAR":Band(red,ivory,blue);Disc(.5f,.5f,.125f,green);Burst(.5f,.5f,.093f,yellow);break;
            case "URG":
                Band(ivory,blue,ivory,blue,ivory,blue,ivory,blue,ivory);
                Patch(0,0,.35f,.557f,ivory);Burst(.175f,.275f,.227f,gold,16,.47f);break;
            case "CUB":
                Band(blue,ivory,blue,ivory,blue);
                Tri(At(0,0),At(.54f,.5f),At(0,1),scarlet);Burst(.178f,.5f,.164f,ivory);break;
            case "DOM":
                Band(ivory);Patch(0,0,.44f,.405f,navy);Patch(.56f,0,.44f,.405f,red);
                Patch(0,.595f,.44f,.405f,red);Patch(.56f,.595f,.44f,.405f,navy);Shield(.5f,.5f,.102f,green);break;
            case "HAI":
                Band(blue,red);Patch(.39f,.393f,.22f,.214f,ivory);Burst(.5f,.48f,.09f,green,7,.68f);break;
            case "GUA":
                Vertical(sky,ivory,sky);Disc(.5f,.5f,.131f,green);Shield(.5f,.485f,.089f,yellow);break;
            case "HON":
                Band(sky,ivory,sky);
                for(int j=0;j<4;j++)Burst(j<2?.39f:.61f,j%2==0?.422f:.578f,.057f,blue);
                Burst(.5f,.5f,.057f,blue);break;
            case "ELS":case "NIC":
                Band(tag=="ELS"?blue:sky,ivory,tag=="ELS"?blue:sky);
                Ring(x+w*.5f,y+h*.5f,h*.125f,tag=="ELS"?green:gold,h*.03f);
                Tri(At(.445f,.552f),At(.5f,.41f),At(.555f,.552f),tag=="ELS"?gold:green);break;
            case "COS":Band(navy,ivory,red,red,ivory,navy);break;
            case "PAN":
                Band(ivory);Patch(.5f,0,.5f,.5f,red);Patch(0,.5f,.5f,.5f,blue);
                Burst(.25f,.25f,.154f,blue);Burst(.75f,.75f,.154f,red);break;
            case "":Band(Dark);Icon("eye",x+w*.5f,y+h*.5f,h*.63f,Gold);break;
            default:
                Color local=Catalog.Nations.TryGetValue(tag,out var n)?new Color(n.Color):Steel;
                Band(local.Darkened(.22f),local,local.Darkened(.22f));
                if(h>=20)CenterText(x,y+h*.14f,w,tag,(int)(h*.58),White,_mono,2);else Diamond(x+w*.5f,y+h*.5f,h*.29f,ivory);
                break;
        }
    }
}

