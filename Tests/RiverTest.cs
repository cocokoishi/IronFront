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
    }
}
