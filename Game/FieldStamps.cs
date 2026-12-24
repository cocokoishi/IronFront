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
        (50,25),(61,25),(60,25),(71,25),(74,31),(85,31),
        (84,31),(95,31),(46,22),(57,22),(31,19),(24,19)];
    private static readonly (string Name,Color Shade)[] CounterFinishes=[
        ("home",new("324c3e")),("foe",new("682f28")),("neutral",new("324450"))];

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
                Add(tag,19,19,12,(x,y)=>Flag(tag,x,y,19,12));
                Add(tag,23,23,15,(x,y)=>Flag(tag,x,y,23,15));
            }
            foreach(var type in Simulation.UnitKinds)
                Add(type,16,20,16,(x,y)=>UnitMark(type,x+10,y+8,16,Paper));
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
