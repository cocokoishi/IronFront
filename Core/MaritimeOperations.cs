using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    // Administrative importance (VP) is not a measure of wharf space.
    // Naval staff use the public survey, never an unseen live port upgrade.
    private static class PortSurvey
    {
        internal static readonly int[] Level=new int[Map.Length];
        static PortSurvey()
        {
            foreach(var row in Rows("PortLevels"))
            {
                int level=int.Parse(row[0]);
                foreach(int id in row[1].Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(int.Parse))
                {
                    if(id<=0 || id>=Level.Length || !Map[id].Port || Level[id]!=0 || level is <1 or >8)
                        throw new InvalidDataException($"港口表记录错误  {id} · {level}");
                    Level[id]=level;
                }
            }
            foreach(var p in Map)
                if(p.Port && Level[p.Id]==0)Level[p.Id]=2;
        }
    }
    public static int ChartedPort(int at)=>PortSurvey.Level[at];
    private readonly int[] _expeditionDay=new int[Nations.Count];
    private readonly War?[] _expedition=new War?[Nations.Count];

    private bool LandingReserve(Country side,Army u,string against)
    {
        if(u.Order!="auto" || u.FieldPlan!=0 || u.Host!="" || u.BeachLift>0 || Posted(u,D) ||
            InTransit(u) || u.Regrouping(D) || u.RestUntil>D || u.Strength<.59 ||
            u.Org<.47 || u.Supply<.5 || u.Usable<.5 || InAction(u.Id) || Pinned(u.At) ||
            Map[u.At].Adjacent.Any(i=>side.Hostile(R(i).Control)))return false;
        if(u.Theatre!=against && (!AI(side) || u.Theatre==side.Aim && side.Aim!=""))return false;
        return Connected(side.Capital,u.At) || RearDetachment(side,u)>0;
    }

    private void ReleaseLanding(Country side,InvasionLanding p,int delay,string reason)
    {
        if(p.Unit!=0 && side.Armies.Find(u=>u.Id==p.Unit) is {Duty:"landing"} unit)
            CancelPost(unit);
        p.Preparation*=.6;p.From=p.To=p.Unit=0;p.Review=D+delay;p.Status=reason;
    }

    // A fleet cannot simultaneously concentrate on every hostile coast.
    // Compare political objectives and existing commitments before doing
    // the expensive search for a launch point in range of a viable target.
    private War? Expedition(Country side)
    {
        int slot=side.Index;
        if(_expeditionDay[slot]==D)return _expedition[slot];
        _expeditionDay[slot]=D;
        // An approach continues through the landing battle. A new
        // political priority cannot borrow the same force or escort.
        foreach(var u in side.Armies)
        {
            string? enemy=u.Convoy is {Beach.Length:>0} trip?trip.Beach:u.BeachLift>0?u.Theatre:null;
            if(enemy!=null && Conflict(side.Tag,enemy) is {} action)return _expedition[slot]=action;
        }
        var choices=new List<(War War,Country Enemy,double Value)>();
        var aims=Goals.GetValueOrDefault(side.Tag,[]);
        bool threatened=HomeFronts(side)>0 && side.VictoryLoss>.015;
        bool manual=side.Armies.Any(u=>u.Order=="land");
        foreach(string tag in side.Rivals)
        {
            var w=Conflict(side.Tag,tag);
            if(w==null)continue;
            var p=w.Crossing(side.Tag);
            if(S.Battles.Any(e=>e.War==w.Id && e.Landing && e.Attacker==side.Tag))
                return _expedition[slot]=w;
            if(manual || p.To==0 && p.Review>D)continue;
            var foe=C(tag);
            bool land=Contact(side,foe);
            if(land && (side.Doctrine!="制海" || side.Divisions<26 ||
                D-w.LastAdvance<76 && p.Unit==0 && !CoastalFront(side,foe)))continue;
            if(side.Divisions<15 && foe.Def.GreatPower || Harbors(foe).Count==0)continue;
            if(p.Unit==0 && !side.Armies.Any(u=>LandingReserve(side,u,tag)))continue;
            var order=aims.FirstOrDefault(g=>g.Target==tag);
            bool explicitOrder=side.Priority>0 && Controller(side.Priority)==foe ||
                side.SeaTarget>0 && Controller(side.SeaTarget)==foe;
            bool reclaim=Harbors(foe).Any(id=>Map[id].Tag==side.Tag);
            if(threatened && !reclaim && !explicitOrder && p.Unit==0)continue;
            double score=(order?.Priority??0)*.042+(w.A==side.Tag?2:0)+(reclaim?6:0);
            if(land)score-=4;
            if(YangtzeMandate(side,foe))score+=5;
            if(order?.Kind=="oil" && (OilPressure(side) || side.Fuel<side.Consumption*120))score+=5;
            if(foe.Def.GreatPower)score-=1.2;
            if(p.To!=0)score+=1.6+2.6*Limit(p.Preparation/Math.Max(1,p.Required));
            if(p.Unit!=0)score+=18;
            if(explicitOrder)score+=64;
            if(reclaim && HomelandAtStake(side,foe))score+=42;
            choices.Add((w,foe,score));
        }
        War? selected=null;
        foreach(var (war,foe,_) in choices.OrderByDescending(m=>m.Value))
        {
            var p=war.Crossing(side.Tag);
            var estimate=StaffEstimate(side,foe);
            if(!side.Has("landing") && foe.Def.GreatPower &&
                ReadyPlanes(side)<1.55*(estimate.Airframes.Estimate+500))continue;
            bool valid=p.From>0 && p.To>0 && Controller(p.To)==foe && HostileBase(side,foe,p.From) &&
                R(p.To).Port>0 && R(p.From).Port>0 && SailingKm(side,p.From,p.To)<=AmphibiousRange(side);
            bool flankOnly=Contact(side,foe) && D-war.LastAdvance<76 && p.Unit==0;
            if(flankOnly && valid && !CoastalFront(side,foe,p.To,SailingKm(side,p.From,p.To)))valid=false;
            bool review=p.Review<=D && p.Unit==0;
            if(valid && p.Review<=D && p.Unit!=0)
            {
                var shore=ObserveBeach(side,p.To);
                var column=side.Armies.Find(u=>u.Id==p.Unit);
                review=column==null || column.To==0 && shore.Confidence>.48 && shore.Divisions>column.Divisions*1.5;
                if(column is {To:0} && column.At==p.From && p.Preparation>=p.Required &&
                    SeaControl(side,p.From,p.To).control<.5)
                {
                    S.Timers["rest/"+side.Tag+"/"+p.To]=D;
                    ReleaseLanding(side,p,24,"航线受阻，重新选择登陆点");
                    continue;
                }
                if(!review)p.Review=D+28;
            }
            if((!valid || review) && !SelectBeach(side,foe,p,flankOnly))continue;
            selected=war;break;
        }
        foreach(string tag in side.Rivals)
        {
            var w=Conflict(side.Tag,tag);
            if(w==selected || w?.Crossing(side.Tag) is not {To:>0} other)continue;
            ReleaseLanding(side,other,28,"等待舰队调度");
        }
        return _expedition[slot]=selected;
    }

    // Previous raids on our own port approaches are known to the staff.
    // Keep a screen on open water but send extra escorts to exposed legs.
    private static double EscortNeed(Country side,int zone)
    {
        foreach(var visit in side.Approaches)
            if(visit.Zone==zone)return 1+Math.Min(5,Math.Sqrt(Math.Max(0,visit.Raiders))*.55);
        return 1;
    }

    private static double LandingShare(InvasionLanding p)
    {
        double progress=Limit(p.Preparation/Math.Max(1,p.Required));
        return .13+.18*progress+(p.Unit!=0?.14:0);
    }
}
