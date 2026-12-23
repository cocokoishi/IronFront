using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class FortificationsTest
{
    public static void Run(Action<bool,string> check)
    {
        var g=new Simulation(1936,"GER");
        g.S.GlobalAI=false;
        var west=g.C("FRA");var east=g.Player!;
        var border=Origins["FRA"].SelectMany(i=>Map[i].Adjacent.Where(j=>Map[j].Tag=="GER").Select(j=>(from:j,to:i))).ToArray();
        check(border.Length>8 && border.All(x=>g.FortCover(x.from,x.to)>=6) &&
            border.Select(x=>x.to).Distinct().Count()>5,
            "Maginot covers every direct crossing, including ground between cities");
        var (from,to)=border.First(x=>!Map[x.to].IsHub);
        int rear=Map[to].Adjacent.First(i=>Map[i].Tag=="FRA");
        check(g.FortCover(rear,to)<g.FortCover(from,to)*.4 &&
            Origins["FRA"].Where(i=>Map[i].Adjacent.Any(j=>Map[j].Tag=="BEL")).Any(i=>g.R(i).Fort==0),
            "A rear approach and an open flank do not inherit the frontal firing lanes");
        check(Origins["GRE"].Where(i=>Map[i].Adjacent.Any(j=>Map[j].Tag=="BUL")).All(i=>g.R(i).Fort>=1) &&
            Origins["CZE"].Where(i=>Map[i].Adjacent.Any(j=>Map[j].Tag=="GER")).All(i=>g.R(i).Fort>=3) &&
            Origins["FIN"].Count(i=>g.R(i).Fort>2)>=3,"Mountain passes, the Sudeten rim and the Karelian isthmus have distinct coverage");
        g.S.PreparedBelts=false;
        g.R(to).Fort=0;
        int damaged=border.First(x=>!Map[x.to].IsHub && x.to!=to).to;
        g.R(damaged).Fort=0;g.R(damaged).Damage=.6;
        var migrated=Simulation.Deserialize(g.Serialize());
        check(migrated.R(to).Fort>5 && migrated.R(damaged).Fort==0 && migrated.S.PreparedBelts,
            "An old save receives intact missing defences once, with no repair of damaged works");
        g=migrated;west=g.C("FRA");east=g.Player!;
        g.Declare(east,west,true);
        var a=east.Armies[0];var b=west.Armies[0];
        g.MoveNow(east,a,from);g.MoveNow(west,b,to);
        a.Order=b.Order="hold";a.Org=b.Org=.98;a.Strength=b.Strength=1;
        var before=g.Serialize();
        check(g.Estimate(east,[a.Id],to,out var normal).Ok && normal!.Works>=6 && g.Serialize()==before,
            "A forecast uses the actual frontal crossing without spending supplies or changing the map");
        g.R(to).Damage=.95;
        check(g.Estimate(east,[a.Id],to,out var cratered).Ok && cratered!.Works<normal!.Works*.3 &&
            cratered.Forecast>normal.Forecast && cratered.Terrain<normal.Terrain,
            "Destroying fixed works opens a real frontal assault option");
        g.R(to).Damage=0;
        g.Reassign(east,[rear],false);
        g.MoveNow(east,a,rear);
        check(g.Estimate(east,[a.Id],to,out var flank).Ok && flank!.Works<normal!.Works*.4 &&
            flank.Forecast>normal.Forecast,"Capturing the rear permits a less costly attack by the same division");
        var c=east.Armies[1];g.MoveNow(east,c,from);c.Order="hold";c.Org=.98;
        check(g.Estimate(east,[a.Id,c.Id],to,out var both).Ok && both!.Directions==2 &&
            both.Works>flank!.Works && both.Works<normal!.Works,
            "A second approach is weighted by the forces on that approach");
    }
}
