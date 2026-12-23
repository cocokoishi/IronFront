using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class ReplacementTest
{
    public static void Run(Action<bool,string> check)
    {
        var game=new Simulation(109,"GER");var c=game.Player!;
        var desk=new Desk(game);game.S.GlobalAI=false;
        var primary=c.Armies[0];var other=c.Armies[1];
        game.MoveNow(c,primary,c.Capital);game.MoveNow(c,other,c.Capital);
        primary.Type=other.Type="armor";primary.Divisions=other.Divisions=4;
        primary.ArmorFleet=other.ArmorFleet=.35;
        primary.Rifles=.58;primary.MotorPool=.45;
        c.Production=[100,0,0,0];c.Tanks=0;c.Trucks=0;
        var fresh=game.Pace(c,other,c.Capital);
        check(fresh>game.Pace(c,primary,c.Capital) && primary.Kit<.47 &&
            Simulation.Missing([primary]).Tanks>400 && desk.Run("deficits").Ok,
            "A depleted motor pool slows the division and exposes its actual shortfall");
        game.Advance(4);
        check(primary.ArmorFleet==.35 && primary.MotorPool==.45 && primary.Rifles>.58,
            "Spare rifles cannot replace damaged tanks or trucks");
        c.Tanks=.4;
        check(desk.Run($"replacements {primary.Id} first").Ok && desk.Run($"replacements {other.Id} hold").Ok &&
            !desk.Run($"replacements {other.Id},99999 first").Ok && other.Replacement=="hold",
            "Priority orders validate all selected recipients first");
        var reserve=primary.ArmorFleet;
        game.Advance(1);
        check(other.ArmorFleet==.35 && c.Tanks==0 && Math.Abs((primary.ArmorFleet-reserve)*primary.Divisions*primary.Needs.Tanks-.4)<1e-7,
            "A scarce replacement is taken from inventory exactly once");
        primary.Replacement="hold";
        double deployed=primary.ArmorFleet*primary.Divisions;
        game.Split(c,primary.Id);var child=c.Armies.Last();
        check(child.ArmorFleet==primary.ArmorFleet && child.Replacement=="hold" &&
            Math.Abs(deployed-primary.ArmorFleet*primary.Divisions-child.ArmorFleet*child.Divisions)<1e-7,
            "Splitting transfers a proportional amount of remaining equipment");
        child.ArmorFleet=.9;
        deployed=primary.ArmorFleet*primary.Divisions+child.ArmorFleet*child.Divisions;
        check(game.Merge(c,primary.Id,child.Id).Ok && Math.Abs(deployed-primary.ArmorFleet*primary.Divisions)<1e-7,
            "Merging uses a division-weighted share of surviving equipment");
        double recovered=primary.ArmorFleet*primary.Divisions*primary.Needs.Tanks*.82;
        check(game.RemoveUnits(c,primary.Id,true).Ok && Math.Abs(c.Tanks-recovered)<1e-6,
            "Disbanding salvages only the remaining vehicles");

        var test=new Simulation(1936,"CHI");
        test.S.GlobalAI=false;
        var side=test.Player!;var b=test.C("EHB");
        test.Declare(side,b,true);
        int tile=Find("通县");
        var u=side.Armies[0];
        u.Type="armor";u.Strength=u.Org=1;
        test.MoveNow(side,u,Find("北平"));test.MoveNow(b,b.Armies[0],tile);
        test.Estimate(side,[u.Id],tile,out var strong);
        u.ArmorFleet=.09;
        test.Estimate(side,[u.Id],tile,out var poor);
        check(strong!=null && poor!=null && strong.Assault.Armor>poor.Assault.Armor*5 &&
            strong.Assault.Fire>poor.Assault.Fire && strong.Forecast>poor.Forecast,
            "Missing armor degrades the live preview even with full personnel");
        u.Replacement="hold";
        test.Direct(side,u.Id,"attack",tile);
        test.Advance(1);
        check(u.ArmorFleet<.09 && u.Rifles<1 && u.MotorPool<1,
            "Incoming fire damages the front-line kit on all three equipment channels");
        test.Validate();
        var copy=Simulation.Deserialize(test.Serialize());
        test.Advance(12);copy.Advance(12);
        check(test.Serialize()==copy.Serialize(),"A mid-battle save preserves unit equipment, priority and follow-up deliveries");
    }
}
