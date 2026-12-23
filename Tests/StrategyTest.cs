using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class StrategyTest
{
    private static Simulation Quiet(int seed)
    {
        var game=new Simulation(seed);
        foreach(var side in game.S.Countries.Values)side.Auto=false;
        return game;
    }

    private static void SeaRoute(Action<bool,string> check)
    {
        var game=Quiet(611);
        var side=game.C("JAP");
        var objective=Simulation.Interests.Single(x=>x.Actor==side.Tag && x.Target=="INS");
        side.Auto=true;side.Embargoed=true;side.Ships=260;side.Convoys=460;side.SeaMission="supremacy";
        side.Fuel=23000;side.Power=180;
        var assessment=game.Evaluate(side,objective);
        check(assessment is {Value:>=38,Forecast:{Origin:>0,Destination:>0,SailingKm:>0,FreeConvoys:>20}} &&
            assessment.Forecast.SailingKm<=Simulation.AmphibiousRange(side) &&
            assessment.Forecast.RequiredConvoys>=2*assessment.Forecast.Required,
            $"An embargoed oil importer can identify a physical route and fund a first wave ({assessment.Reason})");
        game.S.Pressures["JAP/INS"]=objective.Cost;
        string before=game.Serialize();
        var pact=Simulation.Deserialize(before);
        pact.Guarantee(pact.C("USA"),pact.C("INS"),true);
        var opposed=pact.Evaluate(pact.C(side.Tag),objective);
        check(opposed.Forecast!.PartnerCost>assessment.Forecast!.PartnerCost && opposed.Value<assessment.Value,
            "A new defence pledge increases the forecast cost before any war begins");
        var stranded=Simulation.Deserialize(before);
        var staff=stranded.C(side.Tag);
        staff.Convoys=0;
        check(stranded.Evaluate(staff,objective).Value==0,
            "The same interest is infeasible without available transport");
        stranded.Advance(7);
        check(!staff.Hostile("INS") && stranded.S.Pressures.GetValueOrDefault("JAP/INS")<objective.Cost,
            "Even fully funded preparations lose support when the shipping disappears");
        var spent=Simulation.Deserialize(before);
        spent.C(side.Tag).Fatigue=78;spent.Advance(7);
        check(!spent.C(side.Tag).Hostile("INS"),"A government exhausted by war will not open another ocean front");
        game.Advance(7);
        check(side.Hostile("INS") && !side.Hostile("USA") && !side.Hostile("ENG") &&
            !side.Hostile("MAL") && !side.Hostile("PHI"),
            $"A resource dispute starts only its own conflict without automatic declarations against third countries ({side.PlanReason})");
        game.Validate();
    }

    private static void Frontier(Action<bool,string> check)
    {
        var game=Quiet(612);var home=game.C("SOV");var target=game.C("FIN");
        home.Auto=target.Auto=true;game.S.InvasionAI=false;
        foreach(var side in new[]{home,target})
            foreach(var army in side.Armies)
                if(!game.MoveNow(side,army,side.Capital).Ok)throw new InvalidOperationException("Cannot assemble frontier fixture");
        game.Declare(home,target,true);
        var war=game.Conflict(home.Tag,target.Tag)!;war.Type="limited";
        var held=Origins[target.Tag].Where(i=>!Map[i].Capital && Map[i].Adjacent.Any(j=>
            game.Controller(j)==home && game.SupplyAt(home,j)>.52)).OrderByDescending(i=>Distance(i,target.Capital))
            .Take(2).ToArray();
        check(held.Length==2 && game.Reassign(home,held,false).Ok,"Two unopposed border fields change hands");
        game.Advance(12);
        check(war.Active && held.All(i=>game.R(i).Owner==target.Tag),
            "A brief border advance earns no immediate territorial concession");
        var withdrawal=Simulation.Deserialize(game.Serialize());
        var losing=withdrawal.C(home.Tag);
        withdrawal.Conflict(home.Tag,target.Tag)!.LossA=losing.Fielded*.11;
        withdrawal.Advance(48);
        check(!losing.Hostile(target.Tag) && held.All(i=>withdrawal.R(i).Owner==target.Tag &&
            withdrawal.R(i).Control==target.Tag),"An exhausted attacker leaves the frontier without gaining territory");
        war.LossB=target.Fielded*.09;
        var heldByPlayer=Simulation.Deserialize(game.Serialize());
        heldByPlayer.Switch(target.Tag);heldByPlayer.Advance(48);
        check(heldByPlayer.C(home.Tag).Hostile(target.Tag) &&
            held.All(i=>heldByPlayer.R(i).Owner==target.Tag),
            "The cabinet cannot settle or transfer districts for a human defender");
        game.Advance(48);
        var granted=Origins[target.Tag].Where(i=>game.R(i).Owner==home.Tag).ToArray();
        check(!war.Active && granted.Length==1 && held.Contains(granted[0]) && game.Controller(granted[0])==home,
            "A limited settlement can retain only a supplied border district actually occupied during the campaign");
        game.Validate();
    }

    private static void Information(Action<bool,string> check)
    {
        var game=Quiet(613);game.Switch("BRA");game.S.Fog=true;
        var desk=new Desk(game);
        var government=game.C("GER");government.PlanReason="private-assembly-marker";
        string before=game.Serialize();
        var publicReport=desk.Run("why GER");
        check(publicReport.Ok && publicReport.Message.Contains("但泽走廊") &&
            !System.Text.Json.JsonSerializer.Serialize(publicReport).Contains("private-assembly-marker") &&
            game.Serialize()==before,"Foreign analysts see declared interests while operational reasons and reserves stay private");
        var subject=game.Player!;
        int district=Origins[subject.Tag].First(i=>Map[i].IsHub && !Map[i].Capital);
        check(!Simulation.Interests.Any(i=>i.Actor==subject.Tag) &&
            game.SetArea(game.C("ARG"),district,true).Ok && game.Assess(subject).Any(x=>x.Target=="ARG"),
            "The loss of a home district can create a concrete concern for a government without initial territorial ambitions");
        check(game.ChangeCore(subject.Tag,district,false).Ok && !game.Assess(subject).Any(x=>x.Target=="ARG"),
            "Renouncing a territorial claim removes the corresponding recovery objective");
        game.S.Fog=false;
        check(desk.Run("explain GER").Message.Contains("private-assembly-marker"),
            "Disabling fog explicitly reveals the cabinet analysis");
        game.S.Fog=true;game.Switch("");
        var report=desk.Run("why GER");
        check(report.Ok && report.Message.Contains("private-assembly-marker") && report.Message.Contains("未被牵制") &&
            report.Message.Contains("军需"),"An observer receives the cabinet rationale, ready force and shipping costs");
    }

    private static void Security(Action<bool,string> check)
    {
        var game=Quiet(614);
        var guarantor=game.C("ENG");
        guarantor.Auto=true;guarantor.Support=55;guarantor.Power=240;
        var peaceful=Simulation.Deserialize(game.Serialize());
        game.C("GER").Captures=2;
        game.Advance(28);peaceful.Advance(28);
        check(guarantor.Guarantees.Contains("POL") && !peaceful.C(guarantor.Tag).Guarantees.Contains("POL") &&
            guarantor.Power<peaceful.C(guarantor.Tag).Power,
            "Repeated territorial expansion can trigger a paid regional guarantee without a fixed date");
        var clone=Simulation.Deserialize(game.Serialize());
        game.Advance(28);clone.Advance(28);
        check(game.Serialize()==clone.Serialize(),"Regional commitments and diplomatic decisions replay across a saved turn");
    }

    private static void LocalAlarm(Action<bool,string> check)
    {
        var game=Quiet(615);
        var home=game.C("SOV");var neighbour=game.C("FIN");
        var dispute=Simulation.Interests.Single(i=>i.Actor==home.Tag && i.Target==neighbour.Tag);
        game.S.Tension=78;
        game.C("JAP").Captures=2;
        check(game.Evaluate(home,dispute).Value==0,
            "A distant territorial crisis alone is no reason to open an unrelated border dispute");
        var power=game.C("GER");power.Captures=2;
        int district=Origins[neighbour.Tag].First(i=>!Map[i].IsHub && Map[i].Adjacent.Any(j=>Map[j].Tag==home.Tag));
        check(game.SetArea(power,district,false).Ok && game.Evaluate(home,dispute).Value>=38,
            "The same border becomes a strategic concern when an expanding neighbour reaches it");
    }

    private static void ExistingCommitments(Action<bool,string> check)
    {
        var game=Quiet(619);
        var side=game.C("ITA");var claim=Simulation.Interests.Single(g=>g.Actor==side.Tag && g.Kind=="rival");
        side.Fuel=30000;side.Support=72;side.Convoys=300;side.Ships=140;game.S.Tension=80;
        check(game.Evaluate(side,claim).Value==0,
            "The Italian cabinet must clear the Adriatic ultimatum before a generic rival claim can start a war");
        // A different government has no outstanding historical ultimatum.
        // Keep the same ports, reserves, opponent and expeditionary costs.
        side.Government="王室";
        var prepared=game.Evaluate(side,claim);
        check(prepared is {Value:>=38,Forecast:{OpeningDays:>35}} &&
            prepared.Forecast.OpeningDays<prepared.Forecast.FuelDays,
            $"A naval expedition compares real loading and sailing time with the post-declaration fuel outlook ({prepared.Reason})");
        side.Fuel=side.Consumption*36;
        var shortfall=game.Evaluate(side,claim);
        check(shortfall.Value==0 && shortfall.Forecast!.FuelDays<shortfall.Forecast.OpeningDays,
            "Enough oil for today's departure does not cover the assembly and first stage of an additional war");
        side.Fuel=30000;
        foreach(var formation in side.Armies.Take(2))
        {
            game.MoveNow(side,formation,Find("阿斯马拉"));
            formation.Order="auto";formation.Theatre="ETH";formation.Org=.16;
            formation.Stocks=0;formation.Issued=.18;formation.Supply=.22;
        }
        var tied=game.Evaluate(side,claim);
        check(tied.Value==0 && tied.Forecast is {Strained:>0} && tied.Forecast.Ready>=tied.Forecast.Required,
            "A large reserve cannot conceal an existing expedition struggling to remain supplied");
    }

    private static void Consultation(Action<bool,string> check)
    {
        var game=Quiet(620);
        var ally=game.C("CAN");var threatened=game.C("ENG");var opponent=game.C("GER");
        game.Declare(opponent,threatened,true);
        ally.Auto=true;ally.Support=75;ally.Convoys=120;
        game.Spawn(ally,"infantry",ally.Capital,4);ally.Armies[^1].Order="auto";
        game.Advance(28);
        check(!ally.Hostile(opponent.Tag),"A distant partner cannot instantly join every war on a single consultation day");
        game.Advance(84);
        check(ally.Hostile(opponent.Tag),"With public support, free divisions and a sea link an ally can later join the defence");
    }

    public static void Run(Action<bool,string> check)
    {
        ExistingCommitments(check);
        Consultation(check);
        LocalAlarm(check);
        Information(check);
        Security(check);
        SeaRoute(check);
        Frontier(check);
        OilSanctionsTest.Run(check);
    }
}
