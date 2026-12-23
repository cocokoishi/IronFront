using static IronFront.Core.Catalog;
namespace IronFront.Core;

// The people and weapons here are removed from the surrendering formations.
// They cannot train, draw replacements or count as a field unit in hiding.
public sealed class ResistanceMovement
{
    public string Home="",Invader="",Sponsor="";
    public string[] Participants=[];
    public int Formed,People,Weapons,Hideout,Actions,LastAt,LastAction=-1,LastDrop=-1,Received;
    public double Organization;
}

public sealed partial class Simulation
{
    private void Disperse(Country home,Country invader)
    {
        if(S.Exercise!=null || home==invader || Origins[home.Tag].Length==0 ||
            !Origins[home.Tag].Any(i=>R(i).Owner==home.Tag))return;
        int men=0,weapons=0;
        foreach(var u in home.Armies)
        {
            if(u.Afloat || u.Retreat!=null || Map[u.At].Tag!=home.Tag || !IsCore(home.Tag,u.At))continue;
            // The rest of each formation is captured, demobilized or disarmed.
            double cover=Map[u.At].Terrain is "山地" or "森林" or "丛林"?1.32:1;
            men+=(int)(u.Men*.093*cover);
            weapons+=(int)(u.Divisions*u.Needs.Guns*Math.Min(u.Strength,u.Rifles)*.022*cover);
        }
        men+=(int)Math.Min(18000,home.Reserves*.045);
        weapons+=(int)Math.Min(1600,home.Guns*.042);
        var enemy=S.Wars.Where(w=>w.End==D && w.Involves(home.Tag) && w.Winner==w.Other(home.Tag))
            .Select(w=>w.Winner).Append(invader.Tag).Distinct().Order(StringComparer.Ordinal).ToArray();
        S.Resistance[home.Tag]=new ResistanceMovement{
            Home=home.Tag,Invader=invader.Tag,Participants=enemy,Formed=D,
            People=Math.Min(men,160000),Weapons=Math.Min(weapons,18000)
        };
    }

    private bool OccupationalAuthority(ResistanceMovement movement,Country authority)
    {
        if(!authority.Active || authority.Tag==movement.Home)return false;
        foreach(string tag in movement.Participants)
        {
            var occupying=C(tag);
            if(occupying==authority || authority.Overlord==tag ||
                occupying.Active && !occupying.Hostile(authority.Tag) && Allies(occupying,authority))return true;
        }
        return false;
    }

    private bool UnderOccupation(ResistanceMovement movement,int i)=>i>0 &&
        R(i).Owner==movement.Home && Map[i].Tag==movement.Home && OccupationalAuthority(movement,Controller(i));

    private static int Armed(ResistanceMovement movement)=>Math.Min(movement.People,movement.Weapons*5);

    private void ResistanceWeek()
    {
        if(S.Exercise!=null)return;
        foreach(var m in S.Resistance.Values.ToArray())
        {
            var home=C(m.Home);
            if(!home.Exists || !home.Occupied || home.Active)
            {
                S.Resistance.Remove(m.Home);
                continue;
            }
            int refuge=0,objective=0,covered=0,occupied=0;
            double high=0,pressure=0,defiance=0;
            foreach(int i in Origins[m.Home])
            {
                if(!UnderOccupation(m,i))continue;
                occupied++;
                var r=R(i);var p=Map[i];
                if(_guarded[i]==D){covered++;continue;}
                if(Pinned(i))continue;
                var authority=Controller(i);
                double neighbours=0;
                foreach(int next in p.Adjacent)
                    if(_guarded[next]==D && Allies(authority,Controller(next)))neighbours++;
                double unrest=r.Resistance*(authority.Occupation=="guard"?.64:authority.Occupation=="local"?1.17:1);
                double freedom=unrest/(1+neighbours*.39);
                defiance+=freedom;
                double score=freedom*p.Difficulty*(p.IsHub?.73:1);
                if(score>high){high=score;refuge=i;}
                if(r.Damage>.48 || r.Resistance<21 || freedom<13 || r.Rail<2 && r.Port==0 && r.Depot==0)continue;
                double priority=freedom*(.48+.16*r.Rail+.12*r.Port+(r.Depot>0?.8:0)+
                    (TrunkLines.At(i)!=""?.66:0))*(1-r.Damage);
                if(priority<=pressure)continue;
                objective=i;pressure=priority;
            }
            m.Hideout=refuge;
            if(occupied==0){m.Organization=Limit(m.Organization-1,0,100);continue;}
            double backing=defiance/occupied;
            double supply=Limit(Armed(m)/2200d);
            double gain=Limit((backing-6)/13,0,2.3)*(.5+1.5*supply)-.19-2.4*covered/occupied;
            m.Organization=Limit(m.Organization+gain,0,100);
            if(refuge==0 || objective==0 || D-m.Formed<77 || m.Organization<30 || Armed(m)<360 ||
                m.LastAction>=0 && D-m.LastAction<84)continue;
            var site=R(objective);
            int spent=Math.Min(56,Math.Max(16,m.Weapons/18));
            double effect=.135+Math.Min(.18,m.Organization*.002)+Math.Min(.09,Armed(m)/62000d);
            site.Damage=Limit(site.Damage+effect);
            site.Resistance=Limit(site.Resistance+3,0,88);
            m.Weapons-=spent;m.Actions++;m.Organization-=9;m.LastAction=D;m.LastAt=objective;
            _networks.Clear();S.Revision++;
            Report("underground",m.Home,site.Control,objective,
                $"当地设施受损 {site.Damage:P0}，守备部队正在改调运输。");
        }
    }
}
