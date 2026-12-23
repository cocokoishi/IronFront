using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class ExtractionTest
{
    public static void Run(Action<bool,string> check)
    {
        var sim=new Simulation(337,"LUX");
        var small=sim.Player!;
        sim.S.GlobalAI=false;
        check(Simulation.Extraction(small,"oil")==0 &&
            Simulation.Extraction(small,"rubber")==0 && sim.Offers(small,"oil")==0 &&
            Math.Abs(Simulation.Extraction(small,"steel")-small.Def.Steel)<1e-5,
            "Production without local fields or operating plants cannot turn zero endowment into exports");
        var intact=sim.Serialize();
        small.BaseOil+=5;small.BaseSteel+=12;small.BaseRubber+=6;
        small.PreviousProgrammes=["oilfields","investment","heavy"];
        sim.S.LocalResources=false;
        var restored=Simulation.Deserialize(sim.Serialize());
        check(restored.Serialize()==intact && Simulation.Deserialize(restored.Serialize()).Serialize()==intact,
            "Legacy fixed increments migrate once, without touching inventories or double-crediting projects");
        var sov=restored.C("SOV");
        int source=Find("巴库");
        check(restored.Unlock(sov,"refining").Ok && Simulation.SourceOutput(sov,"oil").Processing>0,
            "Raw fuel gains depend on available fields and refining technology");
        var before=Simulation.SourceOutput(sov,"oil");
        var other=restored.C("GER");
        check(restored.Reassign(other,[source],false).Ok &&
            Simulation.SourceOutput(sov,"oil").Fields<before.Fields &&
            Simulation.SourceOutput(other,"oil").Fields>other.Def.Oil,
            "Oil follows physical control, reduced by occupation and damage");
        small=restored.Player!;
        restored.R(small.Capital).Refinery=1;small.Coal=140;
        var home=small.Capital;
        restored.Reassign(small,[home],false);
        restored.Advance(14);
        var processed=Simulation.SourceOutput(small,"oil");
        check(processed.Plants>0 && processed.Fields==0 && processed.Processing==0 &&
            Math.Abs(Simulation.Extraction(small,"oil")-processed.Net)<1e-6,
            "A working refinery contributes the physical plant yield without a policy bonus");
        restored.Validate();

        // Two goods leave the same shift. Fractional rations must not each
        // draw an independent full shift from the last four units of coal.
        var plant=new Simulation(1938,"LUX");plant.S.GlobalAI=false;
        var c=plant.Player!;var desk=new Desk(plant);
        bool Near(double x,double y)=>Math.Abs(x-y)<.00001;
        plant.R(c.Capital).Refinery=1;plant.Reassign(c,[c.Capital],false);
        c.Efficiency=.98;c.Stability=96;
        check(plant.Unlock(c,"synthetic").Ok && desk.Run("stock coal 12").Ok &&
            Near(c.Coal,12) && c.Convoys==0 && Simulation.Extraction(c,"coal")==0,
            "A landlocked workshop can stock imported coal without a domestic seam or a phantom convoy");
        var frame=plant.Serialize();var plan=plant.PreviewIndustry(c);
        check(plan.Coal.FirstShortage==2 && Near(plan.Coal.Demand,8) && Near(plan.Coal.AfterMonth,0) &&
            plant.Serialize()==frame,"The factory draft forecasts the shortage without running the furnaces");
        plant.Advance(1);
        check(Near(c.Coal,4) && Near(c.StoredOil,6) && Near(Simulation.SourceOutput(c,"rubber").Plants,1),
            "One full eight-unit charge makes fuel and elastomer together");
        plant.Advance(1);
        check(Near(c.Coal,0) && Near(c.CoalSupply,.5) && Near(c.StoredOil,3) && Near(Simulation.Extraction(c,"rubber"),.5),
            "A half charge halves both products and leaves no negative coal");
        plant.Advance(28);
        check(Near(c.StoredOil,0) && Near(Simulation.Extraction(c,"rubber"),0) &&
            Near(c.Rubber,plan.Rubber.AfterMonth) && Near(c.Coal,plan.Coal.AfterMonth),
            "Empty furnaces produce neither good and the rolling forecast reconciles with the live month");
        c.Fuel=0;c.Consumption=75;
        var major=plant.C("GER");major.Fuel=0;major.Consumption=75;
        check(plant.FuelPlantGap(c)==0 && plant.FuelPlantGap(major)>0,
            "Construction considers available feedstock as well as fuel demand");
        check(desk.Run("suppliers coal").Ok && desk.Run("trade GER coal 8").Ok,"Coal purchases go through the contract book");
        plant.Advance(1);
        var receipt=plant.S.Agreements.Single(x=>x.A=="LUX" && x.Goods=="coal");
        check(receipt.Delivered>0 && Near(c.CoalSupply,receipt.Delivered/8) && Near(c.StoredOil,receipt.Delivered*.75),
            "Usable imports enter the furnace after route losses and on the same day");
        check(desk.Run("add_coal 3").Ok && Near(Simulation.Extraction(c,"coal"),3) && c.Coal==0,
            "Changing daily extraction is distinct from a delivery to the coal store");
        plant.Validate();

        var old=new Simulation(1936,"GER");var coalfield=Find("埃森");var junction=Find("科隆");
        double beforeBreak=old.Accessible(coalfield).Coal;
        old.R(junction).Damage=.9;
        double afterBreak=old.Accessible(coalfield).Coal;
        check(afterBreak<beforeBreak && afterBreak>beforeBreak*.5 &&
            old.Passing(junction).Coal>0,"Damaging a coal route loses only its dependent share of the mine");
        old.S.CoalLedger=false;old.Player!.Coal=0;old.Player.BaseCoal=0;
        var upgrade=Simulation.Deserialize(old.Serialize());
        var copy=Simulation.Deserialize(upgrade.Serialize());
        check(upgrade.Player!.Coal>0 && upgrade.Player.BaseCoal==major.Def.Coal &&
            Near(upgrade.Player.Coal,copy.Player!.Coal) && upgrade.Serialize()==copy.Serialize(),
            "Pre-coal saves survey accessible seams exactly once, preserving the next save verbatim");
    }
}
