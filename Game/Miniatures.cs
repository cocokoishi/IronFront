using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

/// <summary>Small, independent tabletop meshes. All vertices are generated in local space.</summary>
internal sealed class ModelBuilder
{
    private readonly List<Vector3> _v=[];
    private readonly List<Color> _c=[];
    private static readonly Vector3 Light=new Vector3(-.6f,.9f,-.43f).Normalized();
    public Color Paint(string hex) => new Color(hex);
    private void Tri(Vector3 a,Vector3 b,Vector3 c,Color ink, float l=1)
    {
        _v.Add(a);_v.Add(b);_v.Add(c);
        Color shaded=new(ink.R*l,ink.G*l,ink.B*l,1);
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

    private void Flag(float x,float y,float z,string cloth)
    {
        Rod(new(x,y,z),new(x,y+1.8f,z),.028f,"393632",5);
        Block(x+.47f,y+1.15f,z,.91f,.63f,.058f,cloth);
        Block(x+.47f,y+1.65f,z,.92f,.07f,.062f,"e8dec1");
        Block(x+.47f,y+1.2f,z,.92f,.06f,.062f,"d9b878");
        Rod(new(x,y+1.78f,z),new(x,y+1.91f,z),.07f,"dbbc78");
    }

    public ArrayMesh Make()
    {
        var arrays=new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=_v.ToArray();
        arrays[(int)Mesh.ArrayType.Color]=_c.ToArray();
        var mesh=new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        mesh.SurfaceSetMaterial(0,new StandardMaterial3D {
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

    public static ArrayMesh Tank(string paint)
    {
        var b=new ModelBuilder();
        foreach(int side in new[]{-1,1})
        {
            b.Block(0,.05f,side*.87f,3.85f,.8f,.56f,"282924",.96f);
            b.Block(.02f,.82f,side*.87f,4.14f,.12f,.62f,paint);
            for(int i=0;i<6;i++)
            {
                float x=(i-2.5f)*.6f;
                b.Rod(new(x,.38f,side*1.13f),new(x,.38f,side*1.22f),.277f,"59594c",7);
                b.Rod(new(x,.38f,side*1.21f),new(x,.38f,side*1.25f),.115f,"a79c7f",6);
            }
        }
        b.Block(0,.53f,0,4.13f,.86f,1.85f,paint,.82f);
        b.Block(0,1.31f,0,3.63f,.21f,1.95f,"626553",.92f);
        b.Rod(new(.14f,1.5f,0),new(.14f,2.21f,0),1.02f,paint,9,.77f);
        b.Rod(new(-.07f,2.21f,.13f),new(-.07f,2.37f,.13f),.32f,"454b43");
        b.Block(.94f,1.65f,0,.54f,.46f,.74f,"535c53");
        b.Rod(new(.95f,1.89f,0),new(3.74f,2.25f,0),.124f,"353e38");
        b.Rod(new(3.46f,2.22f,0),new(3.8f,2.26f,0),.164f,"5b6054");
        for(int i=0;i<5;i++)b.Block(-1.5f,1.52f,(i-2)*.24f,.52f,.07f,.13f,"393d36");
        b.Rod(new(-.62f,2.01f,-.35f),new(-.92f,3.34f,-.35f),.037f,"40382c",5);
        return b.Make();
    }
    public static ArrayMesh Infantry(string paint)
    {
        var b=new ModelBuilder();
        for(int i=0;i<3;i++)
        {
            float x=i==0?.77f:-.94f,z=i==0?0:(i==1?-.74f:.86f);
            foreach(float d in new[]{-.20f,.2f})
            {
                b.Block(x+d,.01f,z,.27f,.41f,.39f,"3a362c");
                b.Rod(new(x+d,.35f,z),new(x+d*.66f,1.13f,z-.03f),.158f,paint,6,1.25f);
            }
            b.Block(x,.94f,z,.82f,.94f,.63f,paint,.8f);
            b.Block(x,1.18f,z,.82f,.14f,.65f,"533e2b");
            b.Block(x,1.32f,z-.42f,.7f,.62f,.33f,"6d6046");
            b.Rod(new(x,1.84f,z+.04f),new(x,2.24f,z+.06f),.264f,"bd9472",8);
            b.Rod(new(x,2.15f,z+.02f),new(x,2.25f,z+.02f),.398f,"414a3b",8,.91f);
            b.Rod(new(x,2.23f,z+.02f),new(x,2.49f,z+.02f),.355f,paint,8,.62f);
            b.Rod(new(x-.32f,1.74f,z),new(x-.19f,1.42f,z+.45f),.15f,paint,6);
            b.Rod(new(x+.32f,1.75f,z),new(x+.3f,1.73f,z+.48f),.15f,paint,6);
            b.Rod(new(x-.5f,1.16f,z+.43f),new(x+.54f,1.96f,z+.45f),.085f,"603a29",5);
            b.Rod(new(x+.31f,1.8f,z+.45f),new(x+1.14f,2.43f,z+.49f),.052f,"292d2b",5);
        }
        b.Flag(-1.32f,1.8f,.22f,paint);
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
    public static ArrayMesh Aircraft()
    {
        var b=new ModelBuilder();
        b.Rod(new(-2,.45f,0),new(1.58f,.45f,0),.135f,"b8bbae",8,2);
        b.Block(-.12f,.49f,0,.83f,.12f,5.07f,"a1a393",.76f);
        b.Block(-1.58f,.56f,0,.57f,.11f,1.76f,"696e63",.8f);
        b.Block(-1.7f,.6f,0,.72f,.59f,.12f,"656653",.58f);
        b.Block(.46f,.61f,0,.85f,.27f,.35f,"334950",.56f);
        foreach(float z in new[]{-.96f,.96f})
            b.Rod(new(-.45f,.5f,z),new(.83f,.52f,z),.18f,"565f58",7,1.31f);
        return b.Make();
    }
}

public sealed class Miniatures
{
    private readonly WarTable _table;
    private readonly ArrayMesh[] _towns=[ModelBuilder.Town(4),ModelBuilder.Town(8),ModelBuilder.Town(15)];
    private readonly Dictionary<(string,bool),ArrayMesh> _units=[];
    private readonly ArrayMesh _ship=ModelBuilder.Warship(),_plane=ModelBuilder.Aircraft();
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
        return new Vector3(x,_table.Elevation(x,z)+offset,z);
    }
    public void Sync(Simulation sim)
    {
        _shown=0;
        if(Enabled && _table.Mode==WarTable.NavalMode)
        {
            foreach(var zone in Oceans.Waters)
            {
                var lead=sim.AtSea(zone.Id).FirstOrDefault();
                if(lead==null)continue;
                float x=(float)(zone.Longitude+180)*Width/360,z=(84-(float)zone.Latitude)*32;
                if(!new Rect2(-446,-262,2492,1424).HasPoint(_table.Project(x,z,0)))continue;
                int number=Math.Clamp((int)(sim.LocalPower(lead,zone.Id)/12)+1,1,4);
                float scale=Math.Clamp(1/_table.Zoom,.7f,2f);
                for(int i=0;i<number;i++)
                {
                    float dx=(i-(number-1)*.5f)*29*scale,dz=52*scale+(i%2)*16;
                    if(_table.Id((int)(x+dx),(int)(z+dz))==0)
                        Show(_ship,new Vector3(x+dx,1,z+dz),scale*6.5f,Mathf.Pi*.13f);
                }
            }
        }
        else if(Enabled && _table.Zoom>.82f && !Atlas)
        {
            float scale=Mathf.Clamp(1/Mathf.Sqrt(_table.Zoom),.48f,.95f);
            foreach(var p in Hubs)
            {
                if(_table.Mode==0 && _table.Zoom<2.36f && p.Value<9)continue;
                if(p.Id==0 || p.Value<(_table.Zoom>3?2:_table.Zoom>1.7f?4:7) || !InView(p.Id))continue;
                Show(_towns[p.Value>=8?2:p.Value>=5?1:0],Point(p.Id),scale*3.2f,.13f*(p.Id%6));
            }
            var used=new HashSet<int>();
            if(_table.Zoom>(_table.Mode==0?2.21f:1.24f))
            foreach(var c in sim.Active.OrderByDescending(c=>c.Tag==sim.S.Player))
            foreach(var a in c.Armies.OrderByDescending(a=>a.Divisions))
            {
                if(_shown>=210 || !InView(a.At) || !used.Add(a.At))continue;
                if(c.Tag!=sim.S.Player && sim.S.Player!="" && sim.S.Fog && !sim.Allies(c,sim.Player!) &&
                    !Map[a.At].Adjacent.Any(i=>sim.R(i).Control==sim.S.Player))continue;
                bool heavy=a.Type is "armor" or "motor";
                if(!heavy && _table.Zoom<2.08f)continue;
                Color national=_table.Tint(c.Tag);
                string color=national.Lerp(new Color("5e6450"),.58f).ToHtml(false);
                if(!_units.TryGetValue((color,heavy),out var mesh))
                    _units[(color,heavy)]=mesh=heavy?ModelBuilder.Tank(color):ModelBuilder.Infantry(color);
                Show(mesh,Point(a.At,4*scale,12*scale,.55f),scale*(heavy?6.5f:6.2f),a.Id%2==0?-.46f:.38f);
            }
            if(_table.Mode!=0 || _table.Zoom>=2.3f)
            foreach(var c in sim.Active.Where(c=>c.Def.GreatPower && c.Ships>22))
            {
                int port=sim.Lands(c.Tag).Where(i=>Map[i].Port && InView(i)).OrderByDescending(i=>Map[i].Value).FirstOrDefault();
                if(port<=0)continue;
                for(int i=0;i<16;i++)
                {
                    float x=Map[port].X+Mathf.Sin(i*2.4f)*(22+i*3);
                    float y=Map[port].Y+Mathf.Cos(i*2.4f)*(22+i*3);
                    if(_table.Id((int)x,(int)y)!=0)continue;
                    Show(_ship,new Vector3(x,1,y),scale*5,.37f);break;
                }
            }
            if(_table.Mode==6 || _table.Zoom>2.2f)
                foreach(var b in sim.S.Battles.Where(x=>InView(x.To)).Take(8))
                    Show(_plane,Point(b.To,-9,2,24),scale*6,-.35f);
        }
        for(int i=_shown;i<_pool.Count;i++)_pool[i].Visible=false;
    }
}

