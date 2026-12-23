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
        restored.R(small.Capital).Refinery=1;
        var home=small.Capital;
        restored.Reassign(small,[home],false);
        restored.Advance(14);
        var processed=Simulation.SourceOutput(small,"oil");
        check(processed.Plants>0 && processed.Fields==0 && processed.Processing==0 &&
            Math.Abs(Simulation.Extraction(small,"oil")-processed.Net)<1e-6,
            "A working refinery contributes the physical plant yield without a policy bonus");
        restored.Validate();
    }
}
