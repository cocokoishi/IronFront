using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class ExtractionTest
{
    public static void Run(Action<bool,string> check)
    {
        var sim=new Simulation(337,"LUX");
        var small=sim.Player!;
        sim.S.GlobalAI=false;
        double demand=Simulation.Extraction(small,"steel");
        check(sim.GrantFocus(small,"oilfields").Ok && sim.GrantFocus(small,"investment").Ok &&
            sim.GrantFocus(small,"heavy").Ok && Simulation.Extraction(small,"oil")==0 &&
            Simulation.Extraction(small,"rubber")==0 && sim.Offers(small,"oil")==0 &&
            Math.Abs(Simulation.Extraction(small,"steel")-demand*1.12)<1e-5,
            "Industrial projects depend on actual fields and cannot turn a zero endowment into exports");
        var intact=sim.Serialize();
        small.BaseOil+=5;small.BaseSteel+=12;small.BaseRubber+=6;
        sim.S.LocalResources=false;
        var restored=Simulation.Deserialize(sim.Serialize());
        check(restored.Serialize()==intact && Simulation.Deserialize(restored.Serialize()).Serialize()==intact,
            "Legacy fixed increments migrate once, without touching inventories or double-crediting projects");
        var sov=restored.C("SOV");
        int source=Find("巴库");
        check(restored.GrantFocus(sov,"oilfields").Ok && Simulation.SourceOutput(sov,"oil").Projects<=5,
            "Prospecting yields are bounded for major producing countries");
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
        check(processed.Plants>0 && processed.Fields==0 && Math.Abs(processed.Projects-.10*processed.Plants)<1e-6 &&
            Math.Abs(Simulation.Extraction(small,"oil")-processed.Net)<1e-6,
            "A country without oil still gains a processing bonus after it builds a working refinery");
        restored.Validate();
    }
}
