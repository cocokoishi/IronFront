using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    // Cache only paint that is independent of time, visibility and selection.
    // Counts, supply strips, hatching, routes and hit regions stay live.
    private ImageTexture? _marks;
    private readonly Dictionary<(string Art,int Width),Rect2> _markRegions=[];
    private static readonly (int W,int H)[] CounterShapes=[
        (45,23),(57,23),(54,27),(66,27),(64,27),(76,27),(68,27),(80,27),
        (82,35),(94,35),(96,35),(108,35)];
    private static readonly (string Name,Color Shade)[] CounterFinishes=[
        ("home",new("334f41")),("foe",new("702f28")),("neutral",new("304452"))];

    private bool Stamp(string art,int width,float x,float y)
    {
        if(_marks==null || !_markRegions.TryGetValue((art,width),out var area))return false;
        _pen.DrawTextureRectRegion(_marks,new(new Vector2(x,y)-new Vector2(2,2),area.Size),area);
        return true;
    }

    private void CompileFieldStamps()
    {
        if(!IsInsideTree() || Has("raw-symbols") || DisplayServer.GetName()=="headless")return;
        var surface=new SubViewport{
            Name="FieldSymbols",Size=new(1024,480),TransparentBg=true,Disable3D=true,
            HandleInputLocally=false,RenderTargetUpdateMode=SubViewport.UpdateMode.Once
        };
        AddChild(surface);
        var layer=new Node2D();surface.AddChild(layer);
        layer.Draw+=()=>
        {
            var saved=_pen;_pen=layer;
            int left=0,top=0,row=0;
            void Add(string name,int key,int w,int h,Action<int,int> paint)
            {
                if(left+w+10>1024){top+=row;left=0;row=0;}
                if(top+h+10>480)return;
                _markRegions[(name,key)]=Rect(left+2,top+2,w+6,h+7);
                paint(left+4,top+4);
                left+=w+10;row=Math.Max(row,h+11);
            }
            foreach(var (name,color) in CounterFinishes)
                foreach(var (w,h) in CounterShapes)
                    Add(name,w,w,h,(x,y)=>PaintCounter(x,y,w,h,color,Black));
            foreach(var tag in Nations.Keys)
            {
                Add(tag,16,16,10,(x,y)=>Flag(tag,x,y,16,10));
                Add(tag,21,21,14,(x,y)=>Flag(tag,x,y,21,14));
                Add(tag,25,25,16,(x,y)=>Flag(tag,x,y,25,16));
            }
            foreach(var type in Simulation.UnitKinds)
                Add(type,18,22,18,(x,y)=>UnitMark(type,x+11,y+9,18,Paper));
            foreach(int size in new[]{13,16})
                Add("port",size,20,20,(x,y)=>PortSymbol(new(x+10,y+10),size));
            foreach(int size in new[]{4,6})
                Add("city",size,16,16,(x,y)=>CityDot(x+8,y+8,size==4?4:5.6f));
            _pen=saved;
        };
        bool pending=true;
        void Finish()
        {
            if(_markRegions.Count==0)return;
            pending=false;
            RenderingServer.FramePostDraw-=Finish;
            using var pixels=surface.GetTexture().GetImage();
            surface.QueueFree();
            if(pixels==null || pixels.IsEmpty())return;
            // Subviewports hold premultiplied colours. Godot draws regular
            // textures with straight alpha. Undo the first blend exactly once.
            pixels.Convert(Image.Format.Rgba8);
            var bytes=pixels.GetData();
            for(int i=0;i<bytes.Length;i+=4)
            {
                int a=bytes[i+3];
                if(a is 0 or 255)continue;
                for(int k=i;k<i+3;k++)bytes[k]=(byte)Math.Min(255,(bytes[k]*255+a/2)/a);
            }
            using var texture=Image.CreateFromData(pixels.GetWidth(),pixels.GetHeight(),false,Image.Format.Rgba8,bytes);
            _marks=ImageTexture.CreateFromImage(texture);
            RequestRedraw();
        }
        RenderingServer.FramePostDraw+=Finish;
        TreeExiting+=()=>{if(pending)RenderingServer.FramePostDraw-=Finish;};
    }

    private void PaintCounter(float x,float y,float w,float h,Color paint,Color rim)
    {
        Box(x+2,y+3,w,h,Op(Black,.65f));
        Bevel(x,y,w,h,paint,rim);
    }
    private void CounterFace(StackMarker m,Army main,int total,float org,float hp,float supply,bool shared,bool selected,bool rally)
    {
        var rc=m.Box;
        float x=rc.Position.X,y=rc.Position.Y,w=rc.Size.X,h=rc.Size.Y;
        bool small=m.Compact,tight=h<26,moving=m.Destination>0;
        bool home=m.Country==Player,hostile=Side.Hostile(m.Country.Tag),retreat=main.Retreat!=null;
        var (finish,shade)=CounterFinishes[home?0:hostile?1:2];
        var stripe=retreat?new Color("f5a164"):rally?Blue:home?Ribbon(main.Leader):_map.Tint(m.Country.Tag);

        if(m.Places>1 || m.Troops.Length>1)
        {
            Box(x+4,y-4,w-5,5,Black);
            Box(x+5,y-3,w-7,2,m.Places>1?Brass:stripe);
        }
        if(selected || !Stamp(finish,(int)w,x,y))
            PaintCounter(x,y,w,h,selected?shade.Lightened(.17f):shade,Black);
        if(selected)
        {
            _pen.DrawRect(rc.Grow(1),Black,false,4);
            _pen.DrawRect(rc.Grow(1),Gold,false,2);
        }
        Box(x+2,y+1,w-4,2,stripe);
        int banner=tight?16:small?21:25;
        float flagX=x+(tight?3:4),flagY=y+(small?5:6);
        if(!Stamp(m.Country.Tag,banner,flagX,flagY))Flag(m.Country.Tag,flagX,flagY,banner,tight?10:small?14:16);
        if(!small)
        {
            if(retreat || rally)CenterText(x+32,y+2,22,retreat?"撤":"整",16,stripe,_bold,2);
            else if(!Stamp(main.Type,18,x+32,y+5))UnitMark(main.Type,x+43,y+14,18,Paper);
        }

        if(small && !tight && !moving && m.Places==1 && w>=68)
        {
            if(retreat || rally)CenterText(x+25,y+1,19,retreat?"撤":"整",14,stripe,_bold);
            else UnitMark(main.Type,x+34,y+12,13,Paper);
        }
        if(!tight && moving)
        {
            var arrow=new Vector2(x+(small?33:61),y+(small?12:14));
            var head=_map.Project(main.At).DirectionTo(_map.Project(m.Destination));
            var wing=head.Orthogonal();
            var tone=retreat?stripe:Blue;
            _pen.DrawLine(arrow-head*5,arrow+head*4,tone,2,true);
            Tri(arrow+head*6,arrow+wing*4-head,arrow-wing*4-head,tone);
        }
        else if(!tight && m.Places>1)
        {
            // A chevron identifies a group that will expand on click.
            Icon("next",x+32,y+12,13,Gold);
        }
        int fs=tight?14:small?16:18;
        int digits=(tight?22:25)+(total>=100?12:0);
        string text=total.ToString();
        while(fs>10 && text.Length>3 && Measure(_mono,fs,text)>digits)fs--;
        float cy=y+(tight?10:small?12:14);
        CenterText(x+w-digits-2,cy-_mono.GetHeight(fs)*.5f,digits,text,fs,White,_mono,2);
        if(shared)
        {
            Box(x+2,y+h-(small?6:10),w-4,small?5:9,Black);
            Box(x+3,y+h-5,(w-6)*Math.Clamp(org,0,1),3,supply<.4?Red:Green);
            if(!small)Box(x+3,y+h-9,(w-6)*Math.Clamp(hp,0,1),3,Gold);
            if(supply<.4f){Dot(x+2,y+3,5,Rust);CenterText(x-4,y-6,12,"!",13,White,_bold);}
        }
        else
        {
            // Hatching means no readiness report, not zero strength.
            float band=small?5:9;
            Box(x+2,y+h-1-band,w-4,band,Ink);
            for(float i=3;i<w-2-band;i+=7)Stroke(x+i,y+h-2,x+i+band-2,y+h-band,Muted,1);
        }
    }

    private void PortSymbol(Vector2 at,float size)
    {
        Icon("navy",at.X+1,at.Y+1,size+1,Op(Black,.86f));
        Icon("navy",at.X,at.Y,size,Op(Paper,.79f));
    }
    private void CityDot(float x,float y,float r)
    {
        Dot(x+1,y+1,r+1.1f,Op(Black,.46f));
        Dot(x,y,r,Paper);Dot(x,y+.55f,r-.78f,Black);
        Dot(x-.8f,y-1,r*.57f,Steel);Dot(x-1.25f,y-1.65f,r*.29f,White);
    }
}
