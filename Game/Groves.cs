using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

internal sealed partial class ModelBuilder
{
    private static readonly Color[] Needles=[new("435543"),new("4e5e45"),new("344d42"),new("516449")];
    private static readonly Color[] Leaves=[new("536737"),new("6b7347"),new("4c633c"),new("606d48"),new("43573e")];
    private void Tree(Vector3 root,float size,bool pine,bool frost,float yaw,int color,bool sparse)
    {
        int count=sparse?4:5;
        var ink=pine?Needles[color%Needles.Length]:Leaves[color%Leaves.Length];
        var tip=frost?ink.Lerp(new Color("bdc0aa"),.47f):ink;
        Span<Vector3> around=stackalloc Vector3[5];
        for(int j=0;j<count;j++)
        {
            float a=yaw+j*Mathf.Tau/count;
            around[j]=new Vector3(size*Mathf.Cos(a),0,size*Mathf.Sin(a));
        }
        Vector3 height=Vector3.Up*size;
        var crown=root+height;
        var middle=root+height*(pine?.68f:.72f);
        var baseY=root+height*.16f;
        for(int j=0;j<count;j++)
        {
            var u=around[j];var v=around[(j+1)%count];
            float light=.86f+.31f*(u+v).Normalized().Dot(Light);
            if(pine)
            {
                Tri(baseY+u*.34f,baseY+v*.34f,sparse?crown:middle+height*.07f,ink,light*.77f);
                if(!sparse)
                {
                    float branch=.291f+.021f*((j+color)%3);
                    Tri(root+height*.37f+u*branch,root+height*.37f+v*branch,root+height*.863f,ink,light*.98f);
                    Tri(root+height*.59f+u*.22f,root+height*.59f+v*.22f,crown,tip,light*1.16f);
                }
            }
            else
            {
                var a=root+height*.36f+u*.39f;
                var b=root+height*.36f+v*.39f;
                if(_moving){Tri(a,b,crown,tip,light*1.06f);continue;}
                var c=middle+u*.3f;
                var d=middle+v*.3f;
                if(!sparse)Tri(root+height*.11f,a,b,ink,light*.55f);
                Quad(a,b,d,c,ink,light*.84f);
                Tri(c,d,crown,tip,light*1.18f);
            }
        }
        // A square trunk is only distinguishable on the close camera.
        if(!sparse)
        {
            var bottom=root-height*.14f;
            Quad(bottom-around[0]*.048f,bottom+around[0]*.048f,baseY+height*.24f+around[0]*.048f,
                baseY+height*.24f-around[0]*.048f,Paint("534638"),.79f);
            Quad(bottom-around[1]*.04f,bottom+around[1]*.04f,baseY+height*.24f+around[1]*.04f,
                baseY+height*.24f-around[1]*.04f,Paint("534638"),.64f);
        }
    }

    public static (ArrayMesh? Mesh,int Count) Grove(WarTable table,int tx,int tz,int side,bool winter,bool sparse,bool moving)
    {
        var b=new ModelBuilder{_moving=moving};var shade=new ModelBuilder();
        var r=new Random(unchecked(tx*78521+tz*32233+1829));
        int trees=0;
        for(int area=0;area<36;area++)
        {
            float x=(tx+r.NextSingle())*side,z=(tz+r.NextSingle())*side;
            int region=table.Id((int)x,(int)z);
            if(region==0)continue;
            var p=Map[region];
            float moisture=p.Terrain switch
            {
                "森林" or "丛林"=>.98f,"丘陵"=>.59f,"山地"=>.36f,
                "沙漠"=>.006f,_=>p.River?.32f:.22f
            };
            float latitude=(float)Math.Abs(p.Latitude);
            if(latitude>64)moisture*=Mathf.Clamp((74-latitude)*.1f,0,1);
            if(r.NextSingle()>moisture)continue;
            float slope=table.Elevation(x,z);
            if(slope>13f && p.Terrain=="山地")continue;
            bool pine=latitude>53 || p.Terrain is "山地" or "丘陵" || latitude>35 && r.Next(5)<2;
            bool frost=winter && latitude>41;
            int count=r.Next(5,13)+(moisture>.8f?12:0);
            float radius=1.4f+r.NextSingle()*3.6f;
            float turn=r.NextSingle()*Mathf.Tau;
            for(int k=0;k<count;k++)
            {
                float ring=radius*Mathf.Sqrt(r.NextSingle()),jitter=r.NextSingle()*Mathf.Tau;
                Vector2 offset=new Vector2(Mathf.Cos(jitter)*ring,Mathf.Sin(jitter)*ring*.6f).Rotated(turn);
                float wx=x+offset.X,wz=z+offset.Y;
                int tile=table.Id((int)wx,(int)wz);
                if(tile==0)continue;
                var town=Map[Map[tile].Hub];
                if(Math.Abs(town.X-wx)<5.5f && Math.Abs(town.Y-wz)<5.1f)continue;
                float height=(.54f+r.NextSingle()*.74f)*(pine?1.18f:1);
                float ground=table.Ground(wx,wz);
                if(Math.Abs(ground-slope)>1.78f)continue;
                b.Tree(new(wx,ground-.045f,wz),height,pine,frost,jitter,k,sparse);
                if(!sparse)shade.ShadeLot(table,wx,wz,height*.6f,height*.81f);
                trees++;
            }
        }
        if(trees==0)return (null,0);
        var mesh=b.Make();if(!sparse)shade.Surface(mesh,true);
        return (mesh,trees);
    }
}

public sealed partial class Miniatures
{
    private readonly record struct Stand(int X,int Y,int Step,bool Winter,bool Sparse,bool Moving);
    private readonly Dictionary<Stand,(ArrayMesh? Mesh,int Count)> _woods=[];
    private readonly Queue<Stand> _standOrder=[];
    public int Trees { get;private set; }
    private void ShowCanopy(Simulation sim)
    {
        if(_table.Mode is not (0 or 1 or 5) || _table.Zoom<4.7f || _table.Quality==0 && _table.Zoom<7)return;
        bool sparse=_table.FastMotion || _table.Quality==0 || _table.Zoom<6.5f;
        const int size=64;
        var view=_table.ForestView;
        int l=Math.Max(0,(int)Math.Floor(view.Position.X/size));
        int t=Math.Max(0,(int)Math.Floor(view.Position.Y/size));
        int r=Math.Min(Width/size-1,(int)Math.Floor(view.End.X/size));
        int b=Math.Min(Height/size-1,(int)Math.Floor(view.End.Y/size));
        for(int j=t;j<=b;j++)
        for(int i=l;i<=r;i++)
        {
            if(_shown==Capacity)return;
            int nearest=_table.Id(i*size+size/2,j*size+size/2);
            bool winter=nearest>0 && sim.Weather(nearest)=="严寒";
            var key=new Stand(i,j,_table.GridStep,winter,sparse,Reduced);
            if(!_woods.TryGetValue(key,out var patch))
            {
                patch=ModelBuilder.Grove(_table,i,j,size,winter,sparse,key.Moving);
                if(_woods.Count>=145)_woods.Remove(_standOrder.Dequeue());
                _standOrder.Enqueue(key);_woods.Add(key,patch);
            }
            if(patch.Mesh==null)continue;
            Show(patch.Mesh);Trees+=patch.Count;
        }
    }
}
