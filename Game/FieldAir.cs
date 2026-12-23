using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public sealed partial class FieldStage
{
    private readonly Dictionary<(string,bool),ArrayMesh> _airframes=[];
    private readonly List<(Engagement battle,float distance)> _airContacts=[];
    private readonly List<Vector2> _flightLocations=[];
    private readonly HashSet<string> _activeFlights=[];
    private readonly record struct Circuit(Vector2 Center,Vector2 Along,Vector2 Across,float Clock,float Height,
        float Dive=0, float Lift=0);
    private readonly record struct PlaneState(Vector3 Position,Vector2 Forward,float Roll,float Pitch);
    private readonly record struct Sortie(string Tag,AirSection Section,Circuit Route,int Count,
        Vector3? Objective=null,bool Flak=false);

    private void Aircraft(Simulation sim)
    {
        _activeFlights.Clear();
        _airContacts.Clear();
        _flightLocations.Clear();
        int limit=_map.Mode==6?9:_map.Zoom<1.36f?4:_map.Software?6:8;
        foreach(var b in sim.S.Battles)
        {
            if(b.Assault.Aviation.Sorties+b.Garrison.Aviation.Sorties<1 || !Seen(sim,b))continue;
            var screen=_map.Project(b.To);
            if(!Window.Grow(90).HasPoint(screen))continue;
            float d=screen.DistanceSquaredTo(new(800,450));
            if(sim.Player is {} who && b.Involves(who.Tag))d*=.55f;
            _airContacts.Add((b,d));
        }
        _airContacts.Sort(static (a,b)=>a.distance.CompareTo(b.distance));
        foreach(var (b,_) in _airContacts)
        {
            if(Sorties>=limit || Covered(_map.Project(b.To)))continue;
            BattleFlights(sim,b,limit);
        }
        if(Sorties>=limit || _map.Zoom<1.02f && _map.Mode!=6)return;

        // Resolve actual bomb and photo sorties before idle airfield traffic.
        // A hostile route is never projected back to its remote airfield.
        foreach(var raid in sim.S.Strikes)
        {
            if(sim.D-raid.Day>1 || raid.Kind is not ("bomb" or "recon") || raid.Attack<1 ||
                _activeFlights.Contains(raid.Side) || !InView(At(raid.At)))continue;
            var c=sim.C(raid.Side);
            if(!Friendly(sim,c) && !sim.InSight(sim.Player!,sim.C(raid.Target),raid.At))continue;
            if(Covered(_map.Project(raid.At)))continue;
            var pass=Run(At(raid.At),Vector2.Right.Rotated(raid.At%6),raid.Wing+.59f*_time,0);
            var group=new AirSection(raid.From,raid.Wing,raid.Kind,raid.Attack,raid.Lost);
            Fly(new(c.Tag,group,pass,raid.Kind=="bomb" && raid.Attack>=35?2:1),null,limit);
            if(Sorties>=limit)return;
        }
        if(sim.Player is {} player)Patrol(player);
        foreach(var c in sim.Active)
        {
            if(Sorties>=limit)return;
            if(c!=sim.Player && (c.Def.GreatPower || _map.Mode==6) && Friendly(sim,c))Patrol(c);
        }

        bool Covered(Vector2 screen)
        {
            var separation=Math.Clamp(_size*_map.Zoom*19,210,380);
            foreach(var p in _flightLocations)
                if(p.DistanceSquaredTo(screen)<separation*separation)return true;
            _flightLocations.Add(screen);
            return false;
        }

        void Patrol(Country c)
        {
            if(Sorties>=limit || _activeFlights.Contains(c.Tag) || Simulation.ReadyPlanes(c)<12 ||
                Simulation.FuelReadiness(c,3)<.12)return;
            FlightGroup best=default;
            float nearest=float.MaxValue;
            foreach(var group in sim.AirGroups(c))
            {
                if(group.Ready>sim.D || group.Mission is "reserve" or "recon" || group.Planes<10 || group.Home<=0)continue;
                if(group.Target>0 && Distance(group.Home,group.Target)>group.Range)continue;
                var screen=_map.Project(group.Home);
                if(!Window.HasPoint(screen))
                {
                    if(group.Wing==0 || group.Target==0 || !Window.HasPoint(_map.Project(group.Target)))continue;
                    screen=_map.Project(group.Target);
                }
                float d=screen.DistanceSquaredTo(new(800,450));
                if(group.Wing!=0)d*=.29f;
                if(d<nearest){nearest=d;best=group;}
            }
            if(best.Home==0 || Covered(_map.Project(best.Home)))return;
            float phase=best.Home*.264f;
            var axis=Vector2.Right.Rotated(phase%2.3f-1.24f)*(212/Mathf.Pow(_map.Zoom,.74f));
            var center=At(best.Home);
            if(best.Target>0 && best.Wing!=0 && center.DistanceTo(At(best.Target))<Width*.36f)
            {
                axis=(At(best.Target)-center)*.5f;
                center+=axis;
            }
            if(axis.Length()<4)return;
            var across=axis.Orthogonal().Normalized()*Math.Min(axis.Length()*.58f,68);
            float clock=Mathf.Tau*_time/Math.Clamp(axis.Length()*.17f,17,39)+phase;
            var route=new Circuit(center,axis,across,clock,9.8f*_size);
            var section=new AirSection(best.Home,best.Wing,best.Mission,best.Planes,0);
            Fly(new(c.Tag,section,route,best.Planes>45 && (c==sim.Player || _map.Mode==6)?2:1),null,limit);
        }
    }

    private static bool Friendly(Simulation sim,Country c)=>sim.SharesGround(c);

    private void BattleFlights(Simulation sim,Engagement b,int limit)
    {
        // A formation represents a group, not an additional simulation roll.
        // Only dispatched sections may appear. Attackers target the defending
        // tile, defenders the actual approach. Air cover never fires at land.
        var red=b.Assault.Aviation;
        var blue=b.Garrison.Aviation;
        float phase=(b.Id*.396f)%Mathf.Tau+.61f*_time;
        var a=Group(red,true,"support",phase);
        var d=Group(blue,false,"support",phase+2.64f);
        var p=Group(red,true,"superiority",phase+1.19f);
        var q=Group(blue,false,"superiority",phase-1.91f);
        if(a is {} strike)Fly(strike,null,limit);
        if(d is {} counter)Fly(counter,null,limit);
        bool duel=a==null && d==null;
        bool redLeads=red.Control>=0;
        if(p is {} escort)Fly(escort,d??(duel && redLeads?q:null),limit);
        if(q is {} screen)Fly(screen,a??(duel && !redLeads?p:null),limit);

        Sortie? Group(AirAction action,bool assault,string mission,float clock)
        {
            AirSection best=default;
            foreach(var part in action.Flights)
                if(part.Mission==mission && part.Sorties>best.Sorties)best=part;
            if(best.Sorties<1)return null;
            bool support=mission=="support";
            string tag=assault?b.Attacker:b.Defender;
            bool known=Friendly(sim,sim.C(tag));
            int tile=assault || !support || b.Landing?b.To:b.From;
            Vector2 target=support && !b.Landing && _map.Zoom>=4.5f && sim.GroundBattleShared(b)?
                LinePost(tile,assault?b.From:b.To):At(tile);
            Vector2 from=known && best.Base>0?At(best.Base):At(assault?b.From:b.To);
            Vector2 dir=from.DirectionTo(target);
            if(dir==default || from.DistanceTo(target)>Width*.34f)
                dir=Vector2.Right.Rotated(b.Id%6+(assault?0:Mathf.Pi));
            bool hit=support && action.OnTarget>0 && !(b.Landing && !assault);
            var route=Run(target,dir,clock,hit?1:0);
            int count=best.Sorties>24 && (red.Sorties<1 || blue.Sorties<1 || _map.Mode==6)?2:1;
            return new(tag,best,route,count,hit?OnGround(target,.46f):null,action.AirDefense>.2);
        }
    }

    private Circuit Run(Vector2 target,Vector2 axis,float phase,float dive)
    {
        float r=148/Mathf.Pow(_map.Zoom,.74f);
        var offset=axis.Orthogonal()*(.51f*r);
        if(offset.Y<0)offset=-offset;
        return new(target+offset,r*axis,-offset,phase,(dive>0?8.87f:8.25f)*_size,dive*5.77f*_size);
    }
    private PlaneState Sample(Circuit route)
    {
        float t=route.Clock, s=Mathf.Sin(t), c=Mathf.Cos(t);
        Vector2 position=route.Center+route.Along*s+route.Across*c;
        Vector2 tangent=route.Along*c-route.Across*s;
        float height=route.Height+.71f*Mathf.Cos(2*t);
        float pitch=-1.42f*Mathf.Sin(2*t);
        if(route.Dive>0)
        {
            // The minimum lies just beyond the target. Differentiate the
            // descent so the nose follows the dive and pull-out.
            float dip=route.Dive*Mathf.Exp(-3.7f*(1-Mathf.Cos(t-.083f)));
            height-=dip;
            pitch+=dip*3.7f*Mathf.Sin(t-.083f);
        }
        float altitude=Math.Max(_map.Ground(position.X,position.Y)+3.45f,3.4f)+height+route.Lift;
        float bank=Mathf.Atan(-route.Along.Cross(route.Across)/Math.Max(tangent.LengthSquared(),1)*.56f);
        return new(new(position.X,altitude,position.Y),tangent.Normalized(),bank,
            Mathf.Atan2(pitch,tangent.Length()));
    }

    private void Fly(Sortie job,Sortie? quarry,int limit)
    {
        bool twin=job.Section.Mission is "support" or "bomb" or "recon";
        float size=_size*(twin?.94f:1.04f);
        var route=job.Route;
        Vector3? aim=job.Objective;
        if(quarry is {} enemy)
        {
            // A pursuer follows the opposing section through its turns,
            // maintaining a height margin and a lead on the target.
            route=enemy.Route with {Clock=enemy.Route.Clock-.62f,Lift=2.32f};
            aim=Sample(enemy.Route with {Clock=enemy.Route.Clock+.044f}).Position;
        }
        var plane=Sample(route);
        float yaw=-plane.Forward.Angle();
        float t=Mathf.PosMod(route.Clock+Mathf.Pi,Mathf.Tau)-Mathf.Pi;
        bool guns=quarry!=null?t is >-1.42f and <.81f:t is >-1.09f and <-.31f;
        if(aim is {} mark && guns)
        {
            var lead=mark-plane.Position;
            var direction=new Vector2(lead.X,lead.Z);
            if(plane.Forward.Dot(direction.Normalized())<.67f)guns=false;
            else
            {
                yaw=-direction.Angle();
                plane=plane with {Pitch=Mathf.Atan2(lead.Y,direction.Length()),Roll=plane.Roll*.34f};
            }
        }
        for(int i=0;i<job.Count && Sorties<limit;i++)
        {
            var lateral=plane.Forward.Orthogonal();
            var slip=(-plane.Forward*4.67f+lateral*4.68f)*(i*size);
            var pos=plane.Position+new Vector3(slip.X,i*1.17f,slip.Y);
            if(!Window.HasPoint(_map.Project(pos.X,pos.Z,pos.Y)))continue;
            _activeFlights.Add(job.Tag);
            if(!_airframes.TryGetValue((job.Tag,twin),out var frame))
                _airframes[(job.Tag,twin)]=frame=ModelBuilder.Aircraft(job.Tag,twin,_map.Tint(job.Tag).ToHtml(false));
            // Airframes rotate about their own longitudinal axis after pitch.
            var root=Place(pos,size,yaw,0,plane.Pitch)*Place(default,1,0,plane.Roll);
            Show(frame,root);
            float spin=_time*24.67f+i*.78f;
            if(twin)
                for(int s=-1;s<=1;s+=2)Show(_prop,root*Place(new(1.18f,0,s*1.087f),1,0,spin+s*.61f));
            else Show(_prop,root*Place(new(1.636f,0,0),1.23f,0,spin));
            var shadow=OnGround(new(pos.X+.33f*pos.Y,pos.Z+.19f*pos.Y),.14f);
            Show(_faint,Stretch(shadow,1.94f*size,1,.44f*size,yaw));
            Show(_faint,Stretch(shadow,.46f*size,1,(twin?3.2f:2.54f)*size,yaw));
            if(i==0 && guns && aim is {} spot)
            {
                for(int s=-1;s<=1;s+=2)
                {
                    float u=Cycle(_time*4.12f+s*.1f);
                    var start=root*new Vector3(1.19f,.052f,(twin?.51f:.87f)*s);
                    if(u<.28f)Show(_light,Place(start,.143f*size));
                    Tracer(start,spot,u,size);
                    if(job.Objective!=null && u>.67f)Impact(spot,(u-.67f)*3,.49f*size);
                }
            }
            if(job.Flak && i==0 && t is >-1.6f and <1.4f)
            {
                float u=Cycle(1.76f*_time);
                var burst=Sample(route with {Clock=route.Clock-u*.3466f}).Position+
                    new Vector3(1.21f,-1.56f,1.51f)*size;
                if(u<.19f)Show(_fire,Place(burst,size*.47f));
                Show(_smoke,Place(burst+Vector3.Up*u,.66f*size*Mathf.Sin(Mathf.Pi*u)));
            }
            Sorties++;
        }
    }

    private void Tracer(Vector3 start,Vector3 end,float t,float size,bool luminous=false)
    {
        Vector3 flight=end-start;
        float length=flight.Length();
        if(length<.12f)return;
        float beam=Math.Min(length*.26f,2.63f*size);
        var tail=start+flight*(t*(1-beam/length));
        var axis=new Basis(new Quaternion(Vector3.Right,flight/length));
        Show(_shot,new(axis*Basis.FromScale(new(beam,1.46f*size,1.46f*size)),tail));
        if(luminous)Show(_light,Place(tail+flight*(beam/length),size*.077f));
    }

    private void Impact(Vector3 point,float u,float scale)
    {
        if(u<.29f)Show(_light,Place(point,.68f*scale));
        if(u<.54f)Show(_fire,Stretch(point,.85f*scale,(.57f+u*2)*scale,.85f*scale));
        var drift=new Vector3(u*.53f,.23f+1.31f*u,.16f)*scale;
        Show(_dust,Place(point+drift,scale*(.28f+.92f*Mathf.Sin(u*Mathf.Pi))));
    }
}
