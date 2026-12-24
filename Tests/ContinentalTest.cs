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
        var deployment=Simulation.Deserialize(original);
        var staff=deployment.C("GER");var target=deployment.C("SOV");
        deployment.S.Agreements.RemoveAll(r=>r.Matches("GER","SOV"));
        deployment.S.Pressures[key]=depth.Cost*.41;
        foreach(var corps in staff.Armies)
        {
            corps.Theatre="SOV";
            corps.Supply=corps.Issued=corps.Org=1;
        }
        var distant=deployment.Evaluate(staff,depth);
        int line=deployment.Lands(staff.Tag).First(i=>Map[i].Adjacent.Any(j=>deployment.Controller(j)==target));
        foreach(var corps in staff.Armies)
        {
            Require(deployment.MoveNow(staff,corps,line));
            Require(deployment.Direct(staff,corps.Id,"auto"));
            corps.Theatre="SOV";
        }
        var assembled=deployment.Evaluate(staff,depth);
        check(distant.Forecast is {FieldPreparation:0} && assembled.Forecast is {Assembled:>0,FieldPreparation:>0} &&
            assembled.Preparation>distant.Preparation && assembled.Preparation<=distant.Preparation+.34,
            "The staff counts supplied formations on departure fields, never a paper assignment in the rear");
        foreach(var corps in staff.Armies)corps.Stocks=corps.Supply=corps.Issued=0;
        check(deployment.Evaluate(staff,depth).Preparation==distant.Preparation &&
            deployment.S.Pressures[key]==depth.Cost*.41,
            "The assembly contribution vanishes when deliveries fail without changing political work");
        CheckCallUp(Simulation.Deserialize(original),check);
    }

    private static void CheckCallUp(Simulation g,Action<bool,string> check)
    {
        var west=g.C("GER");var east=g.C("SOV");
        g.S.Agreements.RemoveAll(r=>r.Matches("GER","SOV"));
        foreach(var i in Simulation.Interests)
            if(i.Actor=="SOV" || i.Actor=="GER" && i.Target!="SOV")g.C(i.Actor).Cooldown[i.Target]=g.D+210;
        var fields=g.Lands("GER").Where(i=>Map[i].Adjacent.Any(j=>g.Controller(j)==east)).ToArray();
        int front=fields[0];
        int opposite=Map[front].Adjacent.First(i=>g.Controller(i)==east);
        Require(g.Reassign(west,Origins["POL"],true));
        foreach(int tile in fields.Take(4))Require(g.Spawn(west,"infantry",tile,2));
        foreach(var u in west.Armies.Where(u=>u.At==west.Capital))Require(g.Direct(west,u.Id,"auto"));
        int rear=Find("海参崴");
        foreach(var u in east.Armies)
        {
            Require(g.MoveNow(east,u,rear));
            Require(g.Direct(east,u.Id,"auto"));
        }
        Require(g.MoveNow(east,east.Armies[^1],opposite));
        east.Auto=west.Auto=true;
        int committed=0;
        for(int pass=0;pass<3;pass++)
        {
            g.S.Pressures["GER/SOV"]=239;
            west.Readiness=.94;west.Supply=1;
            g.Advance(28);
            int count=east.Armies.Where(u=>u.Theatre=="GER").Sum(u=>u.Divisions);
            committed=Math.Max(committed,count);
            check(count<east.Divisions*.72,$"Warning {pass+1} includes formations that are already on the railway");
        }
        check(committed>0 && east.Armies.Any(u=>u.At==rear && u.Theatre!="GER") &&
            east.Armies.Any(u=>u.Theatre=="GER" && u.Route.Count>0),
            "Successive warnings send a real contingent without stripping the opposite border");
        g.Validate();
    }
}
