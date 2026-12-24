using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

// A transparent 3D pass sharing the survey camera's frustum. On a stationary
// camera it is independent of all terrain rasterization and text layout.
public sealed partial class FieldStage
{
    private sealed class Instances
    {
        private readonly MultiMesh _mesh;
        private int _capacity=4,_count,_next;
        private float[] _matrices=new float[12*4];
        public Instances(Node parent,ArrayMesh geometry)
        {
            _mesh=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,Mesh=geometry,InstanceCount=_capacity};
            parent.AddChild(new MultiMeshInstance3D{Multimesh=_mesh,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
        }
        public void Place(Transform3D tr)
        {
            // Godot stores each 3D instance as three affine rows. Accumulate
            // them directly so a whole squad shares a single native upload.
            int i=12*_next++;
            if(i==_matrices.Length)Array.Resize(ref _matrices,i*2);
            var m=_matrices;
            var a=tr.Basis.Row0;
            var b=tr.Basis.Row1;
            var c=tr.Basis.Row2;
            m[i]=a.X;m[i+1]=a.Y;m[i+2]=a.Z;m[i+3]=tr.Origin.X;
            m[i+4]=b.X;m[i+5]=b.Y;m[i+6]=b.Z;m[i+7]=tr.Origin.Y;
            m[i+8]=c.X;m[i+9]=c.Y;m[i+10]=c.Z;m[i+11]=tr.Origin.Z;
        }
        public void Finish()
        {
            if(_capacity<_next)_mesh.InstanceCount=_capacity=_matrices.Length/12;
            if(_next>0)_mesh.Buffer=_matrices;
            if(_count!=_next)_mesh.VisibleInstanceCount=_next;
            _count=_next;
            _next=0;
        }
    }

    private sealed class ServiceKit(string tone,string pennant,string tag)
    {
        public readonly ArrayMesh Hull=ModelBuilder.Hull(tone),Turret=ModelBuilder.Turret(tone,pennant),
            Coat=ModelBuilder.Coat(tone),Head=ModelBuilder.Helmet(tone),Thigh=ModelBuilder.Thigh(tone),
            Shin=ModelBuilder.Shin(tone),Lorry=ModelBuilder.Lorry(tone),
            Upper=ModelBuilder.Sleeve(tone,true),Lower=ModelBuilder.Sleeve(tone,false);
        public readonly ArrayMesh[] Cloth=Enumerable.Range(0,5).Select(i=>ModelBuilder.Pennant(tag,pennant,i)).ToArray();
    }
    private readonly Dictionary<ArrayMesh,Instances> _batches=[];
    private readonly Dictionary<string,ServiceKit> _kits=[];
    private readonly ArrayMesh _barrel=ModelBuilder.Barrel(),_boot=ModelBuilder.Boot(),
        _mast=ModelBuilder.Piece(Vector3.Zero,new(0,3.34f,0),.032f,"675638"),
        _shot=ModelBuilder.Piece(Vector3.Zero,Vector3.Right,.03f,"fff094"),
        _shadow=ModelBuilder.Disc("16191ec4"),_faint=ModelBuilder.Disc("111a2162"),
        _foam=ModelBuilder.Disc("b4d8d987"),_white=ModelBuilder.Puff("d8d5c53c"),
        _fire=ModelBuilder.Puff("ffad35e9"),_light=ModelBuilder.Puff("fff8c5ff"),
        _smoke=ModelBuilder.Puff("423d38a6"),_dust=ModelBuilder.Puff("beaa83a3"),
        _ship=ModelBuilder.Warship(),_prop=ModelBuilder.Propeller();
    private readonly WarTable _map;
    private readonly SubViewport _view;
    private readonly Node3D _scene;
    public readonly Camera3D Lens;
    public Texture2D Texture=>_view.GetTexture();
    public int Frames { get; private set; }
    public int Count { get; private set; }
    public int Formations { get; private set; }
    public int Sorties { get; private set; }
    public int Ships { get; private set; }
    public Vector3 Inspector { get; private set; }
    private double _last=-5;
    private float _time,_day,_size;
    private bool _march;
    private int _quality=-1;
    private bool _travel,_reduced;
    public bool FastPlayback { get; set; }
    private readonly HashSet<int> _stacks=[];
    private static readonly Rect2 Window=new(-165,-136,1930,1172);
    public FieldStage(Node parent,WarTable map)
    {
        _map=map;
        _view=new SubViewport
        {
            Name="Operations",OwnWorld3D=true,TransparentBg=true,HandleInputLocally=false,
            RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled,RenderTargetClearMode=SubViewport.ClearMode.Always
        };
        parent.AddChild(_view);
        _scene=new Node3D{Name="FieldUnits"};_view.AddChild(_scene);
        Lens=new Camera3D{Name="FieldCamera",Near=.75f,Far=36000,KeepAspect=Camera3D.KeepAspectEnum.Height};
        _view.AddChild(Lens);Lens.MakeCurrent();
    }
    private void Show(ArrayMesh geometry,Transform3D tr)
    {
        if(!_batches.TryGetValue(geometry,out var batch))_batches[geometry]=batch=new(_scene,geometry);
        batch.Place(tr);
        Count++;
    }
    private ServiceKit Livery(string tag)
    {
        if(_kits.TryGetValue(tag,out var kit))return kit;
        var body=tag switch
        {
            "GER"=>"656e61","POL"=>"827859","ITA"=>"87876b","JAP"=>"938459","YUE" or "SIC"=>"727954",
            "CHI"=>"607a78","EHB"=>"a48660",
            "SOV" or "PRC"=>"80794e","ENG"=>"91815b","USA"=>"6f7446","FRA"=>"667989",
            _=>_map.Tint(tag).Lerp(new Color("77775b"),.75f).ToHtml(false)
        };
        var trim=_map.Tint(tag).Lerp(new Color("c6ae78"),.13f).ToHtml(false);
        return _kits[tag]=new(body,trim,tag);
    }
    private static Transform3D Place(Vector3 p,float size=1,float yaw=0,float roll=0,float pitch=0)
    {
        var b=new Basis(Vector3.Up,yaw);
        if(roll!=0)b*=new Basis(Vector3.Right,roll);
        if(pitch!=0)b*=new Basis(Vector3.Back,pitch);
        return new(b.Scaled(Vector3.One*size),p);
    }
    private static Transform3D Stretch(Vector3 p,float x,float y,float z,float yaw=0)
        => new(new Basis(Vector3.Up,yaw)*Basis.FromScale(new(x,y,z)),p);
    private static float Cycle(float a)=>a-Mathf.Floor(a);
    private static Vector2 At(int id)=>new(Map[id].X,Map[id].Y);
    private Vector3 OnGround(Vector2 loc,float extra=0)=>new(loc.X,_map.Ground(loc.X,loc.Y)+extra,loc.Y);
    private bool InView(Vector2 loc,float margin=0)
        =>Window.Grow(margin).HasPoint(_map.Project(loc.X,loc.Y,_map.Ground(loc.X,loc.Y)));
    public static Vector2 Position(Army a,float day)
    {
        if(a.Convoy is {} trip)
        {
            var position=trip.Position(a,day);
            return new((float)position.X,(float)position.Y);
        }
        if(a.To==0 || a.From<=0 || a.ArrivesAt<=a.DepartedAt || !Map[a.At].Adjacent.Contains(a.To))return At(a.At);
        float t=Math.Clamp((day*24-a.DepartedAt)/(a.ArrivesAt-a.DepartedAt),0,1);
        return At(a.From).Lerp(At(a.To),t);
    }
    public bool Refresh(Simulation game,double time,float fraction,bool enabled,bool running,bool changed,bool capture)
    {
        float hz=_map.Software?_map.Quality switch {0=>12,1=>20,_=>26}:60;
        bool on=enabled && (_map.Zoom>=.68f || _map.Mode==WarTable.NavalMode);
        if(!on && Count==0)return false;
        if(!capture && !changed && time-_last<1/hz-.001)return false;
        _time=(float)(time%3600);_last=time;_day=game.D+Math.Clamp(fraction,0,.999f);_march=running;
        var previous=Count;
        Count=Formations=Sorties=Ships=0;
        // Leave the strategic view to the counters. Individual vehicles
        // regain their full scale as the player descends to the field.
        _size=Math.Clamp(5.05f/Mathf.Sqrt(_map.Zoom),1.84f,5.88f)*
            (.44f+.56f*Mathf.SmoothStep(1.42f,5.88f,_map.Zoom));
        bool reduced=FastPlayback && _map.Software && _map.Quality!=2 && !capture;
        if(_quality!=_map.Quality || _travel!=_map.FastMotion || reduced!=_reduced)
        {
            _quality=_map.Quality;
            _travel=_map.FastMotion;_reduced=reduced;
            _view.Size=_travel?_map.View.Size:reduced?(_quality==0?new(576,324):new(816,459)):_quality switch {0=>new(960,540),1=>new(1280,720),_=>new(1600,900)};
            _view.Msaa3D=_quality==2 && !_travel?Viewport.Msaa.Msaa2X:Viewport.Msaa.Disabled;
        }
        _map.SetLens(Lens,_map.Center);
        _deployed.Clear();
        Swells(on);
        if(on)
        {
            if(_map.Mode!=WarTable.NavalMode)
            {
                _modeledFire.Clear();
                if(_map.Zoom>=2.56f)FormUp(game);
                Aircraft(game);
                FireAndIndustry(game);
            }
            Fleets(game);
        }
        if(Count==0 && previous==0)return false;
        foreach(var batch in _batches.Values)batch.Finish();
        _view.RenderTargetUpdateMode=SubViewport.UpdateMode.Once;
        Frames++;
        return true;
    }
}
