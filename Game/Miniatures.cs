using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

/// <summary>Small, independent tabletop meshes. All vertices are generated in local space.</summary>
internal sealed partial class ModelBuilder
{
    private readonly List<Vector3> _v=[];
    private readonly List<Color> _c=[];
    private static readonly Vector3 Light=new Vector3(-.6f,.9f,-.43f).Normalized();
    public Color Paint(string hex) => new Color(hex);
    private void Tri(Vector3 a,Vector3 b,Vector3 c,Color ink, float l=1)
    {
        _v.Add(a);_v.Add(b);_v.Add(c);
        Color shaded=new(ink.R*l,ink.G*l,ink.B*l,ink.A);
        _c.Add(shaded);_c.Add(shaded);_c.Add(shaded);
    }
    private void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color ink,float l)
    {
        Tri(a,b,c,ink,l);Tri(c,d,a,ink,l);
    }

    public void Block(float x,float y,float z,float sx,float sy,float sz,string tone,float top=1)
    {
        Color ink=Paint(tone);
        sx*=.5f;sz*=.5f;
        Vector3 a=new(x-sx,y,z-sz),b=new(x+sx,y,z-sz),c=new(x+sx,y,z+sz),d=new(x-sx,y,z+sz);
        Vector3 e=new(x-sx*top,y+sy,z-sz*top),f=new(x+sx*top,y+sy,z-sz*top),
            g=new(x+sx*top,y+sy,z+sz*top),h=new(x-sx*top,y+sy,z+sz*top);
        Quad(a,b,f,e,ink,.86f);Quad(b,c,g,f,ink,.55f);Quad(c,d,h,g,ink,.71f);
        Quad(d,a,e,h,ink,.93f);Quad(e,f,g,h,ink,1.16f);Quad(a,b,c,d,ink,.51f);
    }
    public void Rod(Vector3 start,Vector3 end,float radius,string tone,int sides=8,float taper=1)
    {
        var color=Paint(tone);
        var axis=(end-start).Normalized();
        var cross=axis.Cross(Math.Abs(axis.Y)>.8?Vector3.Forward:Vector3.Up).Normalized();
        var up=axis.Cross(cross);
        Vector3 offset(int index) => cross*Mathf.Cos(Mathf.Tau*index/sides)+up*Mathf.Sin(Mathf.Tau*index/sides);
        for(int i=0;i<sides;i++)
        {
            var p=offset(i);var q=offset(i+1);
            var a=start+p*radius; var b=start+q*radius;
            var c=end+q*radius*taper;var d=end+p*radius*taper;
            Quad(a,b,c,d,color,.72f+.32f*(p+q).Normalized().Dot(Light));
            Tri(a,b,start,color,.61f);Tri(c,d,end,color,1.13f);
        }
    }

    public ArrayMesh Make(bool transparent=false)
    {
        var arrays=new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=_v.ToArray();
        arrays[(int)Mesh.ArrayType.Color]=_c.ToArray();
        var mesh=new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        mesh.SurfaceSetMaterial(0,new StandardMaterial3D {
            Transparency=transparent?BaseMaterial3D.TransparencyEnum.Alpha:BaseMaterial3D.TransparencyEnum.Disabled,
            VertexColorUseAsAlbedo=true,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode=BaseMaterial3D.CullModeEnum.Disabled });
        return mesh;
    }

    public static ArrayMesh Town(int scale)
    {
        var b=new ModelBuilder();
        var rng=new Random(scale+71);
        for(int i=0;i<scale;i++)
        {
            float x=(i%4-1.5f)*.87f,z=(i/4-1.3f)*.91f;
            float h=(float)(.25+rng.NextDouble()*.86);
            b.Block(x,-.4f,z,.59f,h+.45f,.58f,"c9baa1");
            b.Block(x,h,z,.7f,.22f,.66f,i%3==0?"954c35":"786550",.32f);
            if(scale>8)b.Block(x,h*.6f,z+.292f,.27f,.12f,.023f,"535353");
        }
        if(scale>10)
        {
            b.Block(.42f,0,.56f,.56f,1.7f,.65f,"cec6ab");
            b.Rod(new(.42f,1.7f,.56f),new(.42f,2.7f,.56f),.44f,"526465",4,.03f);
            b.Block(-1.48f,0,-.98f,.36f,1.86f,.4f,"81796b",.55f);
        }
        return b.Make();
    }

    public static ArrayMesh Warship()
    {
        var b=new ModelBuilder();
        b.Block(0,.01f,0,5.4f,.62f,1.18f,"38454b",1.1f);
        b.Block(0,.58f,0,5.85f,.16f,1.31f,"a2997d");
        b.Block(.17f,.71f,0,2.35f,.54f,.79f,"708388",.71f);
        b.Rod(new(-.51f,1.12f,0),new(-.51f,1.93f,0),.25f,"414a50");
        b.Block(.62f,1.22f,0,.62f,.64f,.52f,"98a5a4");
        b.Rod(new(.68f,1.55f,0),new(.68f,2.67f,0),.043f,"333d47",6);
        b.Rod(new(.68f,2.28f,-.51f),new(.68f,2.28f,.51f),.043f,"333d47",5);
        foreach(int sign in new[]{-1,1})
        {
            b.Block(1.8f*sign,.64f,0,.66f,.54f,.79f,"7f8887",.74f);
            foreach(float z in new[]{-.17f,.17f})
                b.Rod(new(1.83f*sign,1,z),new(2.9f*sign,1.25f,z),.064f,"394145",5);
        }
        return b.Make();
    }
}

public sealed class Miniatures
{
    private readonly WarTable _table;
    private readonly ArrayMesh[] _towns=[ModelBuilder.Town(4),ModelBuilder.Town(8),ModelBuilder.Town(15)];
    private readonly List<MeshInstance3D> _pool=[];
    private int _shown;
    public bool Enabled=true,Atlas;
    public int Count=>_shown;
    public Miniatures(WarTable table){_table=table;}

    private void Show(ArrayMesh mesh,Vector3 position,float size,float angle)
    {
        if(_shown>=225)return;
        if(_shown==_pool.Count)
        {
            var inst=new MeshInstance3D{CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            _table.Board.AddChild(inst);_pool.Add(inst);
        }
        var obj=_pool[_shown++];
        obj.Mesh=mesh;obj.Visible=true;
        obj.Transform=new Transform3D(new Basis(Vector3.Up,angle).Scaled(Vector3.One*size),position);
    }
    private bool InView(int id) => new Rect2(-446,-262,2492,1424).HasPoint(_table.Project(id));
    private Vector3 Point(int id,float ox=0,float oz=0,float offset=0)
    {
        float x=Map[id].X+ox,z=Map[id].Y+oz;
        return new Vector3(x,_table.Ground(x,z)+offset,z);
    }
    public void Sync(Simulation sim)
    {
        _shown=0;
        if(Enabled && _table.Mode!=WarTable.NavalMode && _table.Zoom>.82f && !Atlas)
        {
            float scale=Mathf.Clamp(1/Mathf.Sqrt(_table.Zoom),.48f,.95f);
            foreach(var p in Hubs)
            {
                if(_table.Mode==0 && _table.Zoom<2.36f && p.Value<9)continue;
                if(p.Id==0 || p.Value<(_table.Zoom>3?2:_table.Zoom>1.7f?4:7) || !InView(p.Id))continue;
                Show(_towns[p.Value>=8?2:p.Value>=5?1:0],Point(p.Id,_table.Zoom>4?-3:0,-1.4f),scale*3.5f,.13f*(p.Id%6));
            }
        }
        for(int i=_shown;i<_pool.Count;i++)_pool[i].Visible=false;
    }
}

