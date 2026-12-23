using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class OrdnanceTest
{
    public static void Run(Action<bool,string> check)
    {
        static bool Close(double a,double b)=>Math.Abs(a-b)<1e-6;
        static double Inventory(Country side)=>side.Ordnance.Stock+side.Armies.Sum(u=>u.Carried);
        var shop=new Simulation(129,"GER");
        shop.S.GlobalAI=false;
        var side=shop.Player!;side.Efficiency=.98;side.Stability=96;
        var desk=new Desk(shop);
        var state=shop.Serialize();
        check(desk.Run("ammo").Ok && desk.Run("munitions GER").Ok && !desk.Run("ammoquota -1").Ok &&
            !desk.Run("ammoquota 65").Ok && state==shop.Serialize(),"Ammunition inspection and rejected orders preserve stock and RNG");
        desk.Run("ammoquota 0");
        double idle=Simulation.Output(side)[1],steel=Simulation.Demand(side,"steel");
        var proposal=Simulation.Munitions(side,45);
        check(desk.Run("ammoquota 45").Ok && Close(Simulation.Output(side)[1],idle*.55) &&
            Simulation.Demand(side,"steel")>steel && proposal.Output>0 &&
            Close(Simulation.Demand(side,"steel"),proposal.ExpectedSteel),
            "Allocation uses existing factory time and steel; stored vehicles cannot create shells");
        double stock=Inventory(side);
        shop.Advance(1);
        check(Close(side.Ordnance.Produced,proposal.Output) && Close(Inventory(side),stock+proposal.Output) &&
            side.Ordnance is {Automatic:false,Share:45},"A shell production quote reconciles with the following shift");
        check(desk.Run("ammoquota auto").Ok && side.Ordnance.Automatic,"National ammunition targets can be delegated again");
        var split=side.Armies.First(u=>u.Divisions>=2);
        double issued=Inventory(side);
        check(shop.Split(side,split.Id).Ok && Close(Inventory(side),issued) &&
            shop.Merge(side,split.Id,side.Armies.Last().Id).Ok && Close(Inventory(side),issued),
            "Corps split and merge conserve issued ammunition");

        var exercise=Simulation.Practice("assault",44);
        var drill=exercise.S.Exercise!;
        int goal=drill.Goal;
        var c=exercise.Player!;
        var lead=c.Armies.Single(u=>u.Id==drill.Lead);
        var other=c.Armies.Single(u=>u.Id==drill.Support);
        var rear=c.Armies.Single(u=>u.Id==drill.Reserve);
        var full=exercise.Serialize();
        var depleted=Simulation.Deserialize(full);var noAmmo=depleted.Player!;
        noAmmo.Armies.ForEach(a=>a.Magazine=0);
        noAmmo.Ordnance.Stock=0;depleted.AmmunitionPolicy(noAmmo,0);
        check(exercise.Estimate(c,[lead.Id],goal,out var fresh).Ok &&
            depleted.Estimate(noAmmo,[lead.Id],goal,out var dry).Ok && fresh!.Attack>dry!.Attack*2 &&
            dry.Assault.Ammo==0 && fresh.Assault.Ammo==1 && full==exercise.Serialize(),
            "The same troops without ammunition have lower firepower and previews consume nothing");
        exercise.Direct(c,lead.Id,"attack",goal);exercise.Direct(c,other.Id,"support",goal);
        double carried=rear.Carried;
        var baseline=Inventory(c);
        exercise.Advance(1);
        var battle=exercise.S.Battles.Single(e=>e.To==goal);var day=battle.DailyLog.Single();
        check(day.FireA>0 && Close(day.FireA,c.Ordnance.Expended) && Close(day.FireA,battle.Assault.Expended) &&
            Close(day.FireA,battle.Troops.Where(t=>t.Tag==c.Tag).Sum(t=>t.Expended)) && Close(carried,rear.Carried) &&
            Close(baseline+c.Ordnance.Produced,Inventory(c)+day.FireA),
            "Only committed units expend rounds; both assault and support reconcile with the ledger");
        var fork=Simulation.Deserialize(exercise.Serialize());
        exercise.Advance(7);fork.Advance(7);
        check(fork.Serialize()==exercise.Serialize(),"A loaded mid-battle ammunition ledger has no double issues");

        var scarce=new Simulation(803,"GER");var starved=scarce.Player!;
        scarce.S.GlobalAI=false;
        scarce.AmmunitionPolicy(starved,0);
        starved.Ordnance.Stock=4.25;
        foreach(var unit in starved.Armies){unit.Magazine=0;unit.Order="hold";}
        var reverse=Simulation.Deserialize(scarce.Serialize());
        reverse.Player!.Armies.Reverse();
        scarce.Advance(1);reverse.Advance(1);
        check(Close(starved.Ordnance.Stock,0) && Close(starved.Ordnance.Issued,4.25) &&
            starved.Armies.All(u=>u.Magazine>0 && Close(u.Carried,reverse.Player.Armies.Single(v=>v.Id==u.Id).Carried)),
            "Scarce ammunition is rationed by need and delivered cargo, independent of iteration order");
        int at=Find("汉堡");
        var depot=starved.Armies[0];
        scarce.MoveNow(starved,depot,at);
        var rival=scarce.C("POL");
        scarce.Declare(rival,starved,true);
        scarce.Reassign(rival,Map[at].Adjacent.ToArray(),false);
        scarce.R(at).Port=0;
        starved.Ordnance.Stock=200;
        depot.Magazine=0;
        scarce.Advance(1);
        check(depot.LastIssue==0 && depot.Magazine==0 && starved.Ordnance.Stock>0,
            "An isolated formation cannot refill magazines from the distant national reserve");
        scarce.Validate();exercise.Validate();shop.Validate();
    }
}
