using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public sealed partial class FieldStage
{
    private readonly Dictionary<int,(Vector2 origin,float length,float angle)> _moorings=[];
    private readonly HashSet<string> _activeFleets=[];

    private static bool Seen(Simulation sim,Engagement battle)=>sim.GroundBattleVisible(battle);
    private readonly ArrayMesh _flakes=ModelBuilder.Puff("eff3e2a8"),_rain=ModelBuilder.Shower();
    // A world-aligned lattice supplies repeatable positions without touching
    // campaign randomness. Snow and rain are drawn only over the actual cells
    // experiencing cold or wet weather. Never repaint the terrain for these.
    private void FieldWeather(Simulation sim)
    {
        if(_map.Mode is not (0 or 1 or 5) || _map.Zoom<6 || _quality==0 || _travel)return;
        const float step=13.4f;
        int left=(int)Math.Floor(_map.Center.X/step)-10,top=(int)Math.Floor(_map.Center.Y/step)-9;
        float fade=Mathf.SmoothStep(6,9.6f,_map.Zoom);
        for(int z=top;z<top+19;z++)
        for(int x=left;x<left+21;x++)
        {
            // Map indices are small enough for an integer hash in this grid.
            uint seed=unchecked((uint)(x*62431+z*101111));
            seed=unchecked((seed^(seed>>13))*2654435761u);
            float phase=(seed>>16)/65536f;
            var origin=new Vector2(x+(seed&255)/256f,z+((seed>>8)&255)/256f)*step;
            if(Math.Abs(origin.X-_map.Center.X)*_map.Zoom>1320 ||
                Math.Abs(origin.Y-_map.Center.Y)*_map.Zoom>1270)continue;
            int tile=_map.Id((int)origin.X,(int)origin.Y);
            if(tile==0)continue;
            var condition=sim.Weather(tile);
            bool cold=condition=="严寒";
            if(!cold && condition is not ("季风" or "阴雨"))continue;
            if(_map.Software && !cold && condition=="阴雨" && (seed&1)!=0)continue;
            float u=Cycle(phase+_time*(cold?.253f:1.42f));
            var drift=cold?new Vector2(u*4.12f,.83f*Mathf.Sin(phase*27+u*7)):new Vector2(2.37f*u,.53f*u);
            var point=OnGround(origin+drift,.21f+(1-u)*13.2f);
            if(!Window.HasPoint(_map.Project(point.X,point.Z,point.Y)))continue;
            float envelope=fade*Mathf.SmoothStep(0,.13f,Math.Min(u,1-u));
            if(cold)
                Show(_flakes,Place(point,(.084f+.052f*phase)*envelope,u*3));
            else
                Show(_rain,Place(point,(.81f+.25f*phase)*envelope));
        }
    }

    private void FireAndIndustry(Simulation sim)
    {
        foreach(var battle in sim.S.Battles)
        {
            // A represented engagement already has its own muzzle flashes
            // and impacts. Do not put an unrelated explosion on its town.
            if(_modeledFire.Contains(battle.Id) || !Seen(sim,battle) ||
                battle.Assault.Divisions==0 || battle.Garrison.Divisions==0)continue;
            bool shared=sim.GroundBattleShared(battle);
            bool assault=!shared || battle.Assault.RequestedRounds<=0 || battle.Assault.AvailableRounds>0;
            bool reply=!shared || battle.Garrison.RequestedRounds<=0 || battle.Garrison.AvailableRounds>0;
            if(!assault && !reply)continue;
            Vector2 dest=At(assault?battle.To:battle.From);
            if(!InView(dest))continue;
            Vector2 source=At(assault?battle.From:battle.To);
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
            bool close=_map.Zoom>5.2f;
            SmokeAt(dest,battle.To,close?2:3,close?.49f:.87f);
        }
        foreach(var strike in sim.S.Strikes)
        {
            if(sim.D-strike.Day>4 || strike.Kind!="bomb" || strike.Damage<=0)continue;
            if(sim.Player is {} who && sim.S.Fog && !sim.Allies(who,sim.C(strike.Side)) &&
                !sim.InSight(who,sim.C(strike.Target),strike.At))continue;
            var point=At(strike.At);
            if(InView(point))SmokeAt(point,strike.At,2,.69f);
        }
        FieldWeather(sim);
        if(_map.Zoom<1.5f)return;
        int chimneys=0;
        foreach(var (id,origin) in _map.Smokestacks)
        {
            if(!Window.HasPoint(_map.Project(id)))continue;
            double damage=sim.SharesGround(sim.Controller(id))?sim.R(id).Damage:0;
            if(damage>.2)SmokeAt(At(id),id,2,.52f);
            if(damage>.72 || _map.Zoom<3.9f && Map[id].Value<7)continue;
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
            if(c.Ships<7 || _activeFleets.Contains(c.Tag) || !Friendly(game,c) &&
                !game.InSight(game.Player!,c,port.Id))continue;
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
