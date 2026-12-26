using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private static readonly Color Paper=new("ede4cc"), Brass=new("c0a370"), Gold=new("e6c581"),
        White=new("f5f1e5"), Muted=new("b4baab"), Dim=new("8c988b"), Green=new("abd190"), Red=new("f78d71"),
        Blue=new("a0ccde"), Gun=new("313933"), Steel=new("4d574d"), Ink=new("171d1a"),
        Dark=new("111614"), Shade=new("0c100e"), Line=new("535c51"), Olive=new("526542"),
        BoardInk=new("1e2420"), Black=new("080b09"), Rust=new("a7493a"), Tan=new("d8caab");
    private Font _zh=null!,_bold=null!,_display=null!,_mono=null!,_serif=null!;
    private Texture2D _cover=null!,_press=null!,_insignia=null!,_grain=null!,_grad=null!,_wash=null!,_edge=null!,_bottom=null!;
    private Texture2D[] _sheets=[];
    private Texture2D Sheet(int photo)=>_sheets[Math.Clamp(photo/12,0,_sheets.Length-1)];
    private readonly List<Hit> _hits=[];
    private int _hoverIndex=-1;
    private Vector2 _pointer=new(-99,-99);
    private sealed record Hit(Rect2 Rect,string Label,Action? Left,Action? Right,string Hint,int Tile=0,int[]? Units=null,int Battle=0,StageGrip? Stage=null);
    private static Color Op(Color c,float alpha)=>new(c,alpha);
    private static Color ColorOf(string hex)=>new(hex);
    private static Rect2 Rect(float x,float y,float w,float h)=>new(x,y,w,h);
    private const float WidthUI=1600,HeightUI=900;
    private static readonly Rect2 Full=new(0,0,WidthUI,HeightUI);

    private void LoadArt()
    {
        var face=GD.Load<FontFile>("res://Assets/Type/NotoSansSC.ttf");
        _zh=new FontVariation { BaseFont=face,VariationEmbolden=.48f };
        _bold=new FontVariation { BaseFont=face,VariationEmbolden=.94f };
        _mono=GD.Load<FontFile>("res://Assets/Type/IBMPlexMono-Medium.ttf");
        _display=GD.Load<FontFile>("res://Assets/Type/BarlowCondensed-Bold.ttf");
        _serif=GD.Load<FontFile>("res://Assets/Type/Cinzel.ttf");
        _technical=[GD.Load<Texture2D>("res://Assets/Art/Foundry.png"),GD.Load<Texture2D>("res://Assets/Art/Admiralty.png")];
        _finish=GD.Load<Texture2D>("res://Assets/Art/Forgings.png");
        _brassIcons=GD.Load<Texture2D>("res://Assets/Art/Brass.png");
        _officers=[GD.Load<Texture2D>("res://Assets/Art/Cadre.png"),GD.Load<Texture2D>("res://Assets/Art/StaffEast.png")];
        _cover=GD.Load<Texture2D>("res://Assets/Art/Valley.png");
        _press=GD.Load<Texture2D>("res://Assets/Art/Press.png");
        _sheets=[_press,GD.Load<Texture2D>("res://Assets/Art/Civic.png"),GD.Load<Texture2D>("res://Assets/Art/Routes.png"),GD.Load<Texture2D>("res://Assets/Art/Maritime.png"),GD.Load<Texture2D>("res://Assets/Art/Stations.png")];
        _insignia=GD.Load<Texture2D>("res://Assets/Art/Insignia.svg");
        _grad=Gradient(false,Colors.White,new Color(0,0,0,.4f));
        _wash=Gradient(true,new Color("0b141af8"),new Color("0b141a00"));
        _edge=Gradient(false,new Color("081014df"),new Color("08101400"));
        _bottom=Gradient(false,new Color("08101400"),new Color("081014df"));
        var random=new Random(1918);
        using var img=Image.CreateEmpty(128,128,false,Image.Format.Rgba8);
        for(int y=0;y<128;y++)
            for(int x=0;x<128;x++)
            {
                float color=(float)random.NextDouble();
                img.SetPixel(x,y,new Color(color,color,color,1));
            }
        _grain=ImageTexture.CreateFromImage(img);
        TextureRepeat=TextureRepeatEnum.Disabled;
    }
    private Texture2D Gradient(bool horizontal,Color from,Color to) => new GradientTexture2D {
        Width=horizontal?256:2, Height=horizontal?2:256,FillFrom=Vector2.Zero,FillTo=horizontal?Vector2.Right:Vector2.Down,
        Gradient=new Gradient{ Colors=[from,to], Offsets=[0f,1f] }};
    private void Box(float x,float y,float w,float h,Color c)
    {
        if(w>0 && h>0)_pen.DrawRect(Rect(x,y,w,h),c);
    }
    private void Frame(float x,float y,float w,float h,Color c,float line=1)
        =>_pen.DrawRect(Rect(x,y,w,h),c,false,line);
    private void Stroke(float x,float y,float a,float b,Color color,float w=1.4f)
        =>_pen.DrawLine(new(x,y),new(a,b),color,w,true);
    private void Dot(float x,float y,float r,Color c)=>_pen.DrawCircle(new(x,y),r,c,true,-1,true);
    private void Ring(float x,float y,float r,Color c,float line=1.5f)=>_pen.DrawArc(new(x,y),r,0,Mathf.Tau,36,c,line,true);
    private void Tri(Vector2 a,Vector2 b,Vector2 c,Color color)=>_pen.DrawColoredPolygon([a,b,c],color);
    private void Diamond(float x,float y,float r,Color color)=>_pen.DrawColoredPolygon([new Vector2(x,y-r),new Vector2(x+r,y),new Vector2(x,y+r),new Vector2(x-r,y)],color);
    private void Star(float x,float y,float radius,Color col)
    {
        Vector2[] p=new Vector2[10];
        for(int i=0;i<10;i++)p[i]=new Vector2(x,y)+Vector2.Up.Rotated(i*Mathf.Pi/5)*(radius*(i%2==0?1:.43f));
        _pen.DrawColoredPolygon(p,col);
    }
    private void Rule(float x,float y,float width)
    {
        Box(x,y,width,1,Op(Black,.82f));Box(x,y+1,width,1,Op(Line,.63f));
    }
    private void Bevel(float x,float y,float w,float h,Color color,Color? border=null,bool down=false)
    {
        Box(x,y,w,h,color);
        _pen.DrawTextureRect(_grad,Rect(x+1,y+1,w-2,h-2),false,Op(Colors.White,down?.026f:.082f));
        Frame(x,y,w,h,border??Black);
        Box(x+1,y+1,w-2,1,down?Op(Black,.59f):Op(White,.18f));
        Box(x+1,y+2,1,h-3,Op(White,.07f));
        Box(x+1,y+h-2,w-2,1,Op(Black,.42f));
    }
    private void Plate(float x,float y,float w,float h,bool outline=true)
    {
        Box(x+5,y+7,w,h,Op(Black,.37f));
        Box(x+2,y+3,w,h,Op(Black,.44f));
        Box(x,y,w,h,BoardInk);
        Face(Finish.Leather,x+2,y+2,w-4,h-4,.18f);
        _pen.DrawTextureRect(_edge,Rect(x+2,y+2,w-4,h-4),false,Op(White,.27f));
        if(outline)PanelRail(x,y,w,h);
        else Frame(x,y,w,h,Black);
    }

    private static float Measure(Font f,int size,string s)=>f.GetStringSize(s,HorizontalAlignment.Left,-1,size).X;
    private string Fit(Font f,int fs,string s,float w)
    {
        if(w<=0 || Measure(f,fs,s)<=w)return s;
        int lo=0,hi=s.Length;
        while(lo<hi)
        {
            int m=(lo+hi+1)/2;
            if(Measure(f,fs,s[..m]+"…")<=w)lo=m;else hi=m-1;
        }
        return lo>0?s[..lo]+"…":"";
    }
    private void LabelAt(float x,float y,string text,int size,Color color,float width=0,Font? f=null,
        HorizontalAlignment align=HorizontalAlignment.Left,int outline=0)
    {
        if(string.IsNullOrEmpty(text))return;
        var use=f??_zh;
        if(width>0)text=Fit(use,size,text,width);
        Vector2 pt=new(Mathf.Round(x),Mathf.Round(y+use.GetAscent(size)));
        float span=width>0?width:-1;
        if(outline>0)_pen.DrawStringOutline(use,pt,text,align,span,size,outline,Op(Black,.88f));
        _pen.DrawString(use,pt,text,align,span,size,color);
    }
    private void CenterText(float x,float y,float w,string s,int fs,Color c,Font? f=null,int stroke=0)
        =>LabelAt(x,y,s,fs,c,w,f,HorizontalAlignment.Center,stroke);
    private void Right(float right,float y,string s,int fs,Color c,Font? f=null,float max=300)
        =>LabelAt(right-max,y,s,fs,c,max,f,HorizontalAlignment.Right);
    private void Cap(float x,float y,string text,Color? col=null,int size=14,float width=0)
        =>LabelAt(x,y,text,size,col??Brass,width,_mono);
    private void Small(float x,float y,string s,Color? c=null,float w=0)=>LabelAt(x,y,s,15,c??Muted,w);
    // Keep dates, percentages and number groups together at a Chinese
    // line break. A single long token may still span two lines.
    private static int WordBoundary(string source,int length)
    {
        static bool Numeric(char c)=>char.IsAsciiDigit(c) || c is '-' or '.' or ',' or '+' or '%';
        if(length<2 || length>=source.Length)return length;
        int n=length;
        if(char.IsLowSurrogate(source[n]))n--;
        if(n>1 && "，。；、！？）”%：」】".Contains(source[n]))n--;
        if(n>1 && "《「（【“".Contains(source[n-1]))n--;
        if(n<=1)return length;
        if(Numeric(source[n]) && Numeric(source[n-1]) || "万人艘座辆点师天个架年".Contains(source[n]) &&
            char.IsAsciiDigit(source[n-1]))
        {
            int start=n;
            while(start>0 && Numeric(source[start-1]))start--;
            if(start>0 && start>=length/3)return start;
        }
        if(char.IsAsciiLetter(source[n]) && char.IsAsciiLetter(source[n-1]))
        {
            int start=n;
            while(start>0 && char.IsAsciiLetter(source[start-1]))start--;
            if(start>0 && start>=length/2)return start;
        }
        return n;
    }

    private float Para(float x,float y,float width,string source,int fs,Color color,int lines=5,int extra=7,Font? font=null)
    {
        var f=font??_zh;
        int count=0;
        foreach(string block in source.Split('\n'))
        {
            string remain=block;
            while(remain.Length>0 && count<lines)
            {
                int n=Math.Min(remain.Length,(int)(width/fs)+2);
                while(n<remain.Length && n<200 && Measure(f,fs,remain[..(n+1)])<width)n++;
                while(n>1 && Measure(f,fs,remain[..n])>width)n--;
                n=WordBoundary(remain,n);
                string text=count==lines-1 && n<remain.Length?remain[..Math.Max(1,n-1)]+"…":remain[..n];
                LabelAt(x,y,text,fs,color,width,f);
                y+=fs+extra;
                count++;remain=remain[n..].TrimStart();
            }
        }
        return y;
    }
    private void Meter(float x,float y,float w,float h,double value,Color c)
    {
        Box(x,y,w,h,Black);
        Box(x+1,y+1,w-2,h-2,Op(Steel,.61f));
        float bar=(w-2)*(float)Math.Clamp(value,0,1);
        Box(x+1,y+1,bar,h-2,c);
        Box(x+1,y+1,bar,1,Op(White,.2f));
    }
    private bool HitArea(Rect2 rect,string label,Action? action=null,string hint="",Action? secondary=null,int tile=0,int[]? units=null,int battle=0,StageGrip? stage=null)
    {
        rect.Position+=_hitShift;
        _targets.Add(new Hit(rect,label,action,secondary,hint,tile,units,battle,stage));
        return rect.HasPoint(_pointer);
    }
    private int HitAt(Vector2 point)
    {
        // Keep the painted order (HUD last). The corners of a circular
        // contact seal remain usable ground, not an invisible square.
        for(int i=_hits.Count-1;i>=0;i--)
        {
            var hit=_hits[i];
            if(!hit.Rect.HasPoint(point))continue;
            if(hit.Battle>0 && point.DistanceSquaredTo(hit.Rect.GetCenter())>hit.Rect.Size.X*hit.Rect.Size.X*.25f)continue;
            return i;
        }
        return -1;
    }
    private bool Button(float x,float y,float w,float h,string text,Action? action,
        string tip="",bool active=false,string glyph="",int size=17,Color? accent=null,Action? secondary=null)
    {
        bool over=HitArea(Rect(x,y,w,h),text,action,tip,secondary);
        bool live=action!=null;
        SwitchFace(x,y,w,h,live,active,over,accent);
        Color textInk=!live?Dim:active?Paper:over?Gold:White;
        float offset=glyph==""?0:21;
        if(glyph!="")
        {
            Icon(glyph,x+(w>58?18:w/2),y+h*.5f,Math.Min(h*.57f,22),active?Gold:textInk);
            if(text=="")return over;
        }
        float top=y+(h-_zh.GetHeight(size))*.5f-1;
        CenterText(x+3+offset,top,w-6-offset,text,size,textInk,active?_bold:_zh);
        return over;
    }
    private void Section(float x,float y,float width,string title,string tail="")
    {
        Box(x,y+3,3,17,Brass);
        LabelAt(x+11,y-2,title,16,Gold,width-12,_bold);
        if(tail!="")Right(x+width,y,tail,14,Muted,_mono);
        Rule(x,y+26,width);
    }
    private void Icon(string name,float x,float y,float size,Color c)
    {
        float s=size/24f;
        Vector2 V(float a,float b)=>new(x+(a-12)*s,y+(b-12)*s);
        void L(float ax,float ay,float bx,float by,float line=1.8f)=>_pen.DrawLine(V(ax,ay),V(bx,by),c,Math.Max(1.1f,s*line),true);
        void B(float ax,float ay,float w,float h)=>_pen.DrawRect(new Rect2(V(ax,ay),new Vector2(w*s,h*s)),c);
        void O(float a,float b,float r)=>_pen.DrawArc(V(a,b),r*s,0,Mathf.Tau,24,c,Math.Max(1.3f,s*1.8f),true);
        void T(float a,float b,float d,float e,float u,float v)=>Tri(V(a,b),V(d,e),V(u,v),c);
        switch(name)
        {
            case "truck":
                B(1,5,13,11);B(14,9,6,2);L(19,10,22,14,2);B(14,14,9,3);
                O(6,18.5f,2.5f);O(18,18.5f,2.5f);break;
            case "policy":
                T(1,8,12,1,23,8);B(2,20,20,2);B(4,17,16,2);for(int i=0;i<4;i++)B(5+i*4,9,2,7);break;
            case "factory":
                B(2,11,20,3);B(2,20,20,2);B(2,13,3,7);B(19,13,3,7);B(16,2,4,11);
                T(1,12,9,6,9,12);T(8,12,16,6,16,12);B(7,15,3,3);B(13,15,3,3);break;
            case "build":
                L(4,21,17,6,4);L(12,3,21,11,4);L(14,2,23,10);L(4,4,20,21,2);L(2,6,6,2,3);break;
            case "science":
                L(8,2,16,2);L(10,3,10,9);L(14,3,14,9);L(10,9,3,21);L(14,9,21,21);
                L(3,21,21,21);L(6,16,18,16);O(13,13,1);B(6,18,12,2);break;
            case "world":
                O(12,12,10);L(2,12,22,12);L(4,6,20,6,1.2f);L(4,18,20,18,1.2f);
                _pen.DrawArc(V(12,12),10*s,0,Mathf.Tau,24,c,1,true);
                L(12,2,8,8);L(8,8,8,16);L(8,16,12,22);L(12,2,16,8);L(16,8,16,16);L(16,16,12,22);break;
            case "army":
                T(2,4,6,5,5,9);L(4,6,19,21,2.9f);L(13,20,20,13);T(22,4,18,5,19,9);
                L(20,6,5,21,2.9f);L(11,20,4,13);break;
            case "person":
                Dot(x,y-5*s,4.9f*s,c);B(5,15,14,7);T(1,22,5,15,6,22);T(23,22,19,15,18,22);B(8,12,8,5);break;
            case "navy":
                O(12,4,2.5f);L(12,7,12,21,2.6f);L(5,9,19,9);L(12,21,3,16,2.4f);L(12,21,21,16,2.4f);T(1,12,7,16,2,18);T(23,12,17,16,22,18);break;
            case "air":
                T(12,0,14,9,10,9);B(10,7,4,13);T(1,14,11,7,11,12);T(23,14,13,7,13,12);T(6,22,12,17,18,22);break;
            case "fuel":
                T(12,1,5,14,19,14);_pen.DrawCircle(V(12,15),7*s,c);break;
            case "shield":
                L(3,3,12,2);L(12,2,21,3);L(3,3,4,16);L(21,3,20,16);L(4,16,12,22);L(20,16,12,22);T(12,6,16,13,8,13);B(10,13,4,3);break;
            case "trade":
                L(1,7,21,7,2.8f);T(16,2,23,7,16,12);L(3,17,23,17,2.8f);T(8,12,1,17,8,22);break;
            case "news":
                Frame(x-size*.44f,y-size*.38f,size*.88f,size*.76f,c,1.6f);B(4,6,16,2);B(4,10,7,6);
                L(13,11,20,11);L(13,15,20,15);L(4,18,20,18);break;
            case "flag":L(4,2,4,23,2.5f);B(6,3,10,10);B(13,6,9,10);break;
            case "gear":
                O(12,12,7.3f);O(12,12,2.65f);for(int i=0;i<8;i++){var r=Vector2.Right.Rotated(i*Mathf.Pi/4);_pen.DrawLine(new Vector2(x,y)+r*7*s,new Vector2(x,y)+r*11*s,c,3*s);}break;
            case "list":
                for(int n=0;n<3;n++){B(2,4+6*n,3,3);B(8,4+6*n,14-4*n,2);}
                break;
            case "target":O(12,12,7.5f);O(12,12,2.5f);L(12,0,12,6);L(12,18,12,24);L(0,12,6,12);L(18,12,24,12);break;
            case "plus":B(3,10,18,3);B(10,3,3,18);break;
            case "minus":B(3,10,18,3);break;
            case "play":T(6,2,21,12,6,22);break;
            case "pause":B(5,3,5,18);B(14,3,5,18);break;
            case "next":L(7,3,16,12,2.5f);L(16,12,7,21,2.5f);break;
            case "prev":L(16,3,7,12,2.5f);L(7,12,16,21,2.5f);break;
            case "close":L(4,4,20,20,2.4f);L(4,20,20,4,2.4f);break;
            case "search":O(9,9,6.5f);L(14,14,22,22,3);break;
            case "check":L(2,13,9,20,3);L(9,20,22,4,3);break;
            case "globe":O(12,12,9.5f);T(8,4,17,8,5,10);T(6,9,15,12,11,20);T(18,9,14,10,18,15);break;
            case "tank":
                B(2,14,20,6);B(5,9,13,4);B(9,5,6,4);L(13,7,23,5,2.5f);break;
            case "alert":T(12,1,23,21,1,21);Box(x-s,y-4*s,2*s,7*s,Ink);Box(x-s,y+5*s,2*s,2*s,Ink);break;
            case "console":L(3,4,11,12);L(11,12,3,20);L(12,20,22,20);break;
            case "eye":L(1,12,7,6);L(7,6,17,6);L(17,6,23,12);L(23,12,17,18);L(17,18,7,18);L(7,18,1,12);O(12,12,3);break;
            default: Star(x,y,size*.52f,c);break;
        }
    }
}

