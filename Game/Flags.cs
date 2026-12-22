using Godot;
using IronFront.Core;

namespace IronFront.Game;
public partial class IronFront
{
    // Small map standards, deliberately simplified. Neutral tricolour for
    // Germany; the simulation does not use the insignia of the Nazi regime.
    private void Flag(string tag,float x,float y,float w,float h)
    {
        Color ivory=new("e6e1cc"),red=new("b63f36"),blue=new("264875"),black=new("202933"),
            green=new("467252"),yellow=new("dfb552"),orange=new("d08039"),navy=new("1e385e");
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
            case "FRA":Vertical(blue,ivory,red);break;
            case "POL":Band(ivory,red);break;
            case "ITA":Vertical(green,ivory,red);Box(x+w*.43f,y+h*.31f,w*.14f,h*.36f,red);Box(x+w*.48f,y+h*.31f,w*.04f,h*.36f,ivory);Box(x+w*.43f,y+h*.43f,w*.14f,h*.08f,ivory);break;
            case "SOV":case "PRC":Band(new Color("ad322c"));Star(x+w*.23f,y+h*.29f,h*.24f,yellow);break;
            case "USA":
                Band(ivory);
                for(int i=0;i<7;i++)Box(x,y+h*i*2/13,w,h/13,red);
                Box(x,y,w*.46f,h*7/13,blue);
                for(int i=0;i<5;i++)for(int j=0;j<3;j++)Dot(x+w*(.05f+.09f*i),y+h*(.1f+.16f*j),Math.Max(.4f,h*.028f),ivory);
                break;
            case "ENG":Union(w,h);break;
            case "RAJ":case "CAN":case "NZL":case "AST":case "MAL":
                Band(tag is "CAN" or "RAJ"?red:navy);Union(w*.52f,h*.55f);Star(x+w*.74f,y+h*.59f,h*.2f,ivory);break;
            case "CHI":
                Band(red);Box(x,y,w*.52f,h*.54f,blue);
                for(int i=0;i<12;i++)
                {
                    var d=Vector2.Up.Rotated(Mathf.Tau*i/12);
                    var sun=new Vector2(x+w*.26f,y+h*.27f);
                    _pen.DrawLine(sun+d*h*.115f,sun+d*h*.19f,ivory,Mathf.Max(.8f,h*.028f),true);
                }
                Dot(x+w*.26f,y+h*.27f,h*.096f,ivory);break;
            case "JAP":Roundel(ivory,red);break;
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
            case "":Band(Dark);Icon("eye",x+w*.5f,y+h*.5f,h*.63f,Gold);break;
            default:
                Color local=Catalog.Nations.TryGetValue(tag,out var n)?new Color(n.Color):Steel;
                Band(local.Darkened(.22f),local,local.Darkened(.22f));
                if(h>=20)CenterText(x,y+h*.14f,w,tag,(int)(h*.58),White,_mono,2);else Diamond(x+w*.5f,y+h*.5f,h*.29f,ivory);
                break;
        }
        _pen.DrawTextureRect(_grad,Rect(x,y,w,h),false,Op(Colors.White,.10f));
        Frame(x,y,w,h,Op(Black,.83f));
        Box(x+1,y+1,w-2,1,Op(White,.22f));
    }
}

