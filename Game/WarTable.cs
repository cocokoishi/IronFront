using Godot;
using IronFront.Core;
using System.IO.Compression;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

// A survey lens for large areas and an orbiting perspective lens at ground level.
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
    private readonly Texture2D _fields;
    private bool _coarseFields;
    private readonly Watercourses _rivers=new();
    private readonly byte[] _ids,_height;
    internal readonly ImageTexture Coast;
    private readonly ImageTexture _palette;
    private readonly FrontierDistance _rims;
    private readonly ImageTexture _relations;
    private readonly byte[] _front=new byte[256*256];
    private readonly ImageTexture _waters;
    private readonly Dictionary<(int,int,int),MeshInstance3D> _tiles=[];
    private readonly Dictionary<string,Color> _tints=[];
    private readonly Dictionary<string,byte> _nationIds=[];
    private readonly HashSet<(int,int,int)> _visible=[];
    private float _sin,_cos,_sway,_heading=1,_inverseDistance,_capturedYaw;
    private bool _capturedPerspective;
    public float Yaw;
    public bool Flat;
    public bool Perspective=>_inverseDistance>0;
    public float EyeDistance=>Perspective?1/_inverseDistance:15000;
    private Vector2 Eye(Vector2 v)=>new(v.X*_heading-v.Y*_sway,v.Y*_heading+v.X*_sway);
    private Vector2 World(Vector2 v)=>new(v.X*_heading+v.Y*_sway,v.Y*_heading-v.X*_sway);
    private Vector2 _capturedCenter;
    public Vector2 CapturedCenter=>_capturedCenter;
    private float _capturedZoom, _capturedTilt;
    private int _capturedSelection,_capturedStride;
    private bool _repaint;
    private Vector2 _panDirection;
    // Perspective must be reprojected on every movement. No extra pixels
    // outside the frame are needed there, preserving the full near-view detail.
    private const float PanApron=1.28f;
    private float _parallelApron=PanApron,_parallelHeight=PanApron;
    private bool _fixedRaster,_restoring;
    private float Apron=>Perspective || _movingRaster?1f:_parallelApron;
    private float VerticalApron=>Perspective || _movingRaster?1f:_parallelHeight;
    private float SurveyApron=>Math.Max(Apron,VerticalApron);
    // Parallel camera motion is an exact translation for an orthographic lens.
    // Keep extra terrain around the viewport and only re-render when it runs out.
    public Rect2 Source
    {
        get
        {
            float scale=View.Size.X/(ScreenW*Apron);
            var offset=Eye(Center-_capturedCenter)*(_capturedZoom*scale);
            offset.Y*=_sin;
            var size=new Vector2(ScreenW,ScreenH)*(scale*_capturedZoom/Zoom);
            return new Rect2((Vector2)View.Size*.5f+offset-size*.5f,size);
        }
    }
    public bool NeedsRender()
    {
        if(!Software || _repaint || _capturedZoom<=0 || _capturedTilt!=Tilt || Selected!=_capturedSelection)return true;
        if(_capturedYaw!=Yaw || _capturedPerspective!=Perspective || _capturedStride!=Stride)return true;
        if(Perspective && (_capturedCenter!=Center || _capturedZoom!=Zoom))return true;
        var rect=Source;
        return rect.Position.X<0 || rect.Position.Y<0 || rect.End.X>View.Size.X || rect.End.Y>View.Size.Y ||
            Zoom/_capturedZoom>1.22f || Zoom/_capturedZoom<.83f;
    }
    public void Invalidate(){Dirty=_repaint=true;}
    private static int Span(int stride)=>Math.Min(512,stride*64);
    private const int HeightW=4097;
    public Vector2 Center=new(4370,1114);
    public float Zoom=1.44f,Tilt=59;
    public int Mode,Selected=-1;
    public bool Dirty=true;
    public bool Software;
    public int VisibleTiles=>_visible.Count;
    public int DrawCount {get;private set;}
    public int Quality;
    private int _stableCalls;
    private bool _movingRaster;
    private Vector2 _sampledCenter;
    private float _sampledZoom,_sampledTilt,_sampledYaw;
    private (Vector2 World,Vector2 Pixel)? _viewPin;
    private Vector2I StillSize=>Quality switch {0=>new Vector2I(1184,666),1=>new Vector2I(1600,900),_=>new Vector2I(2048,1152)};
    public void MotionSampling(bool preserve)
    {
        if(!Software)return;
        _restoring=false;
        if(_fixedRaster!=preserve){_fixedRaster=preserve;Invalidate();}
        // A wheel gesture starts changing the terrain scale well before
        // perspective kicks in. Use the moving raster from its first frame.
        // Plain parallel pans keep their full-resolution translation cache.
        bool optics=Dirty && (_sampledZoom!=Zoom || _sampledYaw!=Yaw || _sampledTilt!=Tilt);
        bool movement=optics || Dirty && _sampledCenter!=Center;
        _sampledCenter=Center;_sampledZoom=Zoom;_sampledYaw=Yaw;_sampledTilt=Tilt;
        if(movement)_stableCalls=0;
        else if(_stableCalls<5)_stableCalls++;
        bool pan=movement && !optics && !Perspective;
        // A pending survey can restore the perspective view as soon as
        // it stops. Allow one more frame before rebuilding the larger
        // parallel pan cache in case another wheel event follows.
        bool combine=_repaint && _stableCalls>=(Perspective?1:2);
        bool settling=_stableCalls<3 && !combine;
        bool useSmall=!preserve && _capturedZoom>0 && !pan && (_movingRaster?settling:movement);
        if(useSmall==_movingRaster)return;
        // A short drag commonly follows a wheel gesture. Restore the
        // full parallel pan cache on this frame, even on the CPU.
        _restoring=_movingRaster;
        _movingRaster=useSmall;
        // Keep the picked spot fixed when the mesh returns to full detail.
        // Terrain, settlements, camera projection and ray picking all use
        // this one spacing for the entire frame.
        if(Stride!=MeshSpacing)
        {
            if(_viewPin is {} pin)
            {
                FramePoint(pin.World,pin.Pixel,Zoom,Tilt,Yaw);
                // Restoring relief can shift the center under a pinned
                // cursor. A weather update on the next tick must not
                // interpret that correction as another drag.
                _sampledCenter=Center;
            }
            else Stride=MeshSpacing;
        }
        _terrain.SetShaderParameter("in_motion",useSmall);
        Invalidate();
    }
    private void FitRaster()
    {
        bool economize=Software && !_fixedRaster && Quality<2;
        bool coarse=economize && Mode==0 && (_movingRaster || Zoom<7);
        if(coarse!=_coarseFields)
        {
            // GL Compatibility applies the filter to the texture object.
            // Only bind the active sampler, otherwise the nearest filter
            // would affect physical relief and full-quality captures too.
            _coarseFields=coarse;
            _terrain.SetShaderParameter("coarse_fields",coarse);
            _terrain.SetShaderParameter("parcel_marks",coarse?(Variant)_fields:default);
            _terrain.SetShaderParameter("farmland",coarse?default:(Variant)_fields);
        }
        // When refreshing a stationary view, cut the same fraction from
        // the overscan and the frustum. This preserves on-screen sampling
        // density. The first pan miss gets the full look-ahead distance.
        var full=StillSize;
        var size=full;
        _parallelApron=_parallelHeight=PanApron;
        if(_movingRaster)
            size=Quality switch {0=>new(528,297),1=>new(672,378),_=>new(960,540)};
        else if(economize && !_restoring && !Perspective)
        {
            var trim=Quality==0?new Vector2I(992,558):new Vector2I(1344,756);
            var travel=_panDirection.Abs();
            if(_panDirection==Vector2.Zero || _repaint && _stableCalls>=3)size=trim;
            // A one-axis drag benefits from a long cache in the direction
            // of movement. Trim only the transverse margin, matching the
            // crop in both axes of the orthographic projection.
            else if(travel.X>16*travel.Y)size.Y=trim.Y;
            else if(travel.Y>16*travel.X)size.X=trim.X;
            _parallelApron=PanApron*size.X/full.X;
            _parallelHeight=PanApron*size.Y/full.Y;
        }
        if(View.Size!=size)View.Size=size;
    }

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

    // Original survey data encodes a vector-water marker as relief value
    // 3. Suppress that code before linear sampling to avoid dark block edges.
    private static ImageTexture SurveySurface()
    {
        var data=Bytes("Surface",Width*Height*2);
        for(int i=2;i<data.Length-2;i+=2)
        {
            if(data[i]!=3)continue;
            int previous=data[i-2],next=data[i+2];
            data[i]=(byte)(next==3 || next>175?Math.Clamp(previous,98,146):Math.Clamp((previous+next)/2,84,170));
        }
        return DataTexture(Width,Height,data);
    }

    private const int PaletteWidth=1024,PaletteRows=32,PalettePlanes=4,SeaStart=32640;
    private (GameState? Game,int Period,int Month) _surveyDate;
    private readonly string?[] _territory=new string?[Map.Length],_sovereign=new string?[Map.Length];
    private readonly byte[] _installations=new byte[Map.Length];
    private GameState? _painted;
    private int _paintedMode=-1,_paintedMonth=-1;
    private static readonly Color Unclaimed=new("294453");
    private readonly byte[] _previousFront=new byte[256*256];
    // Pack both distance fields with the 16-bit picking index. Opposite
    // signs across a boundary allow subpixel contour reconstruction.
    // Reuse this one pass over the picking atlas to index row spans.
    // Fronts can then trace just the selected land, even in a zoomed view.
    internal readonly List<(int Start,int End)>?[] Strips=new List<(int,int)>?[Map.Length];
    private ImageTexture AtlasTexture(byte[] ids,byte[] edges)
    {
        byte[] distance=Bytes("Insets",Width*Height*2);
        byte[] texels=new byte[Width*Height*4];
        int previous=0,begin=0;
        for(int i=0;i<ids.Length;i+=2)
        {
            int other=edges[i*2]+(edges[i*2+1]<<8);
            int self=ids[i]+(ids[i+1]<<8);
            if(self!=previous || (i/2)%Width==0)
            {
                if(previous!=0)(Strips[previous]??=[]).Add((begin,i/2));
                begin=i/2;previous=self;
            }
            texels[2*i]=ids[i];texels[2*i+1]=ids[i+1];
            texels[2*i+2]=(byte)(128+(self>other?4:-4)*distance[i]);
            texels[2*i+3]=(byte)(8*distance[i+1]);
        }
        if(previous!=0)(Strips[previous]??=[]).Add((begin,ids.Length/2));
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
            BackgroundMode=Godot.Environment.BGMode.Color, BackgroundColor=new Color("112533"),
            AmbientLightSource=Godot.Environment.AmbientSource.Color, AmbientLightColor=new Color("ebe8da"),
            AmbientLightEnergy=.6f };
        var sun=new DirectionalLight3D{LightColor=new Color("ffe1b4"),LightEnergy=1.1f,ShadowEnabled=false,
            RotationDegrees=new Vector3(-55,-36,5)};
        Board.AddChild(sun);
        _height=Bytes("Height",HeightW*2305);
        _ids=Bytes("Territory",Width*Height*2);
        _rims=new FrontierDistance(_ids);
        _palette=ImageTexture.CreateFromImage(Image.CreateEmpty(PaletteWidth,PaletteRows*PalettePlanes,false,Image.Format.Rgba8));
        _terrain=new ShaderMaterial{Shader=GD.Load<Shader>("res://Game/Terrain.gdshader")};
        var boundaries=Bytes("Boundaries",Width*Height*4);
        Coast=AtlasTexture(_ids,boundaries);
        _terrain.SetShaderParameter("atlas",Coast);
        _terrain.SetShaderParameter("surface_data",SurveySurface());
        _fields=GD.Load<Texture2D>("res://Assets/Art/Acreage.png");
        _terrain.SetShaderParameter("farmland",_fields);
        // Two 16-bit neighbors per texel. No territory geometry is baked
        // into the political colors.
        using var edges=Image.CreateFromData(Width,Height,false,Image.Format.Rgba8,boundaries);
        _terrain.SetShaderParameter("frontiers",ImageTexture.CreateFromImage(edges));
        _waters=DataTexture(4096,2304,Bytes("Oceans",4096*2304*2));
        _terrain.SetShaderParameter("sea_zones",_waters);
        _terrain.SetShaderParameter("ink",_palette);
        _relations=ImageTexture.CreateFromImage(Image.CreateEmpty(256,256,false,Image.Format.R8));
        _terrain.SetShaderParameter("belligerents",_relations);
        Orient();
    }

    public void SetQuality(int level)
    {
        Quality=Math.Clamp(level,0,2);
        _movingRaster=false;_terrain.SetShaderParameter("in_motion",false);
        View.Size=StillSize;
        Orient();Invalidate();
    }
    private Vector2 Relative(Vector2 screen,float height)
    {
        // Invert the same view matrix used by both Godot cameras, on a plane
        // at the supplied height. The parallel case has inverse distance 0.
        var v=(screen-ScreenMid)/Zoom;
        float q=v.Y*_inverseDistance;
        float z=(v.Y+height*(_cos-q*_sin))/Math.Max(.025f,_sin+q*_cos);
        return World(new(v.X*(1-(z*_cos+height*_sin)*_inverseDistance),z));
    }

    // Match the step to the moving raster in both camera projections.
    // Picking, buildings and river meshes all use this same grid.
    private int MeshSpacing=>(Zoom switch { <.29f=>64,<.58f=>32,<1.15f=>16,<2.35f=>8,<4.6f=>4,_=>2 })*
        (Quality==0 || _movingRaster?2:1);
    public void Orient()
    {
        _viewPin=null;
        Zoom=Math.Clamp(Zoom,.197f,16f);
        Tilt=Math.Clamp(Tilt,30,89);
        Yaw=Mathf.Wrap(Yaw,-180,180);
        _sin=Mathf.Sin(Mathf.DegToRad(Tilt));
        _cos=Mathf.Cos(Mathf.DegToRad(Tilt));
        _sway=Mathf.Sin(Mathf.DegToRad(Yaw));
        _heading=Mathf.Cos(Mathf.DegToRad(Yaw));
        float f=Flat?0:.312f*Mathf.SmoothStep(2.4f,5.8f,Zoom);
        _inverseDistance=f<.008f?0:f*Zoom/450;
        Stride=MeshSpacing;
        var bounds=Coverage(1);
        Vector2 lower=-bounds.Position,upper=new Vector2(Width,Height)-bounds.End;
        Center=new(lower.X<upper.X?Math.Clamp(Center.X,lower.X,upper.X):Width*.5f,
                   lower.Y<upper.Y?Math.Clamp(Center.Y,lower.Y,upper.Y):Height*.5f);
        _panDirection=Vector2.Zero;
        Dirty=true;
    }

    private Rect2 Coverage(float apron)
    {
        var delta=ScreenMid*apron;
        return new Rect2(Vector2.Zero,Vector2.Zero).Expand(Relative(ScreenMid-delta,0))
            .Expand(Relative(ScreenMid+delta,0))
            .Expand(Relative(ScreenMid+new Vector2(delta.X,-delta.Y),0))
            .Expand(Relative(ScreenMid+new Vector2(-delta.X,delta.Y),0));
    }

    public void SetLens(Camera3D lens,Vector2 center,float apron=1)
    {
        // At the start of a perspective dive the eye is over 10,000
        // atlas units away. A near plane at one unit loses the depth
        // difference between a river and its bed. Keep both lenses in
        // the empty air above the map, reverting to the original near
        // distances at ground level and for the orthographic survey.
        float distance=EyeDistance;
        float close=ReferenceEquals(lens,Camera)?1f:.75f;
        float near=Perspective?Math.Max(close,(distance-400)*.1f):close;
        if(lens.Near!=near)lens.Near=near;
        var delta=World(Vector2.Down*(_cos*distance));
        lens.Projection=Perspective?Camera3D.ProjectionType.Perspective:Camera3D.ProjectionType.Orthogonal;
        lens.RotationDegrees=new Vector3(-Tilt,Yaw,0);
        lens.Position=new Vector3(center.X+delta.X,distance*_sin,center.Y+delta.Y);
        lens.Size=ScreenH*apron/Zoom;
        if(Perspective)lens.Fov=2*Mathf.RadToDeg(Mathf.Atan(450*apron*_inverseDistance/Zoom));
    }

    public void Focus(int id,float zoom=1.7f,Vector2? position=null)
    {
        if(id<=0 || id>=Map.Length)return;
        var p=Map[id];
        FramePoint(new(p.X,p.Y),position??ScreenMid,zoom,Tilt,Yaw);
    }

    public void FramePoint(Vector2 focus,Vector2 cursor,float zoom,float tilt,float yaw)
    {
        Zoom=zoom;Tilt=tilt;Yaw=yaw;Orient();
        Center=focus-Relative(cursor,Ground(focus.X,focus.Y));
        Orient();_viewPin=(focus,cursor);
    }

    public void Pan(Vector2 screenDelta)
    {
        Center-=World(new(screenDelta.X/Zoom,screenDelta.Y/(Zoom*_sin)));
        Orient();
        _panDirection=-screenDelta;
    }

    public void Drag(Vector2 start,Vector2 end)
    {
        if(!Perspective){Pan(end-start);return;}
        var anchor=Unproject(start);
        Center=anchor-Relative(end,Ground(anchor.X,anchor.Y));
        Orient();_viewPin=(anchor,end);
    }

    public void ScaleAt(Vector2 cursor,float multiplier)
        =>FramePoint(Unproject(cursor),cursor,Zoom*multiplier,Tilt,Yaw);

    public Vector2 Project(float x,float y,float height)
    {
        Vector2 eye=Eye(new(x-Center.X,y-Center.Y));
        float denom=1-(eye.Y*_cos+height*_sin)*_inverseDistance;
        if(denom<.01f)return new(-100000,-100000);
        return ScreenMid+new Vector2(eye.X,eye.Y*_sin-height*_cos)*(Zoom/denom);
    }

    // Atlas anchors are fixed. Only a terrain LOD change can move their
    // ground contact; panning and turning the camera merely reproject it.
    private readonly float[] _anchorHeight=new float[Map.Length];
    private readonly int[] _anchorStride=new int[Map.Length];

    // The perspective camera has no off-screen translation cache. During
    // a gesture, skip lots outside the frustum before constructing their
    // meshes. Bound all rooftops, plumes and terrain heights together.
    internal bool TownInFrame(int id)
    {
        var place=Map[id];
        var p=Eye(new Vector2(place.X,place.Y)-Center);
        const float radius=14;
        float far=1-((p.Y-radius)*_cos-_sin)*_inverseDistance;
        float scale=far/Zoom;
        return (Math.Abs(p.X)-radius)<=ScreenMid.X*scale &&
            (p.Y-radius)*_sin-50*_cos<=ScreenMid.Y*scale &&
            -(p.Y+radius)*_sin-_cos<=ScreenMid.Y*scale;
    }

    public Vector2 Project(int id)
    {
        var p=Map[id];
        if(_anchorStride[id]!=Stride)
        {
            _anchorHeight[id]=Ground(p.X,p.Y);
            _anchorStride[id]=Stride;
        }
        return Project(p.X,p.Y,_anchorHeight[id]);
    }

    // A patch spans 32 atlas units. Include its outer row and column so
    // these bounds hold for every aligned mesh up to that step. They refer
    // to the immutable height survey, independent of tile and camera caches.
    private const int Patch=32;
    private readonly ushort[] _peaks=new ushort[(Width/Patch)*(Height/Patch)];
    private int Peak(int x,int z)
    {
        int key=z*(Width/Patch)+x;
        if(_peaks[key]!=0)return _peaks[key];
        const int span=Patch/2;
        int row=(z*HeightW+x)*span;
        int maximum=0;
        for(int j=0;j<=span;j++,row+=HeightW)
        for(int i=row;i<=row+span;i++)maximum=Math.Max(maximum,_height[i]);
        // One height tick above the summit. Zero means unvisited.
        return _peaks[key]=(ushort)(maximum+1);
    }

    public Vector2 Unproject(Vector2 screen)
    {
        // Follow the ray from just above the highest possible vertex
        // (255 * .135) towards sea level. A ridge may hide another valid
        // intersection with the same ray, including one on a lower plain.
        const double roof=35;
        var floor=Relative(screen,0);
        var top=Relative(screen,(float)roof);
        double x=Center.X+(double)floor.X,z=Center.Y+(double)floor.Y;
        double dx=(top.X-(double)floor.X)/roof,dz=(top.Y-(double)floor.Y)/roof;
        Vector2 At(double h)=>new((float)(x+h*dx),(float)(z+h*dz));

        // On shallow viewing angles a ray may traverse many facets in
        // empty air. Skip everything above the highest possible corner.
        double high=roof;
        if(Stride<=Patch && (Math.Abs(dx)+Math.Abs(dz))*roof>2*Stride)
        {
            static int Block(double v,int limit)=>Math.Clamp((int)v,0,limit-1)/Patch;
            int x0=Block(x,Width),x1=Block(x+dx*roof,Width);
            int z0=Block(z,Height),z1=Block(z+dz*roof,Height);
            int cap=1;
            for(int j=Math.Min(z0,z1);j<=Math.Max(z0,z1);j++)
            for(int i=Math.Min(x0,x1);i<=Math.Max(x0,x1);i++)cap=Math.Max(cap,Peak(i,j));
            if(cap==1)return At(0);
            high=cap*.135;
        }

        // Each ground facet ends at an X, Z or X+Z grid line. The ray
        // crosses each of these three families at regular height intervals.
        static (double First,double Interval) Cuts(double origin,double rise,double high,int step)
        {
            if(rise==0)return (-1,0);
            double cell=(origin+high*rise)/step;
            double edge=rise>0?Math.Ceiling(cell)-1:Math.Floor(cell)+1;
            return ((edge*step-origin)/rise,step/Math.Abs(rise));
        }
        var (a,da)=Cuts(x,dx,high,Stride);
        var (b,db)=Cuts(z,dz,high,Stride);
        var (c,dc)=Cuts(x+z,dx+dz,high,Stride);
        var start=At(high);
        double above=high-Ground(start.X,start.Y);
        while(high>0)
        {
            double low=Math.Max(0,Math.Max(a,Math.Max(b,c)));
            var next=At(low);
            double below=Ground(next.X,next.Y)-low;
            // Both the ray and the triangle are linear on this interval.
            if(below>=0)return At(low+(high-low)*below/(above+below));
            if(a==low)a-=da;
            if(b==low)b-=db;
            if(c==low)c-=dc;
            high=low;above=-below;
        }
        return At(0);
    }

    public int Pick(Vector2 screen)
    {
        var p=Unproject(screen);
        // An exact town anchor on a coastal texel can return a fraction
        // below the integer after projection and ray/ground intersection.
        // Snap only within 1/512 texel, at most 1/32 px in plan view.
        static int Cell(float x)
        {
            int nearest=Mathf.RoundToInt(x);
            return Math.Abs(x-nearest)<=1f/512?nearest:Mathf.FloorToInt(x);
        }
        return Id(Cell(p.X),Cell(p.Y));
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
    private int Stride=8;
    internal int GridStep=>Stride;
    internal Rect2 ForestView
    {
        get
        {
            var rect=Coverage(SurveyApron).Grow(20);
            rect.Position+=Center;
            return rect;
        }
    }
    internal bool FastMotion=>_movingRaster;
    internal readonly List<(int Site,Vector3 Origin)> Smokestacks=[];
    // The diagonals match Tile(). Barycentric interpolation puts a soldier's
    // boots and a city's pick point on the triangles actually drawn at this LOD.
    public float Ground(float x,float z)
    {
        int s=Stride;
        int a=(int)MathF.Floor(x/s)*s,b=(int)MathF.Floor(z/s)*s;
        float u=(x-a)/s,v=(z-b)/s;
        if(u+v<=1)return GridHeight(a,b)*(1-u-v)+GridHeight(a+s,b)*u+GridHeight(a,b+s)*v;
        return GridHeight(a+s,b+s)*(u+v-1)+GridHeight(a+s,b)*(1-v)+GridHeight(a,b+s)*(1-u);
    }
    public int Altitude(int id)=>(int)(Elevation(Map[id].X,Map[id].Y)*25/.135f);

    public Color Tint(string tag)=>_tints.GetValueOrDefault(tag,Unclaimed);
    public static Color Bloc(string bloc) => bloc switch {
        "轴心"=>new Color("a6584e"),"同盟"=>new Color("5483ae"),"共产国际"=>new Color("903833"),
        "统一战线"=>new Color("cca95c"),""=>new Color("8a8d7f"),_=>new Color("77a884") };
    public Color TintFor(Simulation sim,int i)
    {
        var r=sim.R(i);
        var c=sim.C(r.Control);
        var p=Map[i];
        Color tint=Tint(r.Control);
        if(Mode is 3 or 4 or 6 && !sim.SharesGround(c))return new Color("737d79");
        switch(Mode)
        {
            case 2:tint=Bloc(c.Bloc);break;
            case 3:
                double throughput=sim.SupplyAt(c,i);
                tint=new Color("a74437").Lerp(new Color("d9b15e"),(float)Math.Min(1,throughput*1.75));
                if(throughput>.57)tint=tint.Lerp(new Color("43957a"),(float)((throughput-.57)*2.32));
                break;
            case 4:
                float step=p.Value+2*(r.Industry+r.Arsenal);
                tint=new Color("465c61").Lerp(new Color("d9a14a"),Math.Min(1,step/12));break;
            case 5:
                tint=sim.Player==null?c.AtWar?Tint(r.Control):new Color("777e76"):
                    sim.Player==c?new Color("618e75"):sim.Player.Hostile(c.Tag)?new Color("b75245"):
                    sim.Allies(sim.Player,c)?new Color("628aa1"):new Color("848a7d");break;
            case 6:tint=tint.Darkened(.32f).Lerp(new Color("66bcce"),r.Airfield/6f);break;
            case NavalMode:tint=tint.Lerp(new Color("5e6860"),.63f);break;
            case 7:
                var raw=sim.SharesGround(c)?sim.Accessible(i):Deposits[i];
                var site=new Color("8e8567");
                double level=Math.Max(Math.Max(raw.Coal*.7,raw.Rubber*2),Math.Max(raw.Steel*.5,raw.Oil));
                var shade=level==raw.Oil?new Color("241d37"):level==raw.Rubber*2?new Color("1a8b58"):
                    level==raw.Coal*.7?new Color("493b2e"):new Color("629cc7");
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

    // The shader already knows the two controllers along an edge. A
    // symmetric lookup selects live fronts without baking a second atlas.
    internal bool MarkFronts(Simulation sim,bool show)
    {
        _front.CopyTo(_previousFront,0);
        Array.Clear(_front);
        if(show)foreach(var war in sim.Fighting)
        {
            var a=sim.C(war.A);var b=sim.C(war.B);
            bool left=sim.Player is {} us && sim.Allies(us,a);
            bool right=sim.Player is {} them && sim.Allies(them,b);
            int x=_nationIds[a.Tag],y=_nationIds[b.Tag];
            _front[x+256*y]=(byte)(left?255:right?165:79);
            _front[y+256*x]=(byte)(right?255:left?165:79);
        }
        if(_front.AsSpan().SequenceEqual(_previousFront))return false;
        using var front=Image.CreateFromData(256,256,false,Image.Format.R8,_front);
        _relations.Update(front);return true;
    }
    internal bool AtlasOnly;
    internal bool FrontVisible(string from,string to)=>_front[_nationIds[from]+256*_nationIds[to]]!=0;

    // The season uniform is local to a hemisphere. Check every cached
    // mesh, including the margins for a pan and high ridges on the far
    // side of a tilted view. Use the shader's cold threshold and allow
    // for quantization of vertex elevation in the color attribute.
    private bool SeasonVisible(Vector2 old,Vector2 next)
    {
        if(_visible.Count==0)return true;
        foreach(var key in _visible)
        {
            var (_,y,stride)=key;
            int span=Span(stride);
            const int equator=84*32;
            float north=old.X!=next.X?(equator-y*span)/32f:-1;
            float south=old.Y!=next.Y?((y+1)*span-equator)/32f:-1;
            float latitude=Math.Max(north,south);
            if(latitude<0)continue;
            float height=_tiles[key].GetAabb().End.Y/25+.005f;
            float cold=.20f*Mathf.SmoothStep(43,68,latitude+.05f)+.38f*Mathf.SmoothStep(.3f,.97f,height);
            if(cold>.094f)return true;
        }
        return false;
    }

    private readonly byte[] _colors=new byte[PaletteWidth*PaletteRows*4*PalettePlanes];
    public void Recolor(Simulation sim,bool playback=false,bool updateWeather=true)
    {
        const int plane=PaletteWidth*PaletteRows*4;
        var pixels=_colors;
        int month=sim.Date.Month;
        bool reset=_painted!=sim.S || _paintedMode!=Mode;
        // Weather changes in ten-day bands and at the month boundary.
        // A factory queue or a skirmish abroad must not redraw the entire
        // visible 3D landscape. Offscreen changes still enter the atlas.
        var period=(sim.S,sim.D/10,month);
        bool sky=Mode is 0 or 1 && _surveyDate!=period && (reset || updateWeather);
        bool changed=reset || Mode==NavalMode,control=reset;
        bool fronts=MarkFronts(sim,!AtlasOnly);
        bool redraw=changed || !playback || fronts;
        var window=Coverage(SurveyApron).Grow(120);
        window.Position+=_capturedCenter;
        bool close=Zoom>=3;
        for(int i=1;i<Map.Length;i++)
        {
            var r=sim.R(i);var p=Map[i];
            bool claimed=_territory[i]!=r.Control;
            bool colors=claimed || _sovereign[i]!=r.Owner || reset || Mode is not (0 or 1);
            bool mark=false;
            if(colors)
            {
                control|=claimed;
                _territory[i]=r.Control;_sovereign[i]=r.Owner;
                var tint=TintFor(sim,i);
                int k=i*4;
                byte red=(byte)tint.R8,green=(byte)tint.G8,blue=(byte)tint.B8;
                mark=claimed || pixels[k]!=red || pixels[k+1]!=green || pixels[k+2]!=blue;
                pixels[k]=red;pixels[k+1]=green;pixels[k+2]=blue;pixels[k+3]=_nationIds[r.Control];
                var previous=Tint(r.Owner);
                k+=plane;
                byte stripes=(byte)(r.Owner!=r.Control && Mode is 0 or 5?255:0);
                red=(byte)previous.R8;green=(byte)previous.G8;blue=(byte)previous.B8;
                mark|=pixels[k]!=red || pixels[k+1]!=green || pixels[k+2]!=blue || pixels[k+3]!=stripes;
                pixels[k]=red;pixels[k+1]=green;pixels[k+2]=blue;pixels[k+3]=stripes;
                if(_painted==null)
                {
                    k+=plane;
                    pixels[k]=(byte)p.District;pixels[k+1]=(byte)(p.District>>8);
                    pixels[k+2]=(byte)p.Hub;pixels[k+3]=(byte)(p.Hub>>8);
                    k+=plane;
                    pixels[k]=(byte)(p.Terrain switch {"森林"=>193,"丛林"=>255,_=>0});
                    pixels[k+3]=(byte)(p.Terrain=="沙漠"?255:0);
                }
            }
            if(sky)
            {
                int k=i*4+3*plane;
                var condition=sim.Weather(i);
                byte rain=(byte)(condition switch {"阴雨"=>107,"季风"=>255,"泥泞"=>178,_=>0});
                byte frost=(byte)(condition=="严寒"?255:0);
                bool wet=pixels[k+1]!=rain,snow=pixels[k+2]!=frost;
                // Always publish the new survey. A low-scale chart may
                // still have zero weight for rain or snow in the shader.
                changed|=wet || snow;
                mark|=Mode==1 ? _capturedZoom>.48f && (wet || snow) :
                    _capturedZoom>1.05f && wet || _capturedZoom>.4f && snow;
                pixels[k+1]=rain;pixels[k+2]=frost;
            }
            changed|=mark;
            // Town meshes represent structures only at close range.
            byte site=(byte)((r.Industry>0?1:0)|(r.Arsenal>0?2:0)|(r.Depot>0?4:0)|
                (r.Port>0?8:0)|(r.Refinery>0?16:0)|(r.Airfield>0?32:0)|(r.Fort>0?64:0));
            if(site!=_installations[i]){mark|=close;_installations[i]=site;}
            if(mark && !redraw && window.HasPoint(new Vector2(p.X,p.Y)))redraw=true;
        }
        if(sky)_surveyDate=period;
        if(changed)
        {
            using var image=Image.CreateFromData(PaletteWidth,PaletteRows*PalettePlanes,false,Image.Format.Rgba8,pixels);
            if(Mode==NavalMode)ColorSea(sim,image);
            _palette.Update(image);
        }
        if(Mode==0 && control)
        {
            _rims.Refresh(pixels);
            if(reset)_terrain.SetShaderParameter("frontier_distance",_rims.Texture);
        }
        static float Winter(int month)=>month switch {1=>1,12 or 2=>.85f,3 or 11=>.35f,_=>0};
        if(month!=_paintedMonth)
        {
            static Vector2 Season(int m)=>new(Winter(m),Winter((m+5)%12+1));
            var next=Season(month);
            _terrain.SetShaderParameter("season",next);
            if(!redraw && SeasonVisible(Season(_paintedMonth),next))redraw=true;
            _paintedMonth=month;
        }
        if(reset)_terrain.SetShaderParameter("map_style",Mode);
        _painted=sim.S;_paintedMode=Mode;
        if(redraw)Invalidate();
    }

    // Godot copies these packed arrays when submitting a surface. Reuse
    // the builders and topology for all map tiles of the same dimensions.
    private sealed class Grid(int side)
    {
        internal readonly Vector3[] Positions=new Vector3[(side+1)*(side+1)];
        internal readonly Vector2[] Coordinates=new Vector2[(side+1)*(side+1)];
        internal readonly Color[] Shade=new Color[(side+1)*(side+1)];
        internal readonly int[] Indices=Topology(side);
        private static int[] Topology(int n)
        {
            var result=new int[n*n*6];
            int k=0;
            for(int z=0;z<n;z++)
            for(int x=0;x<n;x++)
            {
                int i=z*(n+1)+x;
                result[k++]=i;result[k++]=i+1;result[k++]=i+n+1;
                result[k++]=i+1;result[k++]=i+n+2;result[k++]=i+n+1;
            }
            return result;
        }
    }
    private readonly Dictionary<int,Grid> _grids=[];
    private float GridHeight(int x,int z)=>(uint)x<Width && (uint)z<Height?
        _height[(z>>1)*HeightW+(x>>1)]*.135f:Elevation(x,z);

    private MeshInstance3D Tile(int tx,int ty,int stride)
    {
        int cell=Span(stride);
        int count=cell/stride, width=count+1;
        if(!_grids.TryGetValue(count,out var grid))_grids[count]=grid=new Grid(count);
        var vertices=grid.Positions;
        var uv=grid.Coordinates;
        var colors=grid.Shade;
        var indices=grid.Indices;
        for(int z=0;z<=count;z++)
        for(int x=0;x<=count;x++)
        {
            int i=z*width+x;
            int wx=x*stride+cell*tx,wy=z*stride+cell*ty;
            // Every grid step is an even number of atlas pixels. The
            // corresponding height texel therefore needs no interpolation.
            float h=GridHeight(wx,wy);
            float slope=(GridHeight(wx+stride,wy+stride)-GridHeight(wx-stride,wy-stride))*.54f/stride;
            vertices[i]=new Vector3(wx,h,wy);
            colors[i]=new Color(Mathf.Clamp(.5f+slope,.08f,.98f),Math.Min(1,h/25),0);
            uv[i]=new Vector2(wx/(float)Width,wy/(float)Height);
        }
        using var arrays=new Godot.Collections.Array();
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
        _rivers.AddRivers(this,piece,tx,ty,stride);
        return piece;
    }

    private (int,int,int,int,int) _bounds;

    public void Refresh()
    {
        if(!Dirty)return;
        if(!NeedsRender()){Dirty=false;return;}
        FitRaster();
        _capturedCenter=Center;
        if(Software && !Perspective && (!_repaint || _stableCalls==0) &&
           _panDirection!=Vector2.Zero && _capturedZoom==Zoom)
        {
            // During a pan spend most of the off-screen pixels ahead of the
            // camera. Source still addresses the exact requested world center.
            Vector2 line=_panDirection.Normalized();
            float travel=(SurveyApron-1)*.42f/Zoom;
            _capturedCenter+=World(new(line.X*ScreenW,line.Y*ScreenH/_sin))*travel;
        }
        SetLens(Camera,_capturedCenter,VerticalApron);
        _capturedYaw=Yaw;_capturedPerspective=Perspective;_capturedStride=Stride;
        _capturedTilt=Tilt;_capturedZoom=Zoom;_capturedSelection=Selected;_repaint=false;
        _terrain.SetShaderParameter("magnification",Zoom);
        _rivers.Update(Zoom,Mode,_rims.Texture);
        _terrain.SetShaderParameter("selected",(float)Selected);
        int stride=Stride;
        int cell=Span(stride);
        var footprint=Coverage(SurveyApron).Grow(Perspective?32:66);
        int tx0=Math.Max(0,(int)Math.Floor((_capturedCenter.X+footprint.Position.X)/cell));
        int tx1=Math.Min(Width/cell-1,(int)Math.Floor((_capturedCenter.X+footprint.End.X)/cell));
        int ty0=Math.Max(0,(int)Math.Floor((_capturedCenter.Y+footprint.Position.Y)/cell));
        int ty1=Math.Min(Height/cell-1,(int)Math.Floor((_capturedCenter.Y+footprint.End.Y)/cell));
        var bounds=(tx0,ty0,tx1,ty1,stride);
        if(_bounds!=bounds)
        {
            Build(tx0,ty0,tx1,ty1,stride);
            _bounds=bounds;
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

    // Changes in tint, selected area and weather can repaint this view
    // without changing a single terrain or waterway mesh.
    private void Build(int tx0,int ty0,int tx1,int ty1,int stride)
    {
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
    }
}

