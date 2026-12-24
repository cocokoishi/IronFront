using Godot;
using IronFront.Core;

namespace IronFront.Game;
public partial class IronFront
{
    // The map can show hundreds of small standards at once. Render the
    // geometry once, share one mipmapped sheet and keep the final rim crisp
    // at the actual counter size. A headless server needs no render target.
    private ImageTexture? _colours;
    private readonly Dictionary<string,Rect2> _stamps=new();

    private void CompileStandards()
    {
        if(DisplayServer.GetName()=="headless")return;
        const int cols=10,w=160,h=100,pad=6;
        var tags=Catalog.Nations.Keys.ToArray();
        var sheet=new SubViewport
        {
            Name="RegimentalColours",Disable3D=true,HandleInputLocally=false,
            Size=new((w+2*pad)*cols,(h+2*pad)*((tags.Length+cols-1)/cols)),
            RenderTargetUpdateMode=SubViewport.UpdateMode.Once
        };
        AddChild(sheet);
        var source=new Node2D();
        sheet.AddChild(source);
        source.Draw+=()=>
        {
            var previous=_pen;
            _pen=source;
            for(int i=0;i<tags.Length;i++)
            {
                int x=pad+(w+2*pad)*(i%cols),y=pad+(h+2*pad)*(i/cols);
                _stamps[tags[i]]=Rect(x,y,w,h);
                PaintStandard(tags[i],x,y,w,h);
            }
            _pen=previous;
        };
        bool pending=true;
        void Finish()
        {
            if(_stamps.Count==0)return;
            pending=false;
            RenderingServer.FramePostDraw-=Finish;
            using var pixels=sheet.GetTexture().GetImage();
            if(pixels!=null && !pixels.IsEmpty())
            {
                pixels.GenerateMipmaps();
                _colours=ImageTexture.CreateFromImage(pixels);
                Callable.From(CompileFieldStamps).CallDeferred();
            }
            sheet.QueueFree();
            RequestRedraw();
        }
        RenderingServer.FramePostDraw+=Finish;
        TreeExiting+=()=>{if(pending)RenderingServer.FramePostDraw-=Finish;};
    }

    private void Flag(string tag,float x,float y,float w,float h)
    {
        if(_colours!=null && _stamps.TryGetValue(tag,out var region))
            _pen.DrawTextureRectRegion(_colours,Rect(x,y,w,h),region);
        else PaintStandard(tag,x,y,w,h);
        _pen.DrawTextureRect(_grad,Rect(x,y,w,h),false,Op(Colors.White,.10f));
        Frame(x,y,w,h,Op(Black,.83f));
        Box(x+1,y+1,w-2,1,Op(White,.22f));
        // Shared national colours remain recognizable. This is a command
        // identifier worn on the counter, not a historical national ensign.
        string badge=tag switch
        {
            "SHX"=>"晋","GXC"=>"桂","YUN"=>"滇","XSM"=>"青","NIN"=>"宁","YUE"=>"粤","SIC"=>"川",_=>""
        };
        if(badge=="")return;
        float edge=Math.Min(Math.Max(16,h*.48f),Math.Min(h*.8f,31));
        float lx=x+w-edge,top=y+h-edge;
        var ink=new Color(Catalog.Nations[tag].Color);
        Box(lx,top,edge,edge,ink.Darkened(.64f));
        Box(lx,top,edge,1.5f,ink.Lightened(.32f));Box(lx,top,1.5f,edge,ink.Lightened(.32f));
        if(h>=18)
        {
            int font=(int)MathF.Floor(edge*.76f);
            CenterText(lx+1,top+(edge-_bold.GetHeight(font))*.5f,edge-1,badge,font,Paper,_bold);
        }
        else Diamond(lx+edge*.5f,top+edge*.5f,edge*.33f,ink.Lightened(.37f));
    }
}
