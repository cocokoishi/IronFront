using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public sealed partial class FieldStage
{
    public bool CombatantsOnly;
    private readonly List<Vector2> _occupied=[];
    private void FormUp(Simulation game)
    {
        _stacks.Clear();_occupied.Clear();
        if(game.Player is {} player)Forces(game,player,true);
        foreach(var c in game.Active)
        {
            if(c==game.Player || _map.Zoom<1.12f && !c.Def.GreatPower)continue;
            if(CombatantsOnly && game.Player is {} playerSide && !playerSide.Hostile(c.Tag))continue;
            Forces(game,c,false);
            if(Formations>=36)break;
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
    public Vector2 Seat(Army a)
    {
        if(a.To<=0 || a.Arrive<=a.Depart || !Map[a.At].Adjacent.Contains(a.To))return Berth(a.At);
        float t=Math.Clamp((_day-a.Depart)/(a.Arrive-a.Depart),0,1);
        return Berth(a.At).Lerp(Berth(a.To),t);
    }
    private void Forces(Simulation game,Country c,bool ours)
    {
        bool friendly=ours || game.Player==null || !game.S.Fog || game.Allies(c,game.Player);
        foreach(var a in c.Armies)
        {
            if(a.Afloat)continue;
            var xy=Position(a,_day);
            if(!InView(xy) || _stacks.Contains(a.At) && a.To==0)continue;
            if(!friendly && !game.InSight(game.Player!,c,a.At))continue;
            bool heavy=a.Type is "armor" or "motor";
            if(!ours && _map.Mode==0 && _map.Zoom<2.24f && !c.AtWar && !heavy)continue;
            if(!heavy && _map.Zoom<(ours?.98f:1.59f))continue;
            _stacks.Add(a.At);
            var screen=_map.Project(xy.X,xy.Y,_map.Ground(xy.X,xy.Y));
            float space=Math.Clamp(_size*_map.Zoom*3.2f,19,82);
            bool crowded=false;
            foreach(var other in _occupied)
                if(screen.DistanceSquaredTo(other)<space*space){crowded=true;break;}
            if(crowded)continue;
            _occupied.Add(screen);
            var kit=Livery(c.Tag);
            float phase=a.Id*1.7137f;
            var battle=game.S.Battles.FirstOrDefault(b=>b.Lead==a.Id || b.To==a.At && b.Defender==c.Tag);
            int target=battle!=null?battle.To==a.At?battle.From:battle.To:a.To;
            bool walking=a.To>0 && _march;
            float angle=target==0?.41f*Mathf.Sin(phase)+.12f:-(At(target)-xy).Angle();
            float scale=_size*(heavy?1.08f:1.15f);
            scale*=.69f+.31f*Mathf.SmoothStep(3.25f,7,_map.Zoom);
            var point=Seat(a);
            var anchor=Place(OnGround(point,.08f),scale,angle);
            if(heavy)
                Armor(kit,anchor,phase,walking,battle!=null,a.Type=="motor");
            else
            {
                int soldiers=_map.Zoom<2.56f?1:_map.Zoom<4.5f?2:3;
                for(int i=0;i<soldiers;i++)
                {
                    var shift=i switch {0=>new Vector3(.5f,0,.03f),1=>new(-.75f,0,-.75f),_=>new(-.96f,0,.91f)};
                    var man=anchor*Place(shift);
                    man.Origin=OnGround(new(man.Origin.X,man.Origin.Z),.08f);
                    Rifleman(kit,man,phase+.74f*i,walking,battle!=null);
                }
            }
            if(ours && _map.Zoom>1.4f || _map.Zoom>3.6f)
                Banner(kit,anchor*Place(new Vector3(heavy?-2.47f:-1.44f,0,heavy?-.91f:-.37f),.89f,-angle),phase);
            Formations++;
        }
    }
    private void Banner(ServiceKit kit,Transform3D anchor,float phase)
    {
        Show(_mast,anchor);
        var cloth=anchor*Place(new(0,3.31f,0));
        for(int i=0;i<5;i++)
        {
            float t=phase+4.67f*_time-i*.94f;
            var local=cloth*Place(Vector3.Zero,1,.48f*Mathf.Sin(t),0,.116f*Mathf.Cos(t)-.08f);
            Show(kit.Cloth,local);
            cloth.Origin=local*new Vector3(.222f,0,0);
        }
    }
    private void Armor(ServiceKit kit,Transform3D anchor,float phase,bool driving,bool combat,bool truck)
    {
        float bob=driving?.024f*Mathf.Sin(14*_time+phase):.003f*Mathf.Sin(7*_time+phase);
        Show(_shadow,anchor*Stretch(new(.06f,.02f,.08f),2.68f,1,1.46f));
        var hull=anchor*Place(new(0,bob,0),1,0,.5f*bob,.52f*bob);
        Show(truck?kit.Lorry:kit.Hull,hull);
        float pulse=Cycle(.40f*_time+phase);
        if(!truck)
        {
            float turn=combat?.07f*Mathf.Sin(_time*2+phase):driving?.14f*Mathf.Sin(_time+phase):
                .52f*Mathf.Sin(_time*.72f+phase)+.096f*Mathf.Cos(_time*1.9f);
            var turret=hull*Place(new(.16f,1.45f,0),1,turn);
            Show(kit.Turret,turret);
            float recoil=combat?.32f*(1-Mathf.SmoothStep(.02f,.15f,pulse)):0;
            var tube=turret*Place(new(.95f-recoil,.46f,0),1,0,0,.096f+.045f*Mathf.Sin(_time+phase));
            Show(_barrel,tube);
            if(Formations==0)Inspector=tube*new Vector3(2.7f,0,0);
            if(combat && pulse<.41f)
            {
                var muzzle=tube*Place(new(2.71f,0,0));
                if(pulse<.071f)
                {
                    Show(_fire,muzzle*Stretch(new(.59f,0,0),1.24f,.44f,.44f));
                    Show(_light,muzzle*Stretch(new(.32f,0,0),.86f,.27f,.27f));
                }
                Show(_white,muzzle*Place(new(.81f+3.2f*pulse,1.9f*pulse,.073f),.24f+pulse*1.65f));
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
    private void Rifleman(ServiceKit kit,Transform3D anchor,float phase,bool walking,bool firing)
    {
        float gait=Cycle(_time*.97f+phase);
        float breath=Mathf.Sin(2.72f*_time+phase);
        float firingTime=Cycle(_time*.94f+phase);
        float recoil=firing && firingTime<.19f?(1-firingTime/.19f)*.14f:0;
        float height=walking?.99f-.044f*Mathf.Cos(gait*Mathf.Tau*2):firing?.872f:1.052f;
        Vector3 hip=new(0,height,walking?.058f*Mathf.Sin(Mathf.Tau*gait):0);
        Show(_shadow,anchor*Stretch(new(.091f,.015f,.028f),.59f,1,.434f));
        for(int s=-1;s<=1;s+=2)
        {
            float t=Cycle(gait+(s==1?0:.5f));
            float lift=t<.54f?0:Mathf.Sin((t-.54f)/.46f*Mathf.Pi);
            float travel=t<.54f?.36f-.72f*t/.54f:Mathf.Lerp(-.36f,.36f,Mathf.SmoothStep(.54f,1,t));
            var pelvis=hip+new Vector3(0,0,s*.172f);
            var foot=new Vector3(walking?travel:s*(firing?-.295f:-.131f),.092f+(walking?lift*.215f:0),s*.172f);
            var d=new Vector2(foot.X-pelvis.X,foot.Y-pelvis.Y);
            float h=Mathf.Sqrt(Math.Max(.0001f,.26f-d.LengthSquared()*.25f));
            var joint=d*.5f+new Vector2(-d.Y,d.X).Normalized()*h;
            var lower=d-joint;
            var knee=pelvis+new Vector3(joint.X,joint.Y,(foot.Z-pelvis.Z)*.54f);
            Show(kit.Thigh,anchor*Place(pelvis,1,0,0,Mathf.Atan2(joint.X,-joint.Y)));
            Show(kit.Shin,anchor*Place(knee,1,0,0,Mathf.Atan2(lower.X,-lower.Y)));
            Show(_boot,anchor*Place(foot,1,s*.077f,0,walking?(t-.83f)*lift*1.62f:0));
        }
        float twist=walking?.10f*Mathf.Sin(gait*Mathf.Tau):.046f*breath;
        var body=anchor*Place(hip+new Vector3(-recoil,.012f*breath,0),1,twist,0,
            (walking?-.107f:firing?-.061f:.014f*breath)+recoil);
        Show(kit.Coat,body);
        var head=body*Place(new(.012f,.896f,0),1,firing?0:.32f*Mathf.Sin(.87f*_time+phase),0,.053f*breath);
        Show(kit.Head,head);
        if(Formations==0)Inspector=head*new Vector3(.23f,.24f,0);
        if(firing && firingTime<.136f)
        {
            var gun=body*Place(new(1.54f,.813f,-.327f),1,.38f);
            Show(_light,gun*Stretch(new(.18f,0,0),.4f,.104f,.104f));
            Show(_shot,gun*Place(new(1+firingTime*53,0,0)));
        }
    }
}
