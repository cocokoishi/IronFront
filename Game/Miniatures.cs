using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

/// <summary>Small, independent tabletop meshes. All vertices are generated in local space.</summary>
internal sealed partial class ModelBuilder
{
    private readonly List<Vector3> _v=[];
    private readonly List<Color> _c=[];
    private readonly List<int> _indices=[];
    private static readonly Vector3 Light=new Vector3(-.6f,.9f,-.43f).Normalized();
    public Color Paint(string hex) => new Color(hex);
    private void Tri(Vector3 a,Vector3 b,Vector3 c,Color ink, float l=1)
    {
        int i=_v.Count;
        _indices.Add(i);_indices.Add(i+1);_indices.Add(i+2);
        _v.Add(a);_v.Add(b);_v.Add(c);
        Color shaded=new(ink.R*l,ink.G*l,ink.B*l,ink.A);
        _c.Add(shaded);_c.Add(shaded);_c.Add(shaded);
    }
    private void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color ink,float l)
    {
        // Both triangles of a face share their two corner vertices.
        // Neighboring faces still have independent lighting and hard edges.
        int i=_v.Count;
        Tri(a,b,c,ink,l);
        _v.Add(d);_c.Add(_c[i]);
        _indices.Add(i+2);_indices.Add(i+3);_indices.Add(i);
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
        var mesh=new ArrayMesh();
        Surface(mesh,transparent);
        return mesh;
    }
    private void Surface(ArrayMesh mesh,bool transparent)
    {
        using var arrays=new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=_v.ToArray();
        arrays[(int)Mesh.ArrayType.Color]=_c.ToArray();
        arrays[(int)Mesh.ArrayType.Index]=_indices.ToArray();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        mesh.SurfaceSetMaterial(mesh.GetSurfaceCount()-1,new StandardMaterial3D {
            Transparency=transparent?BaseMaterial3D.TransparencyEnum.Alpha:BaseMaterial3D.TransparencyEnum.Disabled,
            VertexColorUseAsAlbedo=true,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode=BaseMaterial3D.CullModeEnum.Disabled });
    }

    public static ArrayMesh Warship()
    {
        var b=new ModelBuilder();
        b.Shell(false);
        b.Block(0,.51f,0,4.58f,.2f,.91f,"7d8b8b");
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

public sealed partial class Miniatures
{
    private readonly WarTable _table;
    private readonly record struct TownKey(int Id,int Stride,bool Near,bool Works,bool Depot,bool Winter,bool Moving);
    private readonly Dictionary<TownKey,(ArrayMesh? Mesh,Vector3? Plume)> _towns=[];
    private readonly Queue<TownKey> _townOrder=[];
    private (GameState? Owner,int Revision) _sites;
    private Place[] _outposts=[];
    private readonly List<(MeshInstance3D Instance,ArrayMesh Mesh)> _pool=[];
    private const int Capacity=225;
    private int _shown,_previous;
    public bool Enabled=true,Atlas;
    public int Count=>_shown;
    public Miniatures(WarTable table){_table=table;}

    // Settlements and groves already contain world coordinates. Keep their
    // identity transforms and only submit actual geometry/visibility changes.
    private void Show(ArrayMesh mesh)
    {
        int slot=_shown++;
        if(slot==_pool.Count)
        {
            var inst=new MeshInstance3D{Mesh=mesh,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            _table.Board.AddChild(inst);_pool.Add((inst,mesh));
            return;
        }
        var (obj,current)=_pool[slot];
        if(current!=mesh){obj.Mesh=mesh;_pool[slot]=(obj,mesh);}
        if(slot>=_previous)obj.Visible=true;
    }
    private bool Reduced=>_table.FastMotion && _table.Quality<2 && _table.Zoom<9;
    private bool InView(int id)=>Reduced && _table.Perspective && _table.Zoom>=5.1f ?
        _table.TownInFrame(id) : new Rect2(-446,-262,2492,1424).HasPoint(_table.Project(id));
    private void PlaceTown(Simulation sim,Place p)
    {
        var r=sim.R(p.Id);
        bool shared=sim.SharesGround(sim.Controller(p.Id));
        bool works=shared && r.Arsenal+r.Industry+r.Refinery>0 || p.Flags.Contains('i') && p.Value>=5;
        bool detailed=_table.Zoom>=5.1f && _table.Quality>=1 || _table.Zoom>9;
        var key=new TownKey(p.Id,_table.GridStep,detailed,works,shared && r.Depot>0,detailed && sim.Weather(p.Id)=="严寒",detailed && Reduced);
        if(!_towns.TryGetValue(key,out var site))
        {
            bool major=Nations[p.Tag].Population>=12 || p.Flags.Contains('i') && p.Value>=7 && !p.Capital;
            int level=!p.IsHub?0:p.Value>=7 && major?3:p.Value>=4?2:1;
            site=ModelBuilder.Settlement(_table,p,level,detailed,key.Works,key.Depot,key.Winter,key.Moving);
            if(_towns.Count>=450)_towns.Remove(_townOrder.Dequeue());
            _townOrder.Enqueue(key);_towns[key]=site;
        }
        if(site.Mesh==null)return;
        Show(site.Mesh);
        if(site.Plume is {} stack)_table.Smokestacks.Add((p.Id,stack));
    }
    public void Sync(Simulation sim)
    {
        _previous=_shown;
        _shown=Trees=0;
        _table.Smokestacks.Clear();
        if(Enabled && _table.Mode!=WarTable.NavalMode && _table.Zoom>.82f && !Atlas)
        {
            foreach(var p in Hubs)
            {
                if(_shown==Capacity)break;
                if(_table.Mode==0 && _table.Zoom<2.36f && p.Value<9)continue;
                if(p.Id==0 || p.Value<(_table.Zoom>3?2:_table.Zoom>1.7f?4:7) || !InView(p.Id))continue;
                PlaceTown(sim,p);
            }
            if(_shown<Capacity && _table.Zoom>=3)
            {
                if(_sites!=(sim.S,sim.S.Revision))
                {
                    _outposts=Map.Where(p=>p.Id>0 && !p.IsHub &&
                        sim.R(p.Id) is {Industry:>0} or {Arsenal:>0} or {Refinery:>0} or {Depot:>0}).ToArray();
                    _sites=(sim.S,sim.S.Revision);
                }
                foreach(var p in _outposts)
                {
                    if(_shown==Capacity)break;
                    if(InView(p.Id) && sim.SharesGround(sim.Controller(p.Id)))PlaceTown(sim,p);
                }
            }
            ShowCanopy(sim);
        }
        for(int i=_shown;i<_previous;i++)_pool[i].Instance.Visible=false;
    }
}

