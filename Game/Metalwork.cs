using Godot;
namespace IronFront.Game;

public partial class IronFront
{
    private Texture2D _finish=null!;
    private enum Finish { Enamel, Steel, Brass, Leather, Cloth, Paper }

    // Each finish occupies one square. Sample away from the gutters and keep
    // the texture scale stable on narrow strips and on large desktop panels.
    private void Face(Finish kind,float x,float y,float w,float h,float opacity,Color? tint=null)
    {
        if(w<1 || h<1)return;
        int cell=(int)kind;
        float u=cell%3*512+11,v=cell/3*512+11;
        float sw=Math.Min(490,Math.Max(15,w*1.28f)),sh=Math.Min(490,Math.Max(15,h*1.28f));
        float dx=((int)Math.Abs(x*31+y*13)%397)/397f,dy=((int)Math.Abs(y*19+x*7)%281)/281f;
        _pen.DrawTextureRectRegion(_finish,Rect(x,y,w,h),Rect(u+dx*(490-sw),v+dy*(490-sh),sw,sh),Op(tint??Colors.White,opacity));
    }

    private void Chamfer(float x,float y,float w,float h,Color color,int size=2)
    {
        if(w<=size*2 || h<=size*2){Box(x,y,w,h,color);return;}
        Box(x+size,y,w-size*2,h,color);
        Box(x,y+size,size,h-2*size,color);Box(x+w-size,y+size,size,h-2*size,color);
        if(size>=2)
        {
            Box(x+1,y+1,size-1,size-1,color);Box(x+w-size,y+1,size-1,size-1,color);
            Box(x+1,y+h-size,size-1,size-1,color);Box(x+w-size,y+h-size,size-1,size-1,color);
        }
    }

    private void SwitchFace(float x,float y,float w,float h,bool live,bool active,bool hover,Color? accent=null)
    {
        x=Mathf.Round(x);y=Mathf.Round(y);w=Mathf.Round(w);h=Mathf.Round(h);
        Color shade=!live?new("20241f"):active?accent??new Color("52633e"):new("40463f");
        if(hover && live)shade=shade.Lightened(active?.11f:.095f);
        var rim=hover && live?Gold:active?new Color("ae9666"):live?new Color("65685b"):new Color("3a403a");
        if(h<22 || w<22){Bevel(x,y,w,h,shade,rim,active);return;}
        Chamfer(x,y+2,w,h,Op(Black,.62f));
        Chamfer(x,y,w,h,Black);Chamfer(x+1,y+1,w-2,h-2,rim);
        Chamfer(x+2,y+2,w-4,h-4,shade,1);
        if(w>35)Face(active?Finish.Enamel:Finish.Steel,x+3,y+3,w-6,h-7,!live?.065f:active?.17f:.15f);
        var rc=Rect(x+2,y+2,w-4,h-5);
        _pen.DrawTextureRect(_edge,rc,false,Op(White,active?.27f:.095f));
        _pen.DrawTextureRect(_bottom,rc,false,Op(White,active?.08f:.35f));
        Box(x+3,y+2,w-6,1,active?Op(Black,.66f):Op(White,live?.34f:.09f));
        Box(x+2,y+3,1,h-7,active?Op(Black,.35f):Op(White,live?.14f:.07f));
        Box(x+w-3,y+3,1,h-6,Op(Black,.38f));
        Box(x+2,y+h-4,w-4,2,active?Op(Gold,.27f):Op(Black,.49f));
        if(active && w>65)
        {
            var amber=hover?new Color("f7d881"):new Color("dcb663");
            Box(x+6,y+h-4,w-12,1,Op(amber,.94f));
        }
    }

    private void PanelRail(float x,float y,float w,float h,bool inset=false)
    {
        var dark=new Color("171c19");
        var light=inset?new Color("676653"):new Color("898373");
        Frame(x,y,w,h,Black,2);
        Frame(x+1,y+1,w-2,h-2,dark);
        Box(x+2,y+2,w-4,1,light);
        Box(x+2,y+3,1,h-5,Op(light,.76f));
        Box(x+3,y+h-3,w-5,1,Op(Black,.91f));
        Box(x+w-3,y+2,1,h-4,Op(Black,.91f));
        if(inset)return;
        Frame(x+5,y+5,w-10,h-10,Op(Black,.91f));
        Frame(x+6,y+6,w-12,h-12,Op(Copper,.34f));
        foreach(float sx in new[]{x+6,x+w-6})
        foreach(float sy in new[]{y+6,y+h-6})Bolt(sx,sy);
    }

    private void Dashboard(float x,float y,float w,float h,Color tint,bool screws=false)
    {
        Box(x+2,y+3,w,h,Op(Black,.48f));
        Box(x,y,w,h,tint);
        Face(Finish.Steel,x+2,y+2,w-4,h-4,.24f);
        _pen.DrawTextureRect(_grad,Rect(x+2,y+2,w-4,h-4),false,Op(White,.058f));
        _pen.DrawTextureRect(_bottom,Rect(x+2,y+2,w-4,h-4),false,Op(White,.33f));
        PanelRail(x,y,w,h,true);
        if(!screws)return;
        Bolt(x+8,y+8);Bolt(x+8,y+h-9);
        Bolt(x+w-9,y+8);Bolt(x+w-9,y+h-9);
    }

    private void Lamp(float x,float y,Color tone,bool on)
    {
        Dot(x,y+1,5,Op(White,.22f));Dot(x,y,5,Black);
        if(on)Dot(x,y,7,Op(tone,.13f));
        Dot(x,y,3.6f,on?tone:tone.Darkened(.66f));
        Dot(x-.7f,y-.8f,1.45f,Op(White,on?.70f:.22f));
    }
}
