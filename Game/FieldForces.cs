using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public sealed partial class FieldStage
{
    public bool CombatantsOnly;
    private readonly record struct Formation(Army Unit,Engagement? Battle,Vector2 Position,Vector2 Screen,
        float Rank,string Tag,bool Ours,bool Moving);
    private readonly List<Formation> _columns=[];
    private readonly List<(Vector2 point,float radius,int battle)> _occupied=[];
    private readonly record struct Contact(Engagement Battle,Contingent Line,bool Shared);
    private readonly Dictionary<int,Contact> _fighting=[];
    private readonly HashSet<int> _modeledFire=[];
    private readonly record struct Pursuit(Vector2 Target,Vector2 Contact,int Exit,bool Caught);
    private readonly Dictionary<int,Pursuit> _chases=[];
    private readonly ArrayMesh _retreat=ModelBuilder.Streamer("fbaa39"),_chase=ModelBuilder.Streamer("e84a2d");

    private void FormUp(Simulation game)
    {
        _stacks.Clear();_occupied.Clear();_columns.Clear();_fighting.Clear();_chases.Clear();
        foreach(var b in game.S.Battles)
        {
            if(!Seen(game,b))continue;
            bool shared=game.GroundBattleShared(b);
            foreach(var line in b.Troops)
                if(line.Left<0 && line.Committed>0)_fighting[line.Unit]=new(b,line,shared);
        }
        // Rank visible formations together, across both sides. This keeps a
        // large allied rear area from exhausting the budget before defenders.
        foreach(var c in game.Active)
        {
            bool ours=game.Player==c;
            if(!ours && CombatantsOnly && game.Player is {} player && !player.Hostile(c.Tag))continue;
            bool known=Friendly(game,c);
            foreach(var a in c.Armies)
            {
                if(a.Afloat || !InView(At(a.At),380) && (a.To<=0 || !InView(At(a.To),380)))continue;
                if(!known && !game.InSight(game.Player!,c,a.At))continue;
                // A sighting at the origin does not disclose a destination
                // outside the observer's contact area.
                bool moving=a.To>0 && a.ArrivesAt>a.DepartedAt && Map[a.At].Adjacent.Contains(a.To) &&
                    (known || game.InSight(game.Player!,c,a.To));
                var battle=a.To>0?null:_fighting.GetValueOrDefault(a.Id).Battle;
                var position=moving?Seat(a):battle is {Landing:false}?
                    LinePost(a.At,a.At==battle.To?battle.From:battle.To):Berth(a.At);
                var screen=_map.Project(position.X,position.Y,_map.Ground(position.X,position.Y));
                if(!Window.Grow(-68).HasPoint(screen))continue;
                if(moving && a.Retreat is {Pursuer:>0} r && (r.PursuitAt>game.TotalHours || r.Caught==game.D && r.Caught>0))
                {
                    // Size the detachment once at the forecast contact. Keep
                    // the muzzle trained on the moving rear of the column.
                    float when=Math.Max(r.PursuitAt,r.CaughtAt);
                    float portion=Math.Clamp((when-a.DepartedAt)/(a.ArrivesAt-a.DepartedAt),0,1);
                    var contact=Berth(a.At).Lerp(Berth(a.To),portion);
                    _chases[r.Pursuer]=new(position,contact,r.To,r.Caught>0 && r.Caught==game.D);
                }
                float rank=(moving && a.Retreat!=null?-1:battle!=null?0:moving?2:4)+(ours?0:.24f)+
                    screen.DistanceSquaredTo(WarTable.ScreenMid)/1200000f;
                if(battle?.Lead==a.Id)rank-=.2f;
                if(a.Type=="armor")rank-=.09f;
                _columns.Add(new(a,battle,position,screen,rank,c.Tag,ours,moving));
            }
        }
        // A pursuit is a detachment from the occupied tile. The parent
        // army stays there and can never be displayed in the receiving tile.
        if(_chases.Count>0)
        {
            for(int i=0;i<_columns.Count;i++)
            {
                var col=_columns[i];
                if(col.Moving || col.Battle!=null || !_chases.TryGetValue(col.Unit.Id,out var chase))continue;
                var station=LinePost(col.Unit.At,chase.Exit,true);
                var projection=_map.Project(station.X,station.Y,_map.Ground(station.X,station.Y));
                _columns[i]=col with {Position=station,Screen=projection,Rank=col.Rank-4.9f};
            }
        }
        _columns.Sort(static (a,b)=>a.Rank!=b.Rank?a.Rank.CompareTo(b.Rank):a.Unit.Id.CompareTo(b.Unit.Id));
        int limit=_map.Software?_quality switch {0=>14,1=>22,_=>28}:36;
        if(_travel)limit=Math.Min(limit,17);
        float density=Mathf.SmoothStep(8,limit+8,_columns.Count);
        foreach(var group in _columns)
        {
            if(Formations>=limit)break;
            if(!group.Moving && _stacks.Contains(group.Unit.At))continue;
            Deploy(group,density);
        }
    }

    // An offset chosen without sampling the atlas can place a miniature on
    // the wrong side of a border. Fit its centre inside the actual cell and
    // leave as much room as possible on the approach side of the city.
    private readonly Dictionary<int,Vector2> _berths=[];
    public Vector2 Berth(int id)
    {
        if(_berths.TryGetValue(id,out var at))return at;
        var site=Map[id];
        at=At(id);
        float best=float.NegativeInfinity;
        for(int dz=-5;dz<=9;dz++)
        for(int dx=-9;dx<=9;dx++)
        {
            int x=site.X+dx,z=site.Y+dz;
            if(_map.Id(x,z)!=id)continue;
            int room=0;
            for(int s=1;s<=3;s++)
            {
                if(_map.Id(x+s,z)==id)room++;
                if(_map.Id(x-s,z)==id)room++;
                if(_map.Id(x,z+s)==id)room++;
                if(_map.Id(x,z-s)==id)room++;
            }
            float score=room*.73f-(Mathf.Abs(dx-5)+Mathf.Abs(dz-6))*.62f;
            if(score>best){best=score;at=new Vector2(x+.5f,z+.5f);}
        }
        return _berths[id]=at;
    }
    private readonly Dictionary<Army,Transform3D> _deployed=[];
    internal bool Placement(Army army,out Transform3D frame)=>_deployed.TryGetValue(army,out frame);
    internal bool OnLine(Army army)=>army.To==0 && _fighting.ContainsKey(army.Id);
    private readonly Dictionary<(int,int,bool),Vector2> _linePosts=[];
    private static readonly Vector2[] PostRim=[
        new(2,0),new(-2,0),new(0,2),new(0,-2),new(1.4f,1.4f),new(-1.4f,-1.4f),new(-1.4f,1.4f),new(1.4f,-1.4f)];

    // On tiny adjacent tiles the two normal billets can be closer together
    // than a gun barrel and a squad. Back into the available part of each
    // tile, keeping the centre of each formation inside its own boundary.
    private Vector2 LinePost(int tile,int opponent,bool chasing=false)
    {
        if(_linePosts.TryGetValue((tile,opponent,chasing),out var post))return post;
        var basePoint=Berth(tile);
        var across=Berth(opponent);
        float room=basePoint.DistanceTo(across);
        if(!chasing && room>=15.5f)return basePoint;
        var wish=basePoint+across.DirectionTo(basePoint)*(chasing?6.84f:Math.Min(5.3f,(15.5f-room)*.63f));
        post=basePoint;
        float best=float.PositiveInfinity;
        int radius=chasing?7:5;
        for(int x=-radius;x<=radius;x++)
        for(int z=-radius;z<=radius;z++)
        {
            var point=basePoint+new Vector2(x,z);
            if(_map.Id((int)point.X,(int)point.Y)!=tile)continue;
            float score=point.DistanceSquaredTo(wish)+Math.Max(0,3.3f-point.DistanceTo(At(tile)))*2.31f;
            // Three occupied files should fit the post even when the party
            // is backed up against an irregular boundary.
            if(!chasing && score<best)
                foreach(var offset in PostRim)
                    if(_map.Id((int)(point.X+offset.X),(int)(point.Y+offset.Y))!=tile)score+=2.63f;
            if(score<best){best=score;post=point;}
        }
        return _linePosts[(tile,opponent,chasing)]=post;
    }

    public Vector2 Seat(Army a)
    {
        if(_deployed.TryGetValue(a,out var station))return new(station.Origin.X,station.Origin.Z);
        if(a.To<=0 || a.ArrivesAt<=a.DepartedAt || !Map[a.At].Adjacent.Contains(a.To))return Berth(a.At);
        float t=Math.Clamp((_day*24-a.DepartedAt)/(a.ArrivesAt-a.DepartedAt),0,1);
        return Berth(a.At).Lerp(Berth(a.To),t);
    }
    private void Deploy(Formation group,float density)
    {
        var a=group.Unit;
        var battle=group.Battle;
        var pos=group.Position;
        bool heavy=a.Type is "armor" or "motor";
        bool retreat=group.Moving && a.Retreat!=null;
        bool pursuer=_chases.TryGetValue(a.Id,out var chase) && !group.Moving && battle==null;
        float phase=a.Id*1.7137f;
        float scale=_size*(heavy?1.01f:1.16f)*(.67f+.33f*Mathf.SmoothStep(3.25f,7,_map.Zoom));
        scale*=1-density*(battle!=null?.08f:group.Moving?.11f:.24f);
        int target=battle!=null?(a.At==battle.To?battle.From:battle.To):pursuer?chase.Exit:group.Moving?a.To:0;
        var objective=pursuer?chase.Target:battle is {Landing:false}?
            LinePost(target,a.At==battle.To?battle.To:battle.From):target>0?Berth(target):pos;
        float angle=target==0?.41f*Mathf.Sin(phase)+.12f:-(objective-pos).Angle();
        float distance=objective.DistanceTo(pos);
        bool fire=distance is >2.1f and <152 && (pursuer && chase.Caught ||
            battle!=null && !battle.Landing && battle.Assault.Divisions>0 && battle.Garrison.Divisions>0);
        if(pursuer)scale=Math.Min(scale,Math.Max(.66f,pos.DistanceTo(chase.Contact)/(heavy?7.14f:5.52f)));
        else if(fire)scale=Math.Min(scale,distance/(heavy?7.92f:5.52f));
        float space=Math.Clamp(scale*_map.Zoom*(heavy?2.4f:1.72f),13,72);
        bool rear=false;
        foreach(var (point,radius,contact) in _occupied)
        {
            float required=space+radius;
            if(battle!=null && contact==battle.Id)required*=.61f;
            if(pursuer && contact==-a.Id-2)required*=.49f;
            float gap=group.Screen.DistanceSquaredTo(point);
            if(gap<required*required)return;
            if(!group.Moving && battle==null && !pursuer && contact>=0 && gap<2.63f*required*required)
                rear=true;
        }
        _occupied.Add((group.Screen,space,retreat?-a.Retreat!.Pursuer-2:battle?.Id??-1));
        if(!group.Moving)_stacks.Add(a.At);

        if(rear)scale*=.84f;
        var kit=Livery(group.Tag);
        var anchor=Place(OnGround(pos,.08f),scale,angle);
        _deployed[a]=anchor;
        bool walking=group.Moving && _march;
        var post=battle==null?default:_fighting[a.Id];
        // The daily exchange records rounds loaded for this unit. A
        // third-party sighting does not disclose ammunition or orders.
        bool loaded=battle==null || !post.Shared || post.Line.RequestedRounds<=0 || post.Line.Loaded>0;
        Vector3? aim=fire?OnGround(objective,.62f):null;
        bool dismounted=false;
        if(heavy)
        {
            Armor(kit,anchor,phase,walking,aim,a.Type=="motor",retreat,loaded);
            if(a.Type=="motor" && aim.HasValue)
            {
                var scout=anchor*Place(new(1.76f,0,1.42f));
                var point=new Vector2(scout.Origin.X,scout.Origin.Z);
                if(_map.Id((int)point.X,(int)point.Y)==a.At)
                {
                    scout.Origin=OnGround(point,.08f);
                    Rifleman(kit,scout,phase+.31f,false,aim,false,Volley(phase+.31f,loaded));
                    dismounted=true;
                }
            }
        }
        else if(fire && battle!=null)
            Infantry(kit,anchor,group,post,objective,phase,loaded);
        else
        {
            int soldiers=rear || _map.Zoom<3.84f?1:_map.Zoom<5.66f || density>.56f && !fire?2:3;
            for(int i=0;i<soldiers;i++)
            {
                var shift=group.Moving?
                    new Vector3(((soldiers-1)*.5f-i)*(retreat?1.28f:1.09f),0,i%2==0?-.274f:.321f):
                    i switch {0=>new Vector3(.48f,0,.03f),1=>new(-.76f,0,-.81f),_=>new(-.98f,0,.95f)};
                var man=anchor*Place(shift);
                var foot=new Vector2(man.Origin.X,man.Origin.Z);
                if(_map.Id((int)foot.X,(int)foot.Y)==0)
                {
                    if(i>0)continue;
                    foot=pos;
                }
                man.Origin=OnGround(foot,.08f);
                Rifleman(kit,man,phase+.742f*i,walking,aim,retreat,aim.HasValue?Volley(phase+.742f*i,true):default);
            }
        }
        if(fire && battle!=null && (a.Type!="motor" || dismounted))_modeledFire.Add(battle.Id);
        if(retreat || pursuer || _map.Zoom>5.2f || group.Ours && _map.Zoom>3.6f)
        {
            var staff=anchor*Place(new(heavy?-2.24f:-1.1f,0,heavy?-.88f:-.64f),.89f,-angle);
            var basePoint=new Vector2(staff.Origin.X,staff.Origin.Z);
            staff.Origin=OnGround(group.Moving?basePoint:InsidePost(a.At,pos,basePoint));
            Banner(kit,staff,phase,retreat?_retreat:pursuer?_chase:null);
        }
        Formations++;
    }

    private void Banner(ServiceKit kit,Transform3D anchor,float phase,ArrayMesh? streamer)
    {
        Show(_mast,anchor);
        if(streamer!=null)Show(streamer,anchor*Place(new(0,2.47f,0),1,.32f*Mathf.Sin(5.67f*_time+phase),0,-.18f));
        var cloth=anchor*Place(new(0,3.31f,0));
        for(int i=0;i<5;i++)
        {
            float t=phase+4.67f*_time-i*.94f;
            var local=cloth*Place(Vector3.Zero,1,.48f*Mathf.Sin(t),0,.116f*Mathf.Cos(t)-.08f);
            Show(kit.Cloth[i],local);
            cloth.Origin=local*new Vector3(.222f,0,0);
        }
    }
    private readonly ArrayMesh _upperTracks=ModelBuilder.Treads(true),_lowerTracks=ModelBuilder.Treads(false),
        _wheel=ModelBuilder.Hubs(true),_sprocket=ModelBuilder.Hubs(false),_rifle=ModelBuilder.Rifle();

    private void Armor(ServiceKit kit,Transform3D anchor,float phase,bool driving,Vector3? aim,bool truck,bool retreat,bool loaded)
    {
        float speed=retreat?1.36f:1;
        float bob=driving?.024f*Mathf.Sin(14*_time*speed+phase):.003f*Mathf.Sin(7*_time+phase);
        float scale=anchor.Basis.X.Length();
        Show(_shadow,anchor*Stretch(new(.06f,.02f,.08f),2.64f,1,1.39f));
        var hull=anchor*Place(new(0,bob,0),1,0,.5f*bob,.52f*bob);
        Show(truck?kit.Lorry:kit.Hull,hull);
        float roll=driving?-_time*5.71f*speed:0;
        if(!truck)
        {
            float travel=driving?(Cycle(-roll*1.44f)-.5f)*.211f:0;
            Show(_upperTracks,hull*Place(new(travel,0,0)));
            Show(_lowerTracks,hull*Place(new(-travel,0,0)));
        }
        if(driving && _map.Zoom>6.37f)
        {
            if(truck)
                for(int i=0;i<3;i++)
                    Show(_wheel,hull*Place(new(i==2?1.63f:-1.83f+i*.8f,.46f,0),1,0,0,roll*.71f));
            else for(int i=0;i<6;i++)Show(_sprocket,hull*Place(new((i-2.5f)*.61f,.41f,0),1,0,0,roll));
        }

        if(!truck)
        {
            float pulse=Cycle(.359f*_time+phase);
            float scan=Mathf.SmoothStep(.18f,.42f,Math.Min(pulse,1-pulse));
            float turn=aim.HasValue?.135f*scan*Mathf.Sin(_time*2+phase):driving?.14f*Mathf.Sin(_time+phase):
                .52f*Mathf.Sin(_time*.72f+phase)+.096f*Mathf.Cos(_time*1.9f);
            var turret=hull*Place(new(.16f,1.45f,0),1,turn);
            Show(kit.Turret,turret);
            float recoil=0,pitch=.096f+.045f*Mathf.Sin(_time+phase);
            if(aim is {} target)
            {
                if(loaded)recoil=.36f*(1-Mathf.SmoothStep(.017f,.142f,pulse));
                var local=anchor.AffineInverse()*target;
                pitch=Math.Clamp(Mathf.Atan2(local.Y-1.91f,Math.Max(2.74f,local.X-1.1f))+.124f,-.19f,.32f);
            }
            var tube=turret*Place(new(.95f-recoil,.46f,0),1,0,0,pitch);
            Show(_barrel,tube);
            var muzzle=tube*Place(new(2.71f,0,0));
            if(Formations==0)Inspector=muzzle.Origin;
            if(loaded && aim is {} ground && pulse<.42f)
            {
                if(pulse<.061f)
                {
                    Show(_fire,muzzle*Stretch(new(.71f,0,0),1.24f,.44f,.44f));
                    Show(_light,muzzle*Stretch(new(.44f,0,0),.86f,.27f,.27f));
                }
                Show(_white,muzzle*Place(new(.81f+3.2f*pulse,1.9f*pulse,.073f),.24f+pulse*1.65f));
                // The projectile starts at this gun's muzzle, clears the
                // local skyline, then hands its clock to a single impact.
                float u=pulse/.143f;
                if(u<1)
                {
                    float arc=Math.Clamp(muzzle.Origin.DistanceTo(ground)*.032f,.26f*scale,1.68f*scale);
                    var rise=Vector3.Up*(4*u*(1-u)*arc);
                    var start=muzzle.Origin+rise;
                    Tracer(start,ground+rise,u,1.61f*scale);
                    Show(_light,Place(start.Lerp(ground+rise,u),.153f*scale));
                }
                else Impact(ground,(pulse-.143f)/.277f,scale);
            }
        }
        else if(Formations==0)Inspector=hull.Origin;
        for(int j=0;j<3;j++)
        {
            float t=Cycle(_time*.89f+phase+j*.3333f);
            float puff=Mathf.Sin(t*Mathf.Pi);
            var p=new Vector3(-2.1f-(driving?2.46f:.56f)*t,1.16f+1.39f*t,.73f+.18f*Mathf.Sin(_time*3+t*6));
            Show(_smoke,anchor*Place(p,.055f+.27f*puff));
            if(driving)Show(_dust,anchor*Place(new(-2.31f-t*2.8f,.16f+t*.55f,j%2==0?-.93f:.93f),.56f*puff+.05f));
        }
    }

    // Two-link inverse kinematics. In stance the sole tracks the ground,
    // in swing the foot clears it and rolls onto its heel before planting.
    private void Rifleman(ServiceKit kit,Transform3D anchor,float phase,bool walking,Vector3? aim,bool retreat,Drill drill)
    {
        bool firing=aim.HasValue;
        float gait=Cycle(_time*(retreat?1.41f:.97f)+phase);
        float breath=Mathf.Sin(2.72f*_time+phase);
        float recoil=firing && drill.Age<.206f?Mathf.SmoothStep(-.009f,.046f,drill.Age)*
            (1-Mathf.SmoothStep(.045f,.206f,drill.Age))*(drill.Automatic?.065f:.147f):0;
        float height=walking?.976f-.052f*Mathf.Cos(gait*Mathf.Tau*2):
            firing?.916f-.339f*drill.Kneel+.03f*breath-.055f*drill.Duck-.078f*drill.Step:1.052f;
        float scale=anchor.Basis.X.Length();
        Vector3 hip=new(-.063f*drill.Kneel,height,walking?.058f*Mathf.Sin(Mathf.Tau*gait):-.048f*drill.Kneel);
        Show(_shadow,anchor*Stretch(new(.091f,.015f,.028f),.59f,1,.434f));
        // Place both soles on the slope before solving either knee. Lower
        // the pelvis on a long stride so the planted leg keeps its length.
        Span<(Vector3 Foot,float Roll)> boots=stackalloc (Vector3,float)[2];
        for(int s=-1;s<=1;s+=2)
        {
            float t=Cycle(gait+(s==1?0:.5f));
            float lift=t<.54f?0:Mathf.Sin((t-.54f)/.46f*Mathf.Pi);
            float travel=t<.54f?.36f-.72f*t/.54f:Mathf.Lerp(-.36f,.36f,Mathf.SmoothStep(.54f,1,t));
            float stride=s<0?drill.LeadFoot:drill.TrailFoot;
            float roll=s<0?0:drill.Kneel;
            float fwd=walking?travel:firing?stride-s*(.246f+.247f*drill.Kneel):-.131f*s;
            float raise=walking?lift*.215f:s<0?drill.LeadRise:drill.TrailRise+.146f*roll;
            var foot=new Vector3(Math.Clamp(fwd,hip.X-.84f,hip.X+.84f),.096f+raise,s*.172f);
            if((walking || firing) && _map.Zoom>5)
            {
                var world=anchor*foot;
                foot.Y+=Math.Clamp((_map.Ground(world.X,world.Z)-anchor.Origin.Y+.08f)/scale,-.13f,.12f);
            }
            float span=foot.X-hip.X;
            hip.Y=Math.Min(hip.Y,foot.Y+Mathf.Sqrt(1.0395f-span*span-hip.Z*hip.Z));
            boots[(s+1)/2]=(foot,walking?(t-.83f)*lift*1.62f:-.73f*roll);
        }
        for(int s=-1;s<=1;s+=2)
        {
            var (foot,roll)=boots[(s+1)/2];
            var pelvis=hip+new Vector3(0,0,s*.172f);
            var d=foot-pelvis;
            float h=Mathf.Sqrt(Math.Max(.0001f,.26f-d.LengthSquared()*.25f));
            var knee=pelvis+d*.5f+new Vector3(-d.Y,d.X,0).Normalized()*h;
            Show(kit.Thigh,anchor*Leg(pelvis,knee));
            Show(kit.Shin,anchor*Leg(knee,foot));
            Show(_boot,anchor*Place(foot,1,s*.077f,0,roll));
        }
        float twist=walking?.153f*Mathf.Sin(gait*Mathf.Tau):.046f*breath+.19f*drill.Recover;
        float lean=-.138f-.47f*drill.Duck-.24f*drill.Step;
        var body=Place(hip+new Vector3(-recoil,.012f*breath,0),1,twist,0,
            (walking?(retreat?-.287f:-.148f):firing?lean:.014f*breath)+recoil);
        Show(kit.Coat,anchor*body);
        var head=anchor*body*Place(new(.012f,.896f,firing?.071f:0),1,firing?-twist:(retreat?.57f:.32f)*Mathf.Sin(.87f*_time+phase),
            0,.053f*breath+(walking?.094f:firing?-.73f*lean:0));
        Show(kit.Head,head);
        if(Formations==0)Inspector=head*new Vector3(.23f,.24f,0);

        // The stock stays against the shoulder. The trigger and fore-end
        // define the wrists, then each elbow bends outwards and down.
        var pivot=body*new Vector3(.068f,firing?.818f-.205f*drill.Recover:.537f,.219f);
        Transform3D rifle;
        if(aim is {} target)
        {
            var vector=anchor.AffineInverse()*target-pivot;
            float lower=.294f*drill.Recover;
            rifle=Place(pivot,1,-Mathf.Atan2(vector.Z,vector.X),0,
                Mathf.Atan2(vector.Y,new Vector2(vector.X,vector.Z).Length())+recoil-lower);
        }
        else
        {
            float swing=walking?.116f*Mathf.Sin(Mathf.Tau*gait):.034f*breath;
            rifle=Place(pivot,1,.527f+twist,0,(retreat?-.345f:walking?.202f:.546f)+swing);
        }
        var weapon=anchor*rifle;
        Show(drill.Automatic?_supportGun:_rifle,weapon);
        for(int s=-1;s<=1;s+=2)
        {
            var shoulder=body*new Vector3(.012f,.762f,s*.28f);
            var hand=rifle*new Vector3(s==1?.334f:.712f,-.049f,0);
            var arm=hand-shoulder;
            var bend=new Vector3(-.07f,-1,s*.79f).Slide(arm.Normalized()).Normalized();
            var elbow=shoulder+arm*.5f+bend*Mathf.Sqrt(Math.Max(.005f,.213f-arm.LengthSquared()*.25f));
            Show(kit.Upper,anchor*Sleeve(shoulder,elbow));
            Show(kit.Lower,anchor*Sleeve(elbow,hand));
        }
        if(aim is {} mark && drill.Age<.57f)
            RifleShot(weapon,mark,drill,scale);
    }
    private static Transform3D Leg(Vector3 origin,Vector3 end)
    {
        var d=end-origin;
        var rotation=new Basis(new Quaternion(Vector3.Down,d.Normalized()));
        return new(rotation*Basis.FromScale(new(1,d.Length()/.51f,1)),origin);
    }
    private static Transform3D Sleeve(Vector3 origin,Vector3 end)
    {
        var d=end-origin;
        var rotation=new Basis(new Quaternion(Vector3.Right,d.Normalized()));
        return new(rotation*Basis.FromScale(new(d.Length(),1,1)),origin);
    }
}
