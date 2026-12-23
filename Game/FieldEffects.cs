using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public sealed partial class FieldStage
{
    private readonly Dictionary<int,(Vector2 origin,float length,float angle)> _moorings=[];
    private readonly HashSet<string> _activeFlights=[],_activeFleets=[];

    private static bool Seen(Simulation sim,Engagement battle)=>sim.Player is not {} who || !sim.S.Fog ||
        battle.Involves(who.Tag) || sim.InSight(who,sim.C(battle.Defender),battle.To) ||
        sim.InSight(who,sim.C(battle.Attacker),battle.From);
    private void FireAndIndustry(Simulation sim)
    {
        foreach(var battle in sim.S.Battles)
        {
            if(!Seen(sim,battle))continue;
            Vector2 dest=At(battle.To);
            if(!InView(dest))continue;
            Vector2 source=At(battle.From);
            var line=source.DirectionTo(dest);
            if(line==Vector2.Zero)line=Vector2.Right;
            float t=Cycle(_time*.56f+battle.Lead*.348f);
            if(t<.32f && source.DistanceTo(dest)<152)
            {
                float u=t/.32f;
                var point=source.Lerp(dest,u);
                var shell=Place(OnGround(point,(.56f+1.89f*4*u*(1-u))*_size),.92f*_size,-line.Angle(),0,.82f*(1-2*u));
                Show(_shot,shell*Stretch(default,3.6f,2.65f,2.65f));
                Show(_light,shell*Place(new(3.71f,0,0),.17f));
            }
            SmokeAt(dest,battle.To,3,.9f);
        }
        foreach(var strike in sim.S.Strikes)
        {
            if(sim.D-strike.Day>4 || strike.Kind!="bomb" || strike.Damage<=0)continue;
            if(sim.Player is {} who && sim.S.Fog && !sim.Allies(who,sim.C(strike.Side)) &&
                !sim.InSight(who,sim.C(strike.Target),strike.At))continue;
            var point=At(strike.At);
            if(InView(point))SmokeAt(point,strike.At,2,.69f);
        }
        if(_map.Zoom<1.5f)return;
        int chimneys=0;
        foreach(var (id,origin) in _map.Smokestacks)
        {
            if(!Window.HasPoint(_map.Project(id)))continue;
            var site=sim.R(id);
            if(site.Damage>.2)SmokeAt(At(id),id,2,.52f);
            if(site.Damage>.72 || _map.Zoom<3.9f && Map[id].Value<7)continue;
            var steam=Place(origin,1.08f);
            for(int i=0;i<8;i++)
            {
                float u=Cycle(_time*.24f+id*.08f+i/8f);
                var sky=new Vector3(3.85f*u*u,3.9f*u,.32f*Mathf.Sin(4.22f*u+_time));
                Show(_white,steam*Place(sky,.11f+(.32f+u*.21f)*Mathf.Sin(u*Mathf.Pi),u*3));
            }
            if(++chimneys>=20)break;
        }
    }
    private void SmokeAt(Vector2 target,int seed,int sites,float scale)
    {
        var anchor=Place(OnGround(target),_size*scale,seed%7);
        for(int i=0;i<sites;i++)
        {
            float phase=seed*.713f+i*.428f;
            float t=Cycle(_time*.61f+phase);
            var point=new Vector3((i-1.3f)*1.87f,.21f,2.17f*Mathf.Cos(phase*8));
            if(t<.23f)
            {
                Show(_fire,anchor*Stretch(point,.8f,1.21f+t*2,.8f));
                Show(_light,anchor*Place(point,.73f-t*2.54f));
            }
            Show(_shadow,anchor*Stretch(point,1.76f,1,1.5f));
            for(int j=0;j<5;j++)
            {
                float u=Cycle(_time*.36f+phase+j*.1763f);
                var pos=point+new Vector3(1.76f*u*u+.17f*Mathf.Sin(_time*2+u*11),5.19f*u,.27f*Mathf.Sin(u*9+phase));
                Show(j%2==0?_smoke:_dust,anchor*Place(pos,.27f+1.1f*Mathf.Sin(u*Mathf.Pi),j+u));
            }
        }
    }
    private void Aircraft(Simulation sim)
    {
        _activeFlights.Clear();
        foreach(var b in sim.S.Battles)
        {
            if(!Seen(sim,b))continue;
            var c=sim.C(b.Assault.AirPower>=b.Garrison.AirPower?b.Attacker:b.Defender);
            if(Math.Max(b.Assault.AirPower,b.Garrison.AirPower)<15 || !InView(At(b.To),230))continue;
            if(!_activeFlights.Add(c.Tag))continue;
            Flight(At(b.To),b.Lead*.36f,2,true);
            if(Sorties>=6)return;
        }
        if(_map.Zoom<1.02f && _map.Mode!=6)return;
        if(sim.Player is {} p)BasePatrol(p,true);
        foreach(var country in sim.Active)
        {
            if(country==sim.Player || _activeFlights.Contains(country.Tag) ||
               !country.Def.GreatPower && _map.Mode!=6)continue;
            if(sim.Player!=null && sim.S.Fog && !sim.Allies(country,sim.Player))continue;
            BasePatrol(country,false);
            if(Sorties>=(_map.Mode==6?8:4))return;
        }

        void BasePatrol(Country c,bool player)
        {
            if(Simulation.ReadyPlanes(c)<24 || Simulation.FuelReadiness(c,3)<.12)return;
            int airfield=0;
            foreach(var group in sim.AirGroups(c))
            {
                if(group.Ready>sim.D || group.Mission=="reserve" || group.Planes<10)continue;
                int target=group.Target;
                if(group.Mission=="recon")
                {
                    var photo=c.Reports.LastOrDefault(r=>r.Wing==group.Wing && r.Day>=sim.D-4);
                    if(photo==null || !c.Hostile(sim.R(photo.At).Control))continue;
                    target=photo.At;
                }
                if(group.Wing!=0 && target>0 && Catalog.Distance(group.Home,target)<=group.Range &&
                    (InView(At(target),186) || InView(At(group.Home),186)) &&
                    At(target).DistanceTo(At(group.Home))<Catalog.Width*.36f)
                {
                    _activeFlights.Add(c.Tag);
                    Flight(At(group.Home),group.Wing*.45f,group.Mission=="recon"?1:2,false,At(target));
                    return;
                }
                if(!InView(At(group.Home),188))continue;
                if(airfield==0 || group.Home==c.Capital || group.Wing>0)airfield=group.Home;
            }
            if(airfield==0 || !_activeFlights.Add(c.Tag))return;
            Flight(At(airfield),airfield*.16f,player || _map.Mode==6?2:1,false);
        }
    }
    private void Flight(Vector2 center,float phase,int count,bool combat,Vector2? objective=null)
    {
        // An elliptical racetrack. Heading follows its tangent, bank varies
        // with curvature and the wingman trails behind the leader.
        float period=combat?10.6f:20.7f;
        float t=Mathf.Tau*_time/period+phase;
        float radius=(combat?128:267)/Mathf.Pow(_map.Zoom,.74f);
        float roll=.21f+.42f*Mathf.Abs(Mathf.Cos(t));
        float skew=phase%2.1f-1.25f;
        Vector2 pos=center+new Vector2(Mathf.Sin(t)*radius,.51f*radius*Mathf.Cos(t)).Rotated(skew);
        Vector2 dir=new Vector2(Mathf.Cos(t),-.51f*Mathf.Sin(t)).Rotated(skew).Normalized();
        if(objective is {} goal && center.DistanceTo(goal)>10)
        {
            Vector2 axis=(goal-center)*.5f;
            Vector2 lateral=axis.Orthogonal().Normalized()*Math.Min(axis.Length()*.36f,32);
            float clock=Mathf.Tau*_time/Math.Clamp(axis.Length()/5f,13,45)+phase;
            pos=center+axis-axis*Mathf.Cos(clock)+lateral*Mathf.Sin(clock);
            dir=(axis*Mathf.Sin(clock)+lateral*Mathf.Cos(clock)).Normalized();
            roll=.11f+.78f*Mathf.Pow(Mathf.Abs(Mathf.Cos(clock)),6);
        }
        if(!InView(pos,350))return;
        float size=_size*(combat?1.14f:1.05f);
        for(int i=0;i<count;i++)
        {
            var point=pos+(-dir*5.58f+dir.Orthogonal()*4.77f)*(i*size);
            var h=OnGround(point);
            float altitude=Math.Max(16,h.Y+9)+(combat?1.33f:2.9f)*size+Mathf.Cos(t*2)*2.57f;
            var location=new Vector3(h.X,altitude+i*1.96f,h.Z);
            float angle=-dir.Angle();
            Show(_faint,Stretch(h+new Vector3(altitude*.38f,.17f,altitude*.32f),1.88f*size,1,.46f*size,angle));
            Show(_faint,Stretch(h+new Vector3(altitude*.38f,.17f,altitude*.32f),.39f*size,1,2.42f*size,angle));
            var root=Place(location,size,angle,-roll,.08f*Mathf.Cos(t*2));
            Show(_plane,root);
            for(int s=-1;s<=1;s+=2)
            {
                Show(_prop,root*Place(new(1.01f,.49f,.98f*s),1,0,_time*22f));
                if(combat && Cycle(t*3f)<.23f)
                    Show(_shot,root*Place(new(5.36f+Cycle(t*17f)*13,.36f,.7f*s)));
            }
            Sorties++;
        }
    }

    private (Vector2 origin,float length,float angle) Anchorage(int port)
    {
        if(_moorings.TryGetValue(port,out var sea))return sea;
        for(int i=0;i<69;i++)
        {
            float rad=20+i*1.64f;
            Vector2 offset=Vector2.Right.Rotated(i*2.399963f);
            Vector2 loc=At(port)+offset*rad;
            if(_map.Id((int)loc.X,(int)loc.Y)!=0)continue;
            float length=0;
            for(int n=0;n<7;n++)
            {
                Vector2 dir=Vector2.Right.Rotated(offset.Angle()+.25f+n*.37f);
                float run=0;
                for(float d=3;d<=90;d+=3)
                {
                    Vector2 a=loc+dir*d,b=loc-dir*d;
                    if(_map.Id((int)a.X,(int)a.Y)>0 || _map.Id((int)b.X,(int)b.Y)>0)break;
                    run=d;
                }
                if(run>length){length=run;sea=(loc,run,dir.Angle());}
            }
            if(length>=24)break;
        }
        return _moorings[port]=sea;
    }
    private void Fleets(Simulation game)
    {
        TroopShips(game);
        if(HighlightConvoy!=0 && _map.Zoom>2.95f)return;
        if(_map.Mode==WarTable.NavalMode)
        {
            foreach(var zone in Oceans.Waters)
            {
                var loc=new Vector2((float)(zone.Longitude+180)*Width/360,(84-(float)zone.Latitude)*32);
                if(!InView(loc))continue;
                var c=game.AtSea(zone.Id).FirstOrDefault();
                if(c==null)continue;
                int number=Math.Clamp((int)(game.LocalPower(c,zone.Id)/13)+1,1,4);
                for(int i=0;i<number;i++)
                {
                    float scale=Math.Clamp(1/_map.Zoom,.7f,2f);
                    var home=loc+new Vector2((i-(number-1)*.5f)*35,57+i%2*19)*scale;
                    Steam(home,37*scale,-.46f,zone.Id*.123f+i*.23f,scale*7.06f);
                }
            }
            return;
        }
        if(_map.Zoom<1.04f)return;
        _activeFleets.Clear();
        foreach(var port in Ports)
        {
            if(!InView(At(port.Id),156))continue;
            var c=game.Controller(port.Id);
            if(c.Ships<7 || _activeFleets.Contains(c.Tag) || game.S.Fog && game.Player!=null &&
               !game.Allies(game.Player,c) && !game.Player.Hostile(c.Tag))continue;
            var (origin,run,heading)=Anchorage(port.Id);
            if(run<15)continue;
            _activeFleets.Add(c.Tag);
            Steam(origin,run*.75f,heading,port.Id*.125f,_size*1.48f);
            if(Ships>=7)break;
        }
    }
    private void Steam(Vector2 origin,float run,float heading,float phase,float scale)
    {
        float t=phase+_time*.18f;
        var loc=origin+new Vector2(run*Mathf.Sin(t),Math.Min(7,run*.29f)*Mathf.Cos(t)).Rotated(heading);
        if(_map.Id((int)loc.X,(int)loc.Y)!=0 || !InView(loc))return;
        float turn=heading+new Vector2(run*Mathf.Cos(t),-Math.Min(7,run*.29f)*Mathf.Sin(t)).Angle();
        if(AtWater(loc,turn,scale))ShipAt(loc,turn,scale,phase,false);
    }
}
