using Godot;
using IronFront.Core;
using System.IO.Compression;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

// The map is an actual orthographic 3D scene in a separately cached viewport.
// The 2D overlay can redraw independently, even on a software-only machine.
public sealed class WarTable
{
    public const float ScreenW=1600, ScreenH=900;
    public static readonly Vector2 ScreenMid=new(ScreenW/2,ScreenH/2);
    public static readonly string[] Modes=["政区","地形","阵营","补给","工业","战线","空域","资源","海区"];
    public readonly SubViewport View;
    public readonly Camera3D Camera;
    public readonly Node3D Board;
    private readonly ShaderMaterial _terrain;
    private readonly byte[] _ids,_height;
    private readonly ImageTexture _palette;
    private readonly ImageTexture _waters;
    private readonly Dictionary<(int,int,int),MeshInstance3D> _tiles=[];
    private readonly Dictionary<string,Color> _tints=[];
    private readonly Dictionary<string,byte> _nationIds=[];
    private readonly HashSet<(int,int,int)> _visible=[];
    private float _sin,_cos;
    private Vector2 _capturedCenter;
    public Vector2 CapturedCenter=>_capturedCenter;
    private float _capturedZoom, _capturedTilt;
    private int _capturedSelection;
    private bool _repaint;
    private Vector2 _panDirection;
    private const float Apron=1.28f;
    // Parallel camera motion is an exact translation for an orthographic lens.
    // Keep extra terrain around the viewport and only re-render when it runs out.
    public Rect2 Source
    {
        get
        {
            float scale=View.Size.X/(ScreenW*Apron);
            var offset=(Center-_capturedCenter)*(_capturedZoom*scale);
            offset.Y*=_sin;
            var size=new Vector2(ScreenW,ScreenH)*(scale*_capturedZoom/Zoom);
            return new Rect2((Vector2)View.Size*.5f+offset-size*.5f,size);
        }
    }
    public bool NeedsRender()
    {
        if(!Software || _repaint || _capturedZoom<=0 || _capturedTilt!=Tilt || Selected!=_capturedSelection)return true;
        var rect=Source;
        return rect.Position.X<0 || rect.Position.Y<0 || rect.End.X>View.Size.X || rect.End.Y>View.Size.Y ||
            Zoom/_capturedZoom>1.22f || Zoom/_capturedZoom<.83f;
    }
    public void Invalidate(){Dirty=_repaint=true;}
    private const int Cell=512;
    private const int HeightW=4097;
    public Vector2 Center=new(4370,1114);
    public float Zoom=1.44f,Tilt=59;
    public int Mode,Selected=-1;
    public bool Dirty=true;
    public bool Software;
    public int VisibleTiles=>_visible.Count;
    public int DrawCount {get;private set;}
    public int Quality;
    public Texture2D Texture=>View.GetTexture();
    private static byte[] Bytes(string name,int length)
    {
        using var stream=typeof(WarTable).Assembly.GetManifestResourceStream(name+".bin")!;
        using var z=new GZipStream(stream,CompressionMode.Decompress);
        byte[] result=new byte[length];
        z.ReadExactly(result);
        return result;
    }

    private static ImageTexture DataTexture(int w,int h,byte[] bytes)
    {
        using var raw=Image.CreateFromData(w,h,false,Image.Format.Rg8,bytes);
        return ImageTexture.CreateFromImage(raw);
    }

    private const int PaletteWidth=1024,PaletteRows=32,SeaStart=32640;
    // Pack both distance fields with the 16-bit picking index. Opposite
    // signs across a boundary allow subpixel contour reconstruction.
    private static ImageTexture AtlasTexture(byte[] ids,byte[] edges)
    {
        byte[] distance=Bytes("Insets",Width*Height*2);
        byte[] texels=new byte[Width*Height*4];
        for(int i=0;i<ids.Length;i+=2)
        {
            int other=edges[i*2]+(edges[i*2+1]<<8);
            int self=ids[i]+(ids[i+1]<<8);
            texels[2*i]=ids[i];texels[2*i+1]=ids[i+1];
            texels[2*i+2]=(byte)(128+(self>other?4:-4)*distance[i]);
            texels[2*i+3]=(byte)(8*distance[i+1]);
        }
        using var image=Image.CreateFromData(Width,Height,false,Image.Format.Rgba8,texels);
        return ImageTexture.CreateFromImage(image);
    }

    public WarTable(Node parent)
    {
        string adapter=RenderingServer.GetVideoAdapterName().ToLowerInvariant();
        Software=adapter.Contains("llvmpipe")||adapter.Contains("softpipe")||adapter==""||adapter.Contains("software");
        Quality=Software?1:2;
        byte sequence=1;
        foreach(var n in Nations.Values)
        {
            _tints[n.Tag]=new Color(n.Color);
            _nationIds[n.Tag]=sequence++;
        }
        View=new SubViewport {
            Name="TacticalViewport", OwnWorld3D=true, Size=new Vector2I(1280,720),
            RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled,
            RenderTargetClearMode=SubViewport.ClearMode.Always,
            TransparentBg=false,Msaa3D=Viewport.Msaa.Disabled,HandleInputLocally=false
        };
        parent.AddChild(View);
        Board=new Node3D{Name="ReliefAndModels"};
        View.AddChild(Board);
        Camera=new Camera3D{Name="SurveyCamera",Projection=Camera3D.ProjectionType.Orthogonal,Near=1,Far=36000,
            KeepAspect=Camera3D.KeepAspectEnum.Height};
        View.AddChild(Camera);
        Camera.MakeCurrent();
        Camera.Environment=new Godot.Environment {
            BackgroundMode=Godot.Environment.BGMode.Color, BackgroundColor=new Color("0c2245"),
            AmbientLightSource=Godot.Environment.AmbientSource.Color, AmbientLightColor=new Color("ebe8da"),
            AmbientLightEnergy=.6f };
        var sun=new DirectionalLight3D{LightColor=new Color("ffe1b4"),LightEnergy=1.1f,ShadowEnabled=false,
            RotationDegrees=new Vector3(-55,-36,5)};
        Board.AddChild(sun);
        _height=Bytes("Height",HeightW*2305);
        _ids=Bytes("Territory",Width*Height*2);
        _palette=ImageTexture.CreateFromImage(Image.CreateEmpty(PaletteWidth,PaletteRows*3,false,Image.Format.Rgba8));
        _terrain=new ShaderMaterial{Shader=GD.Load<Shader>("res://Game/Terrain.gdshader")};
        var boundaries=Bytes("Boundaries",Width*Height*4);
        _terrain.SetShaderParameter("atlas",AtlasTexture(_ids,boundaries));
        _terrain.SetShaderParameter("surface_data",DataTexture(Width,Height,Bytes("Surface",Width*Height*2)));
        // Two 16-bit neighbors per texel. No territory geometry is baked
        // into the political colors.
        using var edges=Image.CreateFromData(Width,Height,false,Image.Format.Rgba8,boundaries);
        _terrain.SetShaderParameter("frontiers",ImageTexture.CreateFromImage(edges));
        _waters=DataTexture(4096,2304,Bytes("Oceans",4096*2304*2));
        _terrain.SetShaderParameter("sea_zones",_waters);
        _terrain.SetShaderParameter("ink",_palette);
        Orient();
    }

    public void SetQuality(int level)
    {
        Quality=Math.Clamp(level,0,2);
        View.Size=Quality switch {0=>new Vector2I(1184,666),1=>new Vector2I(1600,900),_=>new Vector2I(2048,1152)};
        Invalidate();
    }
    public void Orient()
    {
        Zoom=Math.Clamp(Zoom,.197f,16f);
        Tilt=Math.Clamp(Tilt,30,89);
        _sin=Mathf.Sin(Mathf.DegToRad(Tilt));
        _cos=Mathf.Cos(Mathf.DegToRad(Tilt));
        float hx=ScreenW/(2*Zoom),hy=ScreenH/(2*Zoom*_sin);
        float limx=Math.Min(hx,Width/2f),limy=Math.Min(hy,Height/2f);
        Center=new Vector2(Mathf.Clamp(Center.X,limx,Width-limx),Mathf.Clamp(Center.Y,limy,Height-limy));
        _panDirection=Vector2.Zero;
        Dirty=true;
    }

    public void Focus(int id,float zoom=1.7f,Vector2? position=null)
    {
        if(id<=0 || id>=Map.Length)return;
        Zoom=zoom;
        var p=Map[id];
        var delta=(position??ScreenMid)-ScreenMid;
        Center=new Vector2(p.X-delta.X/zoom,p.Y-(delta.Y/zoom+Elevation(p.X,p.Y)*_cos)/_sin);
        Orient();
    }

    public void Pan(Vector2 screenDelta)
    {
        Center-=new Vector2(screenDelta.X/Zoom,screenDelta.Y/(Zoom*_sin));
        Orient();
        _panDirection=-screenDelta;
    }
    public void ScaleAt(Vector2 cursor,float multiplier)
    {
        var start=Unproject(cursor);
        Zoom*=multiplier;Orient();
        Center+=start-Unproject(cursor);Orient();
    }

    public Vector2 Project(float x,float y,float height) =>
        new(ScreenMid.X+(x-Center.X)*Zoom,ScreenMid.Y+((y-Center.Y)*_sin-height*_cos)*Zoom);
    public Vector2 Project(int id)
    {
        var p=Map[id];return Project(p.X,p.Y,Elevation(p.X,p.Y));
    }

    public Vector2 Unproject(Vector2 screen)
    {
        // Solve the orthographic pick ray against the sampled height field.
        var v=(screen-ScreenMid)/Zoom;
        float x=Center.X+v.X, z=Center.Y+v.Y/_sin, y=z;
        for(int k=0;k<5;k++)y=Mathf.Lerp(y,z+Elevation(x,y)*_cos/_sin,.72f);
        return new Vector2(x,y);
    }

    public int Pick(Vector2 screen)
    {
        var p=Unproject(screen);
        return Id((int)p.X,(int)p.Y);
    }

    public int Id(int x,int y)
    {
        if(x<0 || x>=Width || y<0 || y>=Height)return 0;
        int i=(y*Width+x)*2;
        return _ids[i]+_ids[i+1]*256;
    }
    public float Elevation(float x,float z)
    {
        x=Mathf.Clamp(x*.5f,0,4095.99f);z=Mathf.Clamp(z*.5f,0,2303.99f);
        int ix=(int)x,iy=(int)z;
        int start=iy*HeightW+ix;
        float a=Mathf.Lerp(_height[start],_height[start+1],x-ix);
        float b=Mathf.Lerp(_height[start+HeightW],_height[start+HeightW+1],x-ix);
        return Mathf.Lerp(a,b,z-iy)*.135f;
    }
    public int Altitude(int id)=>(int)(Elevation(Map[id].X,Map[id].Y)*25/.135f);

    public Color Tint(string tag)=>_tints.GetValueOrDefault(tag,new Color("294453"));
    public static Color Bloc(string bloc) => bloc switch {
        "轴心"=>new Color("a6584e"),"同盟"=>new Color("5483ae"),"共产国际"=>new Color("903833"),
        "统一战线"=>new Color("cca95c"),""=>new Color("8a8d7f"),_=>new Color("77a884") };
    public Color TintFor(Simulation sim,int i)
    {
        var r=sim.R(i);
        var c=sim.C(r.Control);
        var p=Map[i];
        Color tint=Tint(r.Control);
        float step=(float)(p.Value+2*(r.Industry+r.Arsenal));
        switch(Mode)
        {
            case 2:tint=Bloc(c.Bloc);break;
            case 3:
                double throughput=sim.SupplyAt(c,i);
                tint=new Color("a74437").Lerp(new Color("d9b15e"),(float)Math.Min(1,throughput*1.75));
                if(throughput>.57)tint=tint.Lerp(new Color("43957a"),(float)((throughput-.57)*2.32));
                break;
            case 4:tint=new Color("465c61").Lerp(new Color("d9a14a"),Math.Min(1,step/12));break;
            case 5:
                tint=sim.Player==null?c.AtWar?Tint(r.Control):new Color("777e76"):
                    sim.Player==c?new Color("618e75"):sim.Player.Hostile(c.Tag)?new Color("b75245"):
                    sim.Allies(sim.Player,c)?new Color("628aa1"):new Color("848a7d");break;
            case 6:tint=tint.Darkened(.32f).Lerp(new Color("66bcce"),r.Airfield/6f);break;
            case NavalMode:tint=tint.Lerp(new Color("5e6860"),.63f);break;
            case 7:
                var raw=sim.Accessible(i);
                var site=new Color("8e8567");
                double level=Math.Max(raw.Rubber*2,Math.Max(raw.Steel*.5,raw.Oil));
                var shade=level==raw.Oil?new Color("241d37"):level==raw.Rubber*2?new Color("1a8b58"):new Color("629cc7");
                tint=site.Lerp(shade,(float)Math.Clamp(Math.Log(1+level)/3.0,0,1));break;
        }
        return tint;
    }

    public const int NavalMode=8;

    public Water SeaAt(Vector2 cursor)
    {
        var p=Unproject(cursor);
        return Oceans.Nearest(p.X/Width*360-180,84-p.Y/32);
    }

    public void SailTo(Water sea)
    {
        Zoom=Math.Clamp(Zoom,.64f,1.45f);
        Center=new((float)(sea.Longitude+180)*Width/360-94/Zoom,(84-(float)sea.Latitude)*32);
        Orient();
    }

    private void ColorSea(Simulation sim,Image palette)
    {
        foreach(var zone in Oceans.Waters)
        {
            var leader=sim.AtSea(zone.Id).FirstOrDefault();
            var shade=new Color("2b5367");
            if(leader!=null)
            {
                var hue=sim.Player==null?Tint(leader.Tag):sim.Allies(sim.Player,leader)?
                    new Color("3e9180"):sim.Player.Hostile(leader.Tag)?new Color("b45446"):new Color("567896");
                float influence=Math.Min(.72f,.29f+(float)sim.LocalPower(leader,zone.Id)*.029f);
                shade=shade.Lerp(hue,influence);
            }
            palette.SetPixel((SeaStart+zone.Id)%PaletteWidth,PaletteRows-1,shade);
        }
    }

    private readonly byte[] _colors=new byte[PaletteWidth*PaletteRows*12];
    public void Recolor(Simulation sim)
    {
        // Write one contiguous palette instead of 66,000 managed-to-native
        // calls whenever a front moves. Each plane has 32,768 entries.
        const int plane=PaletteWidth*PaletteRows*4;
        var pixels=_colors;
        for(int i=1;i<Map.Length;i++)
        {
            var r=sim.R(i);
            var t=TintFor(sim,i);
            int k=i*4;
            pixels[k]=(byte)t.R8;pixels[k+1]=(byte)t.G8;pixels[k+2]=(byte)t.B8;pixels[k+3]=_nationIds[r.Control];
            var previous=Tint(r.Owner);
            k+=plane;
            pixels[k]=(byte)previous.R8;pixels[k+1]=(byte)previous.G8;pixels[k+2]=(byte)previous.B8;
            pixels[k+3]=(byte)(r.Owner!=r.Control && Mode is 0 or 5?255:0);
            k+=plane;
            var p=Map[i];
            pixels[k]=(byte)p.District;pixels[k+1]=(byte)(p.District>>8);
            pixels[k+2]=(byte)p.Hub;pixels[k+3]=(byte)(p.Hub>>8);
        }
        using var image=Image.CreateFromData(PaletteWidth,PaletteRows*3,false,Image.Format.Rgba8,pixels);
        if(Mode==NavalMode)ColorSea(sim,image);
        _palette.Update(image);
        _terrain.SetShaderParameter("season",sim.Date.Month switch { 1=>1.0f,12 or 2=>.85f,3 or 11=>.35f,_=>0f });
        _terrain.SetShaderParameter("map_style",Mode);
        Invalidate();
    }

    private MeshInstance3D Tile(int tx,int ty,int stride)
    {
        int count=Cell/stride, width=count+1;
        int n=width*width;
        var vertices=new Vector3[n];
        var uv=new Vector2[n];
        var colors=new Color[n];
        var indices=new int[count*count*6];
        int k=0;
        for(int z=0;z<=count;z++)
        for(int x=0;x<=count;x++)
        {
            int i=z*width+x;
            int wx=x*stride+Cell*tx,wy=z*stride+Cell*ty;
            float h=Elevation(wx,wy);
            float slope=(Elevation(wx+stride,wy+stride)-Elevation(wx-stride,wy-stride))*.54f/stride;
            vertices[i]=new Vector3(wx,h,wy);
            colors[i]=new Color(Mathf.Clamp(.5f+slope,.08f,.98f),Math.Min(1,h/25),0);
            uv[i]=new Vector2(wx/(float)Width,wy/(float)Height);
            if(x==count || z==count)continue;
            indices[k++]=i;indices[k++]=i+1;indices[k++]=i+width;
            indices[k++]=i+1;indices[k++]=i+width+1;indices[k++]=i+width;
        }
        var arrays=new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=vertices;
        arrays[(int)Mesh.ArrayType.TexUV]=uv;
        arrays[(int)Mesh.ArrayType.Color]=colors;
        arrays[(int)Mesh.ArrayType.Index]=indices;
        var mesh=new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        var piece=new MeshInstance3D{Mesh=mesh,MaterialOverride=_terrain,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,Name=$"Tile_{tx}_{ty}_{stride}"};
        Board.AddChild(piece);
        return piece;
    }

    public void Refresh()
    {
        if(!Dirty)return;
        if(!NeedsRender()){Dirty=false;return;}
        _capturedCenter=Center;
        if(Software && !_repaint && _panDirection!=Vector2.Zero && _capturedZoom==Zoom)
        {
            // During a pan spend most of the off-screen pixels ahead of the
            // camera. Source still addresses the exact requested world center.
            Vector2 line=_panDirection.Normalized();
            float travel=(Apron-1)*.42f/Zoom;
            _capturedCenter+=new Vector2(line.X*ScreenW,line.Y*ScreenH/_sin)*travel;
        }
        Camera.RotationDegrees=new Vector3(-Tilt,0,0);
        Camera.Position=new Vector3(_capturedCenter.X,15000*_sin,_capturedCenter.Y+15000*_cos);
        Camera.Size=ScreenH*Apron/Zoom;
        _capturedTilt=Tilt;_capturedZoom=Zoom;_capturedSelection=Selected;_repaint=false;
        _terrain.SetShaderParameter("magnification",Zoom);
        _terrain.SetShaderParameter("selected",(float)Selected);
        int stride=Zoom switch { <.29f=>64,<.58f=>32,<1.15f=>16,<2.35f=>8,<4.6f=>4,_=>2 };
        if(Quality==0)stride*=2;
        int tx0=Math.Max(0,(int)Math.Floor((_capturedCenter.X-805*Apron/Zoom)/Cell));
        int tx1=Math.Min(15,(int)Math.Floor((_capturedCenter.X+805*Apron/Zoom)/Cell));
        int ty0=Math.Max(0,(int)Math.Floor((_capturedCenter.Y-452*Apron/(Zoom*_sin)-40)/Cell));
        int ty1=Math.Min(8,(int)Math.Floor((_capturedCenter.Y+452*Apron/(Zoom*_sin)+64)/Cell));
        foreach(var key in _visible)
        {
            var (x,y,d)=key;
            if(x<tx0 || x>tx1 || y<ty0 || y>ty1 || d!=stride)_tiles[key].Visible=false;
        }
        _visible.Clear();
        for(int y=ty0;y<=ty1;y++)
        for(int x=tx0;x<=tx1;x++)
        {
            var key=(x,y,stride);
            if(!_tiles.TryGetValue(key,out var tile))_tiles[key]=tile=Tile(x,y,stride);
            tile.Visible=true;
            _visible.Add(key);
        }
        if(_tiles.Count>180)
        {
            foreach(var key in _tiles.Keys.Where(k=>!_visible.Contains(k)).Take(60).ToArray())
            {
                _tiles[key].QueueFree(); _tiles.Remove(key);
            }
        }
        View.RenderTargetUpdateMode=SubViewport.UpdateMode.Once;
        DrawCount++;Dirty=false;
    }
}

