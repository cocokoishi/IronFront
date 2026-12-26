using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // A large visible frontier concentration matters even if its owner
    // has no announced political aim. Count divisions, not headquarters.
    private HashSet<(Country,Country)> WatchConcentrations()
    {
        var covered=new HashSet<(Country,Country)>();
        if(S.Exercise!=null || S.Tension<25)return covered;
        foreach(var side in Active)
        {
            if(side.AtWar || !AI(side) || side==Player || side.Divisions<36)continue;
            int most=0;
            Country? foe=null;
            List<Edge>? border=null;
            foreach(var other in Active)
            {
                if(other==side || Allies(side,other) || side.Aim==other.Tag || !Contact(side,other) ||
                    !other.AtWar && other.Captures==0 && S.Tension<60)continue;
                var edges=Border(side,other).Where(e=>Connected(side.Capital,e.From)).ToList();
                if(edges.Count<15)continue;
                var exposed=edges.Select(e=>e.To).ToHashSet();
                if(exposed.Count<15)continue;
                int seen=other.Armies.Where(u=>!u.Afloat && u.Retreat==null && exposed.Contains(u.At) &&
                    InSight(side,other,u.At)).Sum(u=>u.Divisions);
                if(seen<12 || seen<=most)continue;
                most=seen;foe=other;border=edges;
            }
            if(foe==null || border==null)continue;
            double share=.30+Limit(most/Math.Max(12,side.Divisions*.42))*.47;
            int width=border.Select(e=>e.From).Distinct().Count();
            // In peacetime leave a third of the army for other approaches.
            // Go beyond that only to match a larger force actually in view.
            int screen=Math.Max(most,side.Divisions*2/3);
            int limit=Math.Min(screen,width+(int)Math.Ceiling(most*1.45));
            if(StageReserves(side,foe,border,share,limit))covered.Add((side,foe));
        }
        return covered;
    }

    private bool FrontUnderPressure(Country side,Country foe)
    {
        int attacks=0;
        foreach(var battle in S.Battles)
            if(battle.Defender==side.Tag && battle.Attacker==foe.Tag && ++attacks>=3)return true;
        // These reports are our own. Include the last staff cycle so the
        // enemy cannot trigger a full reorganisation by briefly resting.
        for(int i=S.BattleReports.Count-1;i>=0;i--)
        {
            var battle=S.BattleReports[i];
            if(TotalHours-(battle.Finish*24+battle.FinishHour)>Pulse*24)break;
            if(battle.Defender==side.Tag && battle.Attacker==foe.Tag &&
                battle.Outcome=="taken" && ++attacks>=3)return true;
        }
        return false;
    }

    // The ordinary mobilisation review is too far apart to cover the first
    // days of a new, broad land front. Screen it using forces already here.
    private void AlarmFront(Country side,Country foe)
    {
        if(!AI(side) || side==Player || !Ready("lineAlarm/"+side.Tag+"/"+foe.Tag,3) ||
            !side.Armies.Any(u=>u.Divisions>=6 && u.Theatre==foe.Tag))return;
        var line=ContactLine(side,foe).Select(e=>e.From)
            .Where(i=>_holder[i]==side && Connected(side.Capital,i)).ToHashSet();
        if(line.Count<15 || FrontUnderPressure(side,foe))return;
        var posts=side.Armies.Where(u=>line.Contains(u.At) && !InTransit(u) && !u.Regrouping(D)).ToArray();
        if(posts.Length==0 || posts.Select(u=>u.At).Distinct().Count()*3>line.Count*2 ||
            posts.Where(u=>u.Divisions>=6 && u.Theatre==foe.Tag).Sum(u=>u.Divisions)*3<
            posts.Sum(u=>u.Divisions))return;
        Mark("lineAlarm/"+side.Tag+"/"+foe.Tag,3);
        foreach(var marching in side.Armies)
        {
            if(marching.Theatre!=foe.Tag || marching.Host!="" || marching.Order!="auto" ||
                marching.FieldPlan!=0 || marching.ReturnPlan!=0 ||
                marching.ExecuteAt>0 || marching.Executing || marching.BeachLift>0 || marching.Afloat || marching.Withdrawing(D) ||
                marching.To==0 || marching.Route.Count<2 || marching.Route[0]!=marching.To || Posted(marching,D) ||
                _holder[marching.To]!=side || InAction(marching.Id))continue;
            int danger=marching.Route.FindIndex(1,i=>Pinned(i) || line.Contains(i));
            if(danger<0 || danger==marching.Route.Count-1 && !Pinned(marching.Route[danger]))continue;
            marching.Route.RemoveRange(danger,marching.Route.Count-danger);
            marching.Front=marching.Route[^1];
            CancelPost(marching);
        }
        var used=new Dictionary<int,int>();
        foreach(var u in side.Armies)
        {
            int at=u.Route.LastOrDefault(u.At);
            used[at]=used.GetValueOrDefault(at)+u.Divisions;
        }
        foreach(var u in posts.OrderByDescending(u=>u.Divisions))
        {
            if(u.Theatre!=foe.Tag || !CanDisperse(side,u) || !FreshColumn(u))continue;
            int at=u.At;
            int keep=u.Duty=="guard" || ValuablePost(at)?4:3;
            if(at==side.Capital)continue;
            while(u.Divisions>=keep+2)
            {
                int number=Math.Min(3,u.Divisions-keep);
                var draft=u.Draft();draft.Divisions=number;
                var flow=new TrafficEstimate(this,side,[draft]);
                int pick=0,eta=0,via=0;
                double high=double.NegativeInfinity;
                void Consider(int step,int tile,int hours)
                {
                    if(_holder[tile]!=side || tile==at || used.GetValueOrDefault(tile)>=4 || Pinned(tile) ||
                        !CanSupply(side,tile) || hours>6*24)return;
                    int roads=0,approaches=0;
                    foreach(int n in Map[tile].Adjacent)
                    {
                        if(_holder[n]==side && !Pinned(n))roads++;
                        if(_holder[n]==foe)approaches++;
                    }
                    if(roads<2 || approaches>1)return;
                    double delivery=flow.Forecast(tile,number*u.Demand);
                    double score=delivery*14+R(tile).Rail+Map[tile].Value+roads*.65-
                        hours*.055-used.GetValueOrDefault(tile)*4;
                    if(line.Contains(tile))score-=5;
                    if(Map[tile].Adjacent.Any(Pinned))score+=2;
                    if(score<=high)return;
                    high=score;pick=tile;eta=(hours+Hour)/24;via=step;
                }
                foreach(int first in Map[at].Adjacent)
                {
                    if(_holder[first]!=side || Pinned(first))continue;
                    int hours=LegHours(side,u,at,first);
                    Consider(0,first,hours);
                    if(line.Contains(first))continue;
                    foreach(int tile in Map[first].Adjacent)
                        Consider(first,tile,hours+LegHours(side,u,first,tile));
                }
                if(pick==0)break;
                var foot=Detach(side,u,number);
                CargoChanged(side);
                foot.Route=via==0?[pick]:[via,pick];
                PostUnit(side,foot,foe.Tag,pick,"relief",eta+2*Pulse);
                StartMarch(side,foot,foot.Route[0]);
                used[at]-=number;used[pick]=used.GetValueOrDefault(pick)+number;
            }
        }
    }

    private bool CanDisperse(Country side,Army u)=>u.Order=="auto" && u.Host=="" &&
        u.FieldPlan==0 && u.ReturnPlan==0 && u.BeachLift==0 && u.ExecuteAt==0 && !u.Executing &&
        !InTransit(u) && !u.Regrouping(D) && u.RestUntil<=D && !InAction(u.Id) && !Pinned(u.At) &&
        u.LastCombat<D && u.Divisions>=6 && _holder[u.At]==side && Connected(u.At,side.Capital) &&
        (!Posted(u,D) || u.Duty=="guard" && u.Post==u.At);

    private Army[] LineColumns(Country side,Army[] orders,int fields)
    {
        if(!AI(side) || side==Player || S.Exercise!=null || fields<15 ||
            orders.Length>=fields*2 || !orders.Any(u=>u.Divisions>=6))return orders;
        var columns=new List<Army>(orders);
        foreach(var u in orders)
        {
            if(!CanDisperse(side,u) || Posted(u,D))continue;
            while(u.Divisions>=5 && columns.Count<fields*2)
                columns.Add(Detach(side,u,Math.Min(3,u.Divisions/2)));
        }
        if(columns.Count!=orders.Length)CargoChanged(side);
        return [..columns];
    }
}
