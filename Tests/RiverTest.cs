using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class RiverTest
{
    public static void Run(Action<bool,string> check)
    {
        var routes=Rivers.Edges;
        check(routes.Count>16000 && routes.All(r=>Map[r.B].Adjacent.Contains(r.A) &&
            Rivers.Crossing(r.B,r.A)==r && Rivers.Crosses(r.A,r.B)),
            "Every river crossing is a real bidirectional land edge");
        check(!Rivers.Crosses(0,1) && !Rivers.Crosses(1,1) && !Rivers.Crosses(1,-7) &&
            !Rivers.Crosses(65536+600,727) && Rivers.At(Map.Length).Count==0,
            "Sea and invalid atlas indices cannot alias a real crossing");
        foreach(var (to,across,bank,name) in new[]{
            (600,727,725,"长江"),(639,1639,601,"永定河"),(276,9652,9632,"伏尔加河"),(8,2372,2420,"莱茵河")})
        {
            check(Rivers.Crossing(across,to)?.Name==name && !Rivers.Crosses(bank,to) &&
                Map[bank].Adjacent.Contains(to),$"{name} – reaching {Map[to].Name} on the same bank is not a crossing");
        }
        var g=new Simulation(1936,"JAP");
        var j=g.Player!;var c=g.C("CHI");
        double Cost(int from)=>g.RoadCost(from,600)/Math.Max(28,Distance(from,600));
        check(Math.Abs(Cost(727)/Cost(725)-Rivers.Crossing(727,600)!.RoadFactor)<1e-9 &&
            Cost(727)>Cost(725),"Land orders charge only the surveyed approach");
        g.Declare(j,c,true);
        g.Reassign(j,[725,727],false);
        var right=j.Armies[0];var left=j.Armies[1];
        g.MoveNow(j,right,727);g.MoveNow(j,left,725);
        right.Order=left.Order="hold";right.Org=left.Org=1;
        check(g.Estimate(j,[right.Id,left.Id],600,out var battle).Ok && battle!.River &&
            battle.Troops.Any(t=>t.Unit==right.Id && t.Crossing=="长江" && t.CrossingFactor<1) &&
            battle.Troops.Any(t=>t.Unit==left.Id && t.Crossing=="" && t.CrossingFactor==1),
            "A two-axis assault on Nanjing applies the obstacle to formations crossing the Yangtze only");
        check(g.Estimate(j,[left.Id],600,out var dry).Ok && !dry!.River,
            "A same-bank assault omits the crossing flag in previews");
    }
}
