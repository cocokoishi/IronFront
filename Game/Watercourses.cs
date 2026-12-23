using Godot;
using System.IO.Compression;

namespace IronFront.Game;

// A river is a chain of connected terrain ribbons. The atlas stores the
// manoeuvre cells independently, so switching a political colour cannot
// erase, thicken or move a watercourse.
internal sealed class Watercourses
{
    private readonly record struct Span(Vector2 A,Vector2 B,Vector2 Left,Vector2 Right,int Rank);
    private readonly Dictionary<(int x,int y),List<Span>> _sections=[];
    private readonly ShaderMaterial _water=new(){Shader=GD.Load<Shader>("res://Game/River.gdshader")};

    public Watercourses()
    {
        using var stream=typeof(Watercourses).Assembly.GetManifestResourceStream("Rivers.bin")!;
        using var z=new GZipStream(stream,CompressionMode.Decompress);
        using var file=new BinaryReader(z);
        int rank;
        while((rank=z.ReadByte())>=0)
        {
            int length=file.ReadUInt16();
            var points=new Vector2[length];
            for(int i=0;i<length;i++)points[i]=new(file.ReadSingle(),file.ReadSingle());
            for(int n=1;n<points.Length;n++)
            {
                Vector2 a=points[n-1],b=points[n],across=a.DirectionTo(b);
                float size=a.DistanceTo(b);
                if(size<.002f || size>64)continue;
                Vector2 normal=across.Orthogonal();
                static Vector2 Mitre(Vector2 previous,Vector2 current)
                {
                    var joint=(previous+current).Normalized();
                    return joint/Math.Max(.7f,current.Dot(joint));
                }
                Vector2 start=n<2?normal:Mitre(points[n-2].DirectionTo(a).Orthogonal(),normal);
                Vector2 end=n+1==points.Length?normal:Mitre(b.DirectionTo(points[n+1]).Orthogonal(),normal);
                // Round sharp corners without moving any surveyed point or
                // extending a bend by more than 0.4 map units. Reuse the
                // existing subdivision count and the shared bank normals.
                var enter=-start.Orthogonal().Normalized()-across;
                var leave=-end.Orthogonal().Normalized()-across;
                float bend=Math.Min(size,1.6f/Math.Max(.001f,Math.Max(enter.Length(),leave.Length())));
                Vector2 Course(float t)=>a.Lerp(b,t)+(enter*(1-t)-leave*t)*(bend*t*(1-t));
                int parts=(int)Math.Ceiling(size/.82);
                for(int i=0;i<parts;i++)
                {
                    float s=i/(float)parts,t=(i+1)/(float)parts;
                    var p=Course(s);var q=Course(t);
                    var key=((int)((p.X+q.X)/256),(int)((p.Y+q.Y)/256));
                    if(!_sections.TryGetValue(key,out var spans))_sections[key]=spans=[];
                    spans.Add(new Span(p,q,start.Lerp(end,s),start.Lerp(end,t),rank));
                }
            }
        }
    }

    internal void Update(float zoom,int mode)
    {
        _water.SetShaderParameter("zoom",zoom);
        _water.SetShaderParameter("style",mode);
    }

    internal void AddRivers(WarTable land,Node parent,int tx,int ty,int stride)
    {
        if(stride>8)return;
        int group=stride/2;
        List<Span> spans=[];
        for(int y=ty*group;y<(ty+1)*group;y++)
        for(int x=tx*group;x<(tx+1)*group;x++)
            if(_sections.TryGetValue((x,y),out var local))spans.AddRange(local);
        if(spans.Count==0)return;
        var vertices=new List<Vector3>(spans.Count*4);
        var uv=new List<Vector2>(spans.Count*4);
        var indices=new List<int>(spans.Count*6);
        void Vertex(Vector2 p,float side,int rank)
        {
            vertices.Add(new Vector3(p.X,land.Ground(p.X,p.Y)+.121f,p.Y));
            uv.Add(new Vector2(side,rank));
        }
        foreach(var line in spans)
        {
            if(stride==8 && line.Rank>3 || stride==4 && line.Rank>5)continue;
            var middle=(line.A+line.B)*.5f;
            if(land.Id((int)middle.X,(int)middle.Y)==0)continue;
            int pos=vertices.Count;
            float radius=(.159f+.049f*(6-line.Rank))*(stride==8?1.36f:stride==4?1.16f:1);
            Vertex(line.A-line.Left*radius,-1,line.Rank);
            Vertex(line.A+line.Left*radius,1,line.Rank);
            Vertex(line.B-line.Right*radius,-1,line.Rank);
            Vertex(line.B+line.Right*radius,1,line.Rank);
            indices.Add(pos);indices.Add(pos+1);indices.Add(pos+2);
            indices.Add(pos+1);indices.Add(pos+3);indices.Add(pos+2);
        }
        if(vertices.Count==0)return;
        using var arrays=new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=vertices.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV]=uv.ToArray();
        arrays[(int)Mesh.ArrayType.Index]=indices.ToArray();
        var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        parent.AddChild(new MeshInstance3D {Name="Watercourses",Mesh=mesh,MaterialOverride=_water,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
    }
}
