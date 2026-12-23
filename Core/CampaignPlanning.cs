using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    private readonly record struct Approach(int From,double Distance,double Delivery,double Staff,double Ready);
    private List<Approach> ApproachLanes(Country a,Country b,List<Edge> border)
    {
        var approaches=new List<Approach>();
        var troops=a.Armies.Where(u=>(u.Theatre==b.Tag && u.Order=="auto" && !Posted(u,D) || !AI(a)) &&
            !InTransit(u) && !u.Regrouping(D) && u.RestUntil<=D && !InAction(u.Id) && !Pinned(u.At)).ToArray();
        foreach(int at in border.Select(e=>e.From).Distinct())
        {
            if(!double.IsFinite(TransitKm(a,at)))continue;
            double supply=SupplyAt(a,at);
            double power=0,credit=0;
            foreach(var u in troops)
            {
                double km=Distance(at,u.At);
                if(km>245)continue;
                double weight=FieldWeight(a,u)*(1-km/260)*(.4+.6*u.Org)*(.62+.38*u.Supply);
                power+=weight;
                credit+=weight*(.58*u.Prepared+.42*Limit(u.Stocks/4));
            }
            if(power<1)continue;
            approaches.Add(new(at,Distance(at,b.Capital),supply,power,credit/power));
        }
        return approaches;
    }

    // A bounded Dijkstra search from one real point of contact. Only
    // hostile land can be crossed. Naval moves and neutral transit require
    // their own orders. Costs use the same roads as a march.
    private void TraceAxis(Country enemy,int start,double limit,int stop=0)
    {
        var queue=_marchQueue;queue.Clear();
        var costs=_roadDistance;
        Array.Fill(costs,double.PositiveInfinity);
        costs[start]=0;queue.Enqueue(start,0);
        while(queue.TryDequeue(out int at,out double cost))
        {
            if(cost>costs[at])continue;
            if(at==stop)break;
            foreach(var link in Roads[at])
            {
                int next=link.To;
                if(_holder[next]!=enemy || costs[next]<=cost)continue;
                double km=cost+RoadCost(link)+BreachCost(at,next);
                if(km>limit || km>=costs[next])continue;
                costs[next]=km;_trail[next]=at;
                queue.Enqueue(next,km);
            }
        }
    }
    private int[] AxisPath(int start,int goal)
    {
        if(!double.IsFinite(_roadDistance[goal]))return [];
        var steps=new List<int>();
        for(int at=goal;at!=start;at=_trail[at])steps.Add(at);
        steps.Reverse();
        return steps.ToArray();
    }

    // Estimate intermediate ground from roads, terrain, visible control
    // and our own stocks. There is no access to enemy orders or garrisons.
    private IEnumerable<Objective> RankWaypoints(Country a,Country b,List<Edge> edges)
    {
        var approaches=ApproachLanes(a,b,edges);
        if(approaches.Count==0)return [];
        double reach=Math.Min(480,SupplyReach(a)*.42);
        double head=approaches.Where(x=>x.Delivery>=.35).Select(x=>x.Distance).DefaultIfEmpty(0).Min();
        if(head<=0)return [];
        var hubs=new List<(int at,double beyond,double value,string purpose,bool liberate)>();
        foreach(int at in Lands(b.Tag))
        {
            var p=Map[at];
            if(!p.IsHub || !Ready("detour/"+a.Tag+"/"+at,125))continue;
            bool liberate=IsCore(a.Tag,at) || R(at).Owner==a.Tag;
            bool center=at==b.Capital;
            bool works=p.Flags.Contains('i');
            bool rail=R(at).Rail>=3 && p.Value>=4;
            if(!center && !rail && !works && p.Value<5 && !liberate)continue;
            double beyond=Distance(at,b.Capital);
            double alignment=Limit((head-beyond)/220,-1,1);
            double next=0;
            foreach(int j in p.Adjacent)
            {
                if(Controller(j)!=b || Distance(j,b.Capital)>=beyond)continue;
                next+=Limit(R(j).Rail*.22+.24-R(j).Damage)/Map[j].Difficulty;
            }
            double value=p.Value*1.29+R(at).Rail*1.44+(rail?4:0)+(works?4.5:0)+(p.Port?2:0)+
                (center?10:0)+(liberate?10:0)-R(at).Damage*5-Obstacle(a,b,at)*3.9+6*WeatherFactor(a,at)-ReportedDefense(a,at);
            if(!liberate)value+=alignment*10+Math.Min(4,next*2);
            string purpose=liberate?"收复本土":center?"威胁对方指挥中心":rail?"争夺铁路枢纽":works?"夺取工厂":"控制交通节点";
            hubs.Add((at,beyond,value,purpose,liberate));
        }

        var best=new Dictionary<int,Objective>();
        foreach(var lane in approaches)
        {
            if(lane.Delivery<.26)continue;
            double limit=reach*(.63+.37*lane.Delivery);
            TraceAxis(b,lane.From,limit);
            double support=11*lane.Delivery+4*lane.Ready+6*Limit(lane.Staff/18);
            foreach(var (at,beyond,value,purpose,liberate) in hubs)
            {
                double km=_roadDistance[at];
                if(!double.IsFinite(km))continue;
                double advance=lane.Distance-beyond;
                double aim=Limit(advance/Math.Max(90,km),-1,1);
                double score=Math.Round(value+support+6*aim-km*.021,2);
                if(best.TryGetValue(at,out var previous) && score<=previous.Score)continue;
                best[at]=new Objective(at,At(at),score,Math.Round(km),
                    $"{purpose}，经{At(lane.From)}折算约 {km:0} 公里，集结地到货 {lane.Delivery:P0}")
                {
                    Axis=lane.From,Path=AxisPath(lane.From,at),Transport=lane.Delivery,
                    Readiness=lane.Ready,Mode=liberate?"recover":"advance"
                };
            }
        }
        return best.Values;
    }

    private Objective? ProposeOperation(War w,Country a,Country b,List<Edge> edges,double relative)
    {
        var op=w.For(a.Tag);
        if(!AI(a) || op.NextReview>D || a.VictoryLoss>.31 || a.Divisions<35 || relative<.61)return null;
        op.NextReview=D+24;
        if(op.CapitalHeld && a.VictoryLoss<=.10 && relative>=.68 && a.Consumption>=8)
        {
            var strategic=RankObjectives(a,b,edges).Where(o=>o.At!=b.Capital).MaxBy(o=>o.Score);
            if(strategic is {Score:>=12})return strategic with {Reason="首都方向受阻，"+strategic.Reason};
        }
        if(w.Type=="civil" || edges.Count<9 || a.AtWar && a.Rivals.Count>1 && a.VictoryLoss>.15 ||
            relative<.77 || a.Posture=="hold" && a.Supply<.63 || a.Readiness<.54 ||
            FuelReadiness(a,14)<.51 || a.Fatigue>88)return null;
        int divisions=0;
        foreach(var unit in a.Armies)
            if(unit.Theatre==b.Tag && unit.Order=="auto" && !unit.Afloat && unit.Retreat==null)divisions+=unit.Divisions;
        if(divisions<30 || divisions<a.Divisions*.24)return null;
        var selected=RankWaypoints(a,b,edges).MaxBy(o=>o.Score);
        return selected is {Score:>=25.0}?selected:null;
    }
}
