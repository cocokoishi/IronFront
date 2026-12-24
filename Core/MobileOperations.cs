using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // A headquarters reviews the whole line every four days. An armoured
    // command can exploit a gap between reviews at the theatre's dawn. Use
    // the staff's map and the columns present, never an opponent's orders.
    private void MorningReconnaissance()
    {
        if(!S.GlobalAI || S.Exercise!=null || D%Pulse==0)return;
        foreach(var war in S.Wars)
        {
            if(!war.Active || war.Type is "civil" or "limited")continue;
            var a=C(war.A);var b=C(war.B);
            if(LocalHour(war.Trigger>0?war.Trigger:b.Capital)!=6)continue;
            if(!Contact(a,b))continue;
            ExploitGap(war,a,b);
            ExploitGap(war,b,a);
        }
    }

    private void ExploitGap(War war,Country side,Country enemy)
    {
        if(!AI(side) || side==Player || side.Posture is "hold" or "cautious" ||
            side.Readiness<.66 || side.Supply<.54 || side.Fatigue>70 || FuelReadiness(side,12)<.67)return;
        var op=war.For(side.Tag);
        bool initial=war.A==side.Tag && war.Surprise>.08 && D-war.Start<115;
        if(!op.Advancing && !initial && D-war.LastAdvance>7)return;
        int mobile=0;
        foreach(var u in side.Armies)
            if(u.Theatre==enemy.Tag && u.Order=="auto" && Mobile(u) && !u.Afloat && u.Retreat==null)
                mobile+=u.Divisions;
        if(mobile<6)return;
        int orders=Math.Clamp(mobile/8,1,4);
        int goal=side.Priority>0 && _holder[side.Priority]==enemy?side.Priority:op.Active?op.Goal:enemy.Capital;
        // A long border is not a continuous line of occupied trenches.
        // Only near fields can be cleared by reconnaissance. Unknown ground,
        // including the reverse slope beyond visual range, counts as a risk.
        var seen=new Dictionary<int,bool>();
        bool Armed(int id)
        {
            var owner=_holder[id];
            if(!side.Hostile(owner.Tag))return false;
            if(seen.TryGetValue(id,out bool risk))return risk;
            if(!InSight(side,owner,id))return seen[id]=true;
            foreach(string tag in side.Rivals)
            {
                var force=C(tag);
                if(force!=owner && !SharesDefence(force,owner,side,id))continue;
                foreach(var u in force.Armies)
                    if(u.At==id && !u.Afloat && u.Retreat==null && u.Strength>.05)return seen[id]=true;
            }
            return seen[id]=false;
        }
        var openings=new List<(Army Lead,int To,double Score,bool LeaveGuard)>();
        foreach(var u in side.Armies)
        {
            if(!Mobile(u) || u.Stance=="cautious" || u.Order!="auto" || u.Theatre!=enemy.Tag ||
                u.Host!="" || u.FieldPlan!=0 || Posted(u,D) || InTransit(u) || u.RestUntil>D ||
                u.Regrouping(D) || !FreshColumn(u) || u.Supply<.63 || u.Org<.58 ||
                u.FireDays<1.4 || u.Stocks<1.4 || u.Mobility<.55 || u.LastCombat>=D ||
                _holder[u.At]!=side || InAction(u.Id) || Pinned(u.At))continue;
            if(!initial && !op.Advancing && D-R(u.At).LastChange>7)continue;
            if(!Map[u.At].Adjacent.Any(i=>_holder[i]==enemy) || !CanSupply(side,u.At))continue;
            bool covered=GuardedRoad(side,u.At,u);
            int threats=0;
            if(!covered)
            {
                foreach(int next in Map[u.At].Adjacent)if(Armed(next))threats++;
                if(threats>1 || ValuablePost(u.At))continue;
                int exit=ExposedRoad(side,u.At);
                if(exit!=0 && !GuardedRoad(side,exit))continue;
            }
            double here=Distance(u.At,goal);
            foreach(int at in Map[u.At].Adjacent)
            {
                if(_holder[at]!=enemy || Pinned(at) || !InSight(side,enemy,at) ||
                    WeatherFactor(side,at)<.83 || FortCover(u.At,at)>=3 ||
                    !Ready("rest/"+side.Tag+"/"+at,20))continue;
                double gain=here-Distance(at,goal);
                if(gain<5 && at!=goal)continue;
                // A reconnaissance report can identify a gap. A defended
                // crossing or a new line of works goes to the main staff.
                if(Armed(at))continue;
                int roads=0,flanks=0;
                foreach(int next in Map[at].Adjacent)
                {
                    if(_holder[next]==side && !Pinned(next) && CanSupply(side,next))roads++;
                    else if(Armed(next))flanks++;
                }
                if(roads==0 || roads==1 && flanks>=3)continue;
                bool guard=!covered && (threats!=0 || roads==1 && flanks>0);
                if(guard && (u.Divisions<3 || side.Armies.Count*1.7>=side.Divisions))continue;
                double score=.14*gain+Map[at].Value*1.35+R(at).Rail+roads*1.8-flanks*1.2-
                    LegHours(side,u,u.At,at)*.055+(covered?4:0)+FieldWeight(side,u);
                if(op.Path.FirstOrDefault()==at)score+=8;
                if(score>0)openings.Add((u,at,score,guard));
            }
        }
        if(openings.Count==0)return;
        foreach(var (point,to,_,guard) in openings.OrderByDescending(p=>p.Score))
        {
            if(Pinned(to) || InAction(point.Id) || Pinned(point.At) ||
                S.Battles.Any(b=>b.From==point.At && b.Attacker==side.Tag))continue;
            if(guard)
            {
                // One of the existing divisions stays on the road. It keeps
                // its share of personnel, stores, guns and ammunition.
                var rear=Detach(side,point,1);
                PostUnit(side,rear,enemy.Tag,point.At,"screen",Pulse);
                CargoChanged(side);
            }
            var contact=Begin(war,side,enemy,point.At,to,point,false);
            contact.Type="机动穿插";
            if(--orders==0)break;
        }
    }
}
