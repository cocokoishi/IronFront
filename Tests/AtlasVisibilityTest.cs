using System.Text.Json;
using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class AtlasVisibilityTest
{
    internal static void Run(Action<bool,string> check)
    {
        var g=new Simulation(267,"GER");g.S.GlobalAI=false;var desk=new Desk(g);
        var home=g.Player!;var other=g.C("SOV");int city=other.Capital;
        JsonElement View(string command)
        {
            var answer=desk.Run(command);
            if(!answer.Ok)throw new Exception(command+" · "+answer.Message);
            return JsonSerializer.SerializeToElement(answer.Data,Simulation.Json);
        }
        var sight=View("tile 莫斯科");
        check(!sight.TryGetProperty("damage",out _) && !sight.TryGetProperty("supply",out _) &&
            sight.GetProperty("contact").GetProperty("divisions").ValueKind==JsonValueKind.Null &&
            !sight.GetProperty("contact").GetProperty("shared").GetBoolean(),
            "A distant city preserves terrain and geography without reporting a false empty garrison");
        string[] reports=["tile 莫斯科","tiles 莫斯科","district 莫斯科","nearby 莫斯科 50","armies SOV","corridors SOV"];
        string Capture()=>string.Join("|",reports.Select(q=>desk.Run(q).Message+" "+View(q).GetRawText()));
        string before=Capture();
        g.R(city).Rail=9;g.R(city).Fort=7;g.R(city).Damage=.83;g.R(city).Arsenal=3;
        g.R(Find("巴库")).Damage=.78;other.Armies.First().Org=.25;
        check(Capture()==before,"Invisible damage, rail upgrades and arsenal construction cannot leak through adjacent CLI summaries");
        var bunkers=View("tile 柏林");
        check(bunkers.TryGetProperty("rail",out _) && bunkers.TryGetProperty("depot",out _) &&
            bunkers.GetProperty("contact").GetProperty("shared").GetBoolean(),"The same desk still gives complete home waypoint data");
        int contact=g.Lands("POL").First(i=>Map[i].Adjacent.Any(j=>g.Controller(j)==home));
        var pol=g.C("POL");
        g.MoveNow(pol,pol.Armies[0],contact);
        var report=View("tile "+contact);
        check(report.GetProperty("contact").GetProperty("visible").GetBoolean() &&
            report.GetProperty("orders").GetArrayLength()>0 &&
            !report.GetProperty("orders")[0].TryGetProperty("order",out _) &&
            !report.TryGetProperty("fort",out _),"Visual contact reveals a formation without its instruction or fortification register");
        check(desk.Run("fow off").Ok && View("tile 莫斯科").GetProperty("rail").GetInt32()==9 &&
            View("tile 莫斯科").GetProperty("fort").GetInt32()==7 && desk.Run("fow on").Ok &&
            desk.Run("observe").Ok && View("tile 莫斯科").GetProperty("damage").GetDouble()==.83,
            "Observers and explicit no-fog sessions retain full map diagnostics");
    }
}
