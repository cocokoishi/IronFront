using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class ContinentalTest
{
    private static void Require(Result result){if(!result.Ok)throw new Exception(result.Message);}
    public static void Run(Action<bool,string> check)
    {
        var g=new Simulation(101);
        foreach(var state in g.Active)state.Auto=false;
        var west=g.C("GER");var east=g.C("SOV");
        var depth=Simulation.Interests.Single(i=>i.Kind=="depth" && i.Actor==west.Tag);
        g.S.Tension=68;
        west.Fuel=3000;west.Support=85;west.Readiness=.94;west.Stability=80;west.Power=450;
        west.Trust[east.Tag]=-76;
        Require(g.Pact(west,east,true));
        var accord=g.S.Agreements.Single(d=>d.Matches(west.Tag,east.Tag) && d.Kind=="pact");
        accord.Until=g.D+171;
        check(g.Evaluate(west,depth).Value==0,"A pact nearing expiry is no substitute for a real common frontier");
        Require(g.Annex(west,g.C("POL"),"defeat"));
        Require(g.Spawn(west,"infantry",west.Capital,18));
        accord.Until=g.D+500;
        check(g.Evaluate(west,depth).Value==0,"A long-running pact shelves war studies");
        accord.Until=g.D+171;
        var original=g.Serialize();var study=g.Evaluate(west,depth);
        check(study.Value>=38 && study.Reason.Contains("仅限参谋研究") && original==g.Serialize() &&
            !g.MayFight(west,east) && !g.Declare(west,east,true).Ok,
            "An adverse strategic outlook may warrant staff studies, never a violation of a current pact");
        var truce=Simulation.Deserialize(original);
        truce.S.Agreements.Single(r=>r.Matches(west.Tag,east.Tag)).Kind="truce";
        check(truce.Evaluate(truce.C(west.Tag),depth).Value==0,"An armistice is not a planning window");
        west.Trust[east.Tag]=28;
        check(g.Evaluate(west,depth).Value==0,"Better relations remove the case for secret preparation");
        west.Trust[east.Tag]=-76;
        foreach(var goal in Simulation.Interests.Where(i=>i.Actor=="GER" && i!=depth))
            west.Cooldown[goal.Target]=g.D+260;
        west.Auto=true;
        var key=west.Tag+"/"+east.Tag;
        g.S.Pressures[key]=depth.Cost*.56;
        g.Advance(21);
        check(g.S.Pressures.GetValueOrDefault(key)>depth.Cost*.56 && g.S.Pressures[key]<=depth.Cost*.57 &&
            !west.Hostile(east.Tag) && west.Aim==east.Tag && west.Armies.All(u=>u.Theatre!=east.Tag),
            "The staff can study a border while both a public crisis and active mustering remain blocked");
        Require(g.Guarantee(west,east,true));
        check(g.Evaluate(west,depth).Value==0,"A new guarantee closes the contingency study");
        g.Validate();
    }
}
