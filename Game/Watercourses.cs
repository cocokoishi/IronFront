using Godot;
using IronFront.Core;
using System.IO.Compression;

namespace IronFront.Game;

// The survey stores a channel once. Each point carries the coarsest terrain
// spacing at which its bend is distinguishable. Index reaches by the 128-unit
// base pages so rebuilding one tile never scans an entire drainage basin.
internal sealed class Watercourses
{
    private const int Page=128,AcrossMap=Catalog.Width/Page,Units=64;
    private readonly record struct Point(Vector2 At,int LastStep);
    private readonly record struct Reach(Point[] Line,int First,int Last,float Width,int Family);
    private readonly List<Reach>?[] _sections=new List<Reach>?[AcrossMap*(Catalog.Height/Page)];
    private readonly ShaderMaterial _water=new(){Shader=GD.Load<Shader>("res://Game/River.gdshader")};
    private readonly List<Vector3> _vertices=[],_normals=[];
    private readonly List<Vector2> _uv=[],_banks=[];
    private readonly List<int> _triangles=[];
    private Texture2DArray? _borders;
    private float _zoom;
    private int _mode=-1;

    public Watercourses()
    {
        using var stream=typeof(Watercourses).Assembly.GetManifestResourceStream("Rivers.bin")!;
        using var z=new GZipStream(stream,CompressionMode.Decompress);
        using var file=new BinaryReader(new BufferedStream(z,65536));
        // IRV2, little endian. Origin in 1/64 pixel ticks, then signed
        // increments; no material or Godot node is created per river.
        if(file.ReadUInt32()!=0x32565249)throw new InvalidDataException("河网版本错误");
        int family;
        while((family=file.BaseStream.ReadByte())>=0)
        {
            float stroke=Mathf.Sqrt(file.ReadByte()/35f);
            float width=family switch
            {
                1=>.124f+.103f*stroke,2=>.093f+.077f*stroke,
                3=>.065f+.059f*stroke,_=>.049f+.044f*stroke
            };
            int length=file.ReadUInt16();
            int x=file.ReadInt32(),y=file.ReadInt32();
            var path=new Point[length];
            path[0]=new(new(x/(float)Units,y/(float)Units),128);
            int page=-1,first=0;
            for(int i=1;i<length;i++)
            {
                int dx=file.ReadInt16(),dy=file.ReadInt16();
                const int divisor=2*Page*Units;
                int next=(2*x+dx)/divisor+AcrossMap*((2*y+dy)/divisor);
                if(next!=page)
                {
                    if(page>=0)
                    {
                        // Both pieces keep their common end at every LOD.
                        path[i-1]=new(path[i-1].At,128);
                        (_sections[page]??=[]).Add(new(path,first,i-1,width,family));
                    }
                    page=next;
                    first=i-1;
                }
                x+=dx;y+=dy;
                path[i]=new(new(x/(float)Units,y/(float)Units),file.ReadByte());
            }
            (_sections[page]??=[]).Add(new(path,first,length-1,width,family));
        }
    }

    internal void Update(float zoom,int mode,Texture2DArray borders)
    {
        if(_zoom!=zoom){_water.SetShaderParameter("zoom",zoom);_zoom=zoom;}
        if(_mode!=mode){_water.SetShaderParameter("style",mode);_mode=mode;}
        if(mode==0 && _borders!=borders)
        {
            _water.SetShaderParameter("frontier_distance",borders);
            _borders=borders;
        }
    }

    // Sample the ground beneath each bank. The vertex shader can now
    // widen the channel along that slope as the camera pulls back, without
    // changing the geometry between terrain detail levels.
    private void Section(WarTable land,Vector2 point,float height,Vector2 across,Reach river,float sample,bool join)
    {
        int offset=_vertices.Count;
        for(int s=-1;s<=1;s+=2)
        {
            var bank=point+across*(s*sample);
            float top=land.Ground(bank.X,bank.Y);
            var axis=new Vector3(s*across.X,(top-height)/sample,s*across.Y);
            float size=axis.Length();
            _vertices.Add(new(bank.X,top+.072f,bank.Y));
            _normals.Add(axis/size);
            _uv.Add(new(s*sample,river.Width));
            _banks.Add(new(size,river.Family));
        }
        if(!join)return;
        _triangles.Add(offset-2);_triangles.Add(offset-1);_triangles.Add(offset);
        _triangles.Add(offset-1);_triangles.Add(offset+1);_triangles.Add(offset);
    }

    private static int Next(Point[] line,int i,int direction,int stride)
    {
        var p=line[i].At;
        for(int j=i+direction;(uint)j<line.Length;j+=direction)
            if(line[j].LastStep>=stride && line[j].At!=p)return j;
        return i;
    }

    private static Vector2 Across(Point[] line,int before,int index,int after)
    {
        var p=line[index].At;
        var incoming=line[before].At.DirectionTo(p).Orthogonal();
        var outgoing=p.DirectionTo(line[after].At).Orthogonal();
        if(before==index)return outgoing;
        if(index==after)return incoming;
        var sum=incoming+outgoing;
        if(sum.LengthSquared()<.00001f)return outgoing;
        var joint=sum.Normalized();
        return joint/Math.Max(.75f,outgoing.Dot(joint));
    }

    // Clip the centreline at the ground mesh's vertical, horizontal and
    // diagonal triangle edges. Long chords otherwise disappear into hills.
    private static float Cut(float start,float delta,int stride)
    {
        if(delta==0)return float.PositiveInfinity;
        float line=delta>0?MathF.Floor(start/stride)+1:MathF.Ceiling(start/stride)-1;
        return (line*stride-start)/delta;
    }

    private void Ribbon(WarTable land,Reach river,int stride)
    {
        var path=river.Line;
        float sample=Math.Max(river.Width,stride*.106f);
        int detail=stride switch
        {
            2=>river.Family==1?2:4,
            _=>Math.Min(128,stride*(river.Family==1 || stride<8?2:4))
        };
        int a=river.First,b=Next(path,a,1,detail);
        if(b<=a || b>river.Last)return;
        float h=land.Ground(path[a].At.X,path[a].At.Y);
        Section(land,path[a].At,h,Across(path,Next(path,a,-1,detail),a,b),river,sample,false);
        while(true)
        {
            var p=path[a].At;
            var d=path[b].At-p;
            float end=land.Ground(path[b].At.X,path[b].At.Y);
            float x=Cut(p.X,d.X,stride),y=Cut(p.Y,d.Y,stride),z=Cut(p.X+p.Y,d.X+d.Y,stride);
            for(float t=Math.Min(x,Math.Min(y,z));t<.99999f;t=Math.Min(x,Math.Min(y,z)))
            {
                var mid=p+d*t;
                float top=land.Ground(mid.X,mid.Y);
                // Flat and gently sloping plains need no extra triangle.
                if(Math.Abs(top-Mathf.Lerp(h,end,t))>.042f)
                    Section(land,mid,top,d.Normalized().Orthogonal(),river,sample,true);
                if(x<=t+.00001f)x+=stride/Math.Abs(d.X);
                if(y<=t+.00001f)y+=stride/Math.Abs(d.Y);
                if(z<=t+.00001f)z+=stride/Math.Abs(d.X+d.Y);
            }
            int c=Next(path,b,1,detail);
            Section(land,path[b].At,end,Across(path,a,b,c),river,sample,true);
            if(b>=river.Last || c<=b || c>river.Last)return;
            a=b;b=c;h=end;
        }
    }

    internal void AddRivers(WarTable land,Node parent,int tx,int ty,int stride)
    {
        int group=Math.Min(4,stride/2);
        // Fade thresholds cover the full zoom range of the corresponding
        // stride, including the coarser mesh used for CPU camera motion.
        int family=stride<=4?4:stride<=8?3:stride<=32?2:1;
        _vertices.Clear();_normals.Clear();_uv.Clear();_banks.Clear();_triangles.Clear();
        for(int y=ty*group;y<(ty+1)*group;y++)
        for(int x=tx*group;x<(tx+1)*group;x++)
        {
            if(_sections[x+AcrossMap*y] is not {} local)continue;
            foreach(var river in local)
                if(river.Family<=family)Ribbon(land,river,stride);
        }
        if(_vertices.Count==0)return;
        using var arrays=new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=_vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal]=_normals.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV]=_uv.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2]=_banks.ToArray();
        arrays[(int)Mesh.ArrayType.Index]=_triangles.ToArray();
        var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        parent.AddChild(new MeshInstance3D {Name="Watercourses",Mesh=mesh,MaterialOverride=_water,ExtraCullMargin=12,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
    }
}
