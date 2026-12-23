using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class ProcurementTest
{
    internal static void Run(Action<bool,string> check)
    {
        static bool Near(double a,double b)=>Math.Abs(a-b)<.00001;
        var game=new Simulation(398,"GER");game.S.GlobalAI=false;
        var c=game.Player!;var desk=new Desk(game);
        var snapshot=game.Serialize();
        check(desk.Run("procure").Data is ProcurementPlan && !desk.Run("procure works -1").Ok &&
            !desk.Run("procure works 105").Ok && !desk.Run("procure auto 25").Ok &&
            !desk.Run("procure unavailable").Ok && snapshot==game.Serialize(),
            "A cabinet quote is read-only and malformed workshop orders are atomic");
        var quote=game.Procurement(c);
        check(Simulation.ValidMix(quote.Mix) && quote.Needs.All(n=>n.Target>=0 && n.Share>=0) &&
            quote.Needs.Sum(n=>n.Training)>0,"Procurement plans for new formations without counting any training queue twice");
        c.Guns=c.Tanks=c.Trucks=c.Aircraft=10000000;
        var high=game.Procurement(c);
        check(high.Engineering==100 && high.Needs.All(n=>n.NeededDaily==0),
            "A full reserve releases equipment shops instead of accumulating indefinite surplus");
        c.Tanks=0;
        var shortage=game.Procurement(c);
        check(shortage.Mix[1]==100 && shortage.Engineering<high.Engineering &&
            shortage.Needs[1].Target>0,"A local tank shortage reopens the armor line without reopening stocked lines");
        c.Ledger.LossRate=new(Tanks:25);
        var losses=game.Procurement(c);
        check(losses.Needs[1].Target>=25*45 && losses.Needs[1].NeededDaily>shortage.Needs[1].NeededDaily &&
            losses.Engineering<=shortage.Engineering,"Sustained tank attrition increases procurement and the reserve target");
        c.Ledger.LossRate=default;c.Tanks=10000000;
        double baseCivil=game.CivilCapacity(c);var ammunition=Simulation.Munitions(c).Output;
        double steel=Simulation.Demand(c,"steel"),rubber=Simulation.Demand(c,"rubber");
        double ships=game.PreviewIndustry(c).Ships;
        var original=c.Production.ToArray();
        check(desk.Run("procure works 50").Ok && c.Engineering==50 &&
            Near(game.CivilCapacity(c)-baseCivil,Simulation.EngineeringCapacity(c)) &&
            Simulation.Demand(c,"steel")<steel && Near(Simulation.Demand(c,"rubber"),rubber*.5) &&
            Simulation.Munitions(c).Output==ammunition && Near(game.PreviewIndustry(c).Ships,ships) &&
            c.Production.SequenceEqual(original),"Civil support costs real shifts without consuming the ordnance or shipyard budgets");
        check(game.Construct(c,"rail",c.Capital).Ok && desk.Run("procure auto").Ok &&
            c.AutoIndustry && c.Engineering==100 && Simulation.Output(c).All(x=>x==0),"Delegating the factory order changes only actual equipment capacity");
        double guns=c.Guns;
        var work=game.ConstructionSchedule(c).First();
        game.Advance(1);
        check(Near(c.Guns,guns) && c.Ledger.Made.Guns==0 && c.Ledger.Made.Ships>0 &&
            c.Building[0].Done>0 && work.Daily>0 && c.Ordnance.Produced>0,
            "Lent workshops help a construction site while independent yards and ammunition production continue");
        c.Guns=0;
        game.Advance(23);
        check(c.AutoIndustry && c.Production[0]>90 && c.Engineering<100 &&
            c.Tooling[0]<1 && c.Guns>0 && !game.S.Agreements.Any(x=>x.A==c.Tag && x.Kind=="aid"),
            "A delegated civilian review restarts a depleted line with a training cost and cannot sign foreign aid");
        check(desk.Run("procure manual").Ok && !c.AutoIndustry && desk.Run("procure works 0").Ok &&
            desk.Run("production 45 10 25 20").Ok,"The cabinet can hand the shops back to the player");
        game.Advance(27);
        check(c.Production.SequenceEqual([45,10,25,20]) && c.Engineering==0 &&
            Simulation.Deserialize(game.Serialize()).Serialize()==game.Serialize(),"Manual choices survive a monthly review and a reload");

        var allies=new Simulation(443);var source=allies.C("GER");var ally=allies.C("ITA");
        ally.Bloc=source.Bloc;ally.Guns=0;ally.Auto=false;
        source.Guns=300000;source.Support=80;source.NextPlan=0;
        source.Tanks=source.Trucks=source.Aircraft=0;
        allies.Advance(1);
        var contract=allies.S.Agreements.FirstOrDefault(x=>x.A=="GER" && x.B=="ITA" && x.Relief);
        check(contract is {Goods:"guns",Kind:"aid"} && contract.Amount>0,
            "An ally at war can request available rifles that the donor can actually spare");
        allies.Advance(1);
        check(ally.Ledger.Inward.Guns>0 && source.Ledger.Outward.Guns>=ally.Ledger.Inward.Guns,
            "Relief travels through the normal freight book and is deducted before delivery");
        ally.Guns=280000;source.NextPlan=0;
        allies.Advance(1);
        check(!allies.S.Agreements.Contains(contract!),"Emergency aid stands down when its partner is fully equipped");
        allies.Validate();
    }
}
