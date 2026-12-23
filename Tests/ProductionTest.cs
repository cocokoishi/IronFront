using IronFront.Core;

internal static class ProductionTest
{
    internal static void Run(Action<bool,string> check)
    {
        static bool Close(double a,double b)=>Math.Abs(a-b)<1e-6;
        var game=new Simulation(842,"GER");game.S.GlobalAI=false;
        var nation=game.Player!;var desk=new Desk(game);
        nation.Efficiency=.98;nation.Stability=96;
        nation.Steel=1200;nation.Rubber=8;nation.Conscription=1;
        nation.BaseRubber=0;nation.RubberDelta=0;
        var before=game.Serialize();
        check(!desk.Run("production 10 30 60 10 40").Ok && !desk.Run("production 10 30 50 10 101").Ok &&
            !desk.Run("factoryplan 10 30").Ok && !desk.Run("dockyards -1").Ok && game.Serialize()==before,
            "Reject invalid combined allocations without changing either military factories or yards");
        int[] mix=[23,38,20,19];
        var plan=game.PreviewIndustry(nation,mix,80);
        check(desk.Run("factoryplan 23 38 20 19 80").Data is ProductionPreview && desk.Run("dockyards").Ok &&
            game.Serialize()==before && plan.Rubber.FirstShortage is >0 and <=30,
            "Drafts estimate 30 days of input cover without consuming materials or advancing time");
        var old=Simulation.Output(nation);
        check(desk.Run("production 23 38 20 19 80").Ok && nation.MerchantShare==80 &&
            nation.Tooling[1] is >.5 and <1 && nation.Tooling[0]==1 && nation.Tooling[2]==1 &&
            nation.Tooling[3]==1 && Close(Simulation.Output(nation)[2],old[2]) && nation.Efficiency==.98,
            "Only extra crews newly assigned to a line have a learning cost");
        var tool=nation.Tooling.ToArray();
        check(desk.Run("produce 23 38 20 19").Ok && nation.Tooling.SequenceEqual(tool) && nation.MerchantShare==80,
            "Reconfirming a four-way split neither retrains workers nor overwrites the shipbuilding order");
        var warships=game.PreviewIndustry(nation,merchant:0);
        var shipping=game.PreviewIndustry(nation,merchant:100);
        check(shipping.Ships==0 && warships.Convoys==0 &&
            Close(plan.Ships/warships.Ships+plan.Convoys/shipping.Convoys,1),
            "A finite pool of dockyard work is shared between warships and transport hulls");
        double guns=nation.Guns,tanks=nation.Tanks,trucks=nation.Trucks,planes=nation.Aircraft;
        double ships=nation.Ships,convoys=nation.Convoys;
        game.Advance(1);
        check(Close(nation.Tanks-tanks,plan.Lines[1].Daily) && Close(nation.Trucks-trucks,plan.Lines[2].Daily) &&
            Close(nation.Convoys-convoys,plan.Convoys) && nation.Tooling[1]>tool[1],
            "The first shift matches the proposed quantities at fixed productivity and improves proficiency");
        game.Advance(29);
        check(Close(nation.Guns-guns,plan.Lines[0].Month) && Close(nation.Tanks-tanks,plan.Lines[1].Month) &&
            Close(nation.Trucks-trucks,plan.Lines[2].Month) && Close(nation.Aircraft-planes,plan.Lines[3].Month) &&
            Close(nation.Ships-ships,plan.MonthShips) && Close(nation.Convoys-convoys,plan.MonthConvoys) &&
            Close(nation.Rubber,plan.Rubber.AfterMonth) && Close(nation.Steel,plan.Steel.AfterMonth),
            "Thirty live production days agree with all six projections and material stores under fixed conditions");
        var loaded=Simulation.Deserialize(game.Serialize());
        check(loaded.Player!.Tooling.SequenceEqual(nation.Tooling) && loaded.Player.MerchantShare==80 &&
            desk.Run("dockyards 100").Ok && nation.Production.SequenceEqual(mix),
            "Saved tool proficiency and ship assignments are independent of military allocation");
        nation.Steel=10000;nation.Rubber=0;nation.RubberDelta=-5000;
        var lacking=game.PreviewIndustry(nation);nation.Rubber=10000;
        var plenty=game.PreviewIndustry(nation);
        check(lacking.Rubber.FirstShortage==1 && lacking.Lines[0].Daily==plenty.Lines[0].Daily &&
            lacking.Lines[2].Daily<plenty.Lines[2].Daily && lacking.Lines[3].Daily<plenty.Lines[3].Daily,
            "Rubber shortages reduce vehicle and air output without penalizing the infantry line");
        check(desk.Run("production 100 0 0 0").Ok && Simulation.Demand(nation,"rubber")==0,
            "An all-infantry workshop does not buy rubber for idle vehicle factories");
        nation.Yards=0;
        string frozen=game.Serialize();
        check(!desk.Run("production 25 25 25 25 0").Ok && game.Serialize()==frozen,
            "A country without dockyards cannot partially execute an invalid mixed order");
    }
}
