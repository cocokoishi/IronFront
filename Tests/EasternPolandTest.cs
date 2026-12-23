using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class EasternPolandTest
{
    private static Simulation Quiet(string player="")
    {
        var game=new Simulation(803,player);
        foreach(var side in game.Active)side.Auto=side.Tag is "GER" or "SOV" && side.Tag!=player;
        foreach(var tag in new[]{"GER","SOV","POL"})
        {
            var side=game.C(tag);
            side.Readiness=.86;side.Stability=71;side.Support=65;side.Power=240;side.Posture="hold";
        }
        game.S.Tension=52;
        return game;
    }

    private static Incident Question(Simulation game,string key)=>game.S.Choices.SingleOrDefault(q=>q.Key==key)??
        throw new InvalidOperationException($"No {key} on day {game.D}. {game.S.Eastern?.Stage} {game.S.Eastern?.Note}");

    private static void Require(Result result)
    {
        if(!result.Ok)throw new InvalidOperationException(result.Message);
    }

    private static void Start(Simulation game)=>Require(game.Declare(game.C("GER"),game.C("POL"),true));

    private static void Protocol(Action<bool,string> check)
    {
        var game=Quiet("GER");
        game.ValidateNewsroom();
        game.Advance(7);
        var west=game.C("GER");var east=game.C("SOV");var poland=game.C("POL");
        check(game.S.Eastern==null,"A tense world and two neighbours are not a Polish crisis");
        Require(game.Justify(west,poland));
        game.Advance(7);
        var item=Question(game,"eastpact");
        check(game.Examine(item).Expiry=="b" && !game.Agreement("GER","SOV","pact"),
            "No nonaggression pact is signed in the player's name");
        var duplicate=Simulation.Deserialize(game.Serialize());
        duplicate.Advance(item.Expire-game.D);
        check(duplicate.S.Eastern?.Stage==EasternStage.Refused && !duplicate.Agreement("GER","SOV","pact"),
            "A timed-out offer is refused and survives loading");
        var cancelled=Simulation.Deserialize(game.Serialize());
        cancelled.C("GER").Power=0;
        check(!cancelled.Decide(item.Id,"a").Ok && Question(cancelled,"eastpact").Id==item.Id,
            "Losing the political funds blocks acceptance without losing the decision");
        Require(cancelled.Decide(item.Id,"b"));
        check(!cancelled.Agreement("GER","SOV","pact"),"Explicit rejection keeps both governments unbound");
        double wg=west.Power,eg=east.Power;
        Require(game.Decide(item.Id,"a"));
        check(game.S.Eastern?.Signed==game.D && game.Agreement("GER","SOV","pact") &&
            !game.MayFight(east,west) && wg-west.Power==38 && eg-east.Power==38 &&
            game.Lands("POL").Count==Origins["POL"].Length && !east.Hostile("POL") && !west.Hostile("POL"),
            "A signed nonaggression protocol consumes both mandates but grants no land or war");
        check(!game.Agreement("GER","SOV","access") && !game.Allies(east,west),
            "No military transit or alliance accompanies the confidential protocol");
        game.Validate();
    }

    private static void Invasion(Action<bool,string> check)
    {
        var game=Quiet("SOV");
        Start(game);
        game.Advance(7);
        Require(game.Decide(Question(game,"eastpact").Id,"a"));
        game.Advance(9);
        check(!game.S.Choices.Any(q=>q.Key=="eastentry") && !game.C("SOV").Hostile("POL"),
            "A western declaration with no advance does not justify eastern intervention");
        int[] western=Origins["POL"].OrderBy(i=>Map[i].Longitude).Take(68).ToArray();
        Require(game.Reassign(game.C("GER"),western,false));
        var east=game.C("SOV");
        east.Technologies.Add("winter");
        int[] assembly=Origins["SOV"].Where(i=>Map[i].Adjacent.Any(j=>game.Controller(j).Tag=="POL"))
            .OrderBy(i=>Distance(i,Find("明斯克"))).Take(6).ToArray();
        foreach(var pair in east.Armies.Take(6).Zip(assembly))Require(game.MoveNow(east,pair.First,pair.Second));
        var distant=Simulation.Deserialize(game.Serialize());
        var absent=distant.C("SOV");
        foreach(var army in absent.Armies)Require(distant.MoveNow(absent,army,absent.Capital));
        distant.Advance(6);
        check(!distant.S.Choices.Any(q=>q.Key=="eastentry") && !absent.Hostile("POL"),
            "No intervention without a physically assembled border force");
        game.Advance(3);
        var order=Question(game,"eastentry");
        check(!east.Hostile("POL") && game.Examine(order).Expiry=="b" &&
            game.Examine(order).Decision.Body.Contains("边境可战"),
            "The player sees a new entry decision with local force and logistical evidence");
        var neutral=Simulation.Deserialize(game.Serialize());
        Require(neutral.Decide(order.Id,"b"));
        neutral.Advance(8);
        check(!neutral.C("SOV").Hostile("POL") && neutral.Agreement("GER","SOV","pact"),
            "Rejecting intervention preserves nonaggression without starting a war");
        var pledged=Simulation.Deserialize(game.Serialize());
        Require(pledged.Pact(pledged.C("SOV"),pledged.C("POL"),true));
        check(!pledged.Decide(order.Id,"a").Ok && !pledged.C("SOV").Hostile("POL"),
            "A later Polish-Soviet pact supersedes a pending authorization");
        double pp=east.Power;int territory=game.Lands("SOV").Count;
        Require(game.Decide(order.Id,"a"));
        check(game.Conflict("SOV","POL") is {A:"SOV",Type:"land"} && game.Lands("SOV").Count==territory &&
            pp-east.Power==32 && game.S.Eastern?.Entered==game.D && game.S.News.Any(n=>n.Topic=="eastentry"),
            "Approval opens a real second war and no eastern cell changes hands at entry");
        game.Validate();
    }

    private static void Refusals(Action<bool,string> check)
    {
        var defence=Quiet();
        Require(defence.Guarantee(defence.C("SOV"),defence.C("POL"),true));
        Start(defence);defence.Advance(7);
        check(defence.S.Eastern==null && defence.C("SOV").Hostile("GER"),
            "Existing defence promises can put the proposed partners on opposite sides");
        var hard=Quiet();
        hard.C("SOV").Trust["POL"]=78;
        Start(hard);hard.Advance(7);
        check(hard.S.Eastern?.Stage==EasternStage.Refused && !hard.Agreement("GER","SOV","pact"),
            "An AI government with a strong Polish relationship can decline the proposal");
        var scoped=Quiet();
        var parliament=scoped.C("ENG");parliament.Auto=true;parliament.Power=190;parliament.Support=60;
        scoped.C("GER").Captures=2;scoped.Advance(28);
        check(parliament.Guarantees.Contains("POL") && parliament.Decisions.Contains("guarantee/POL/GER"),
            "A defence pledge requested by a specific threat records its scope");
        Start(scoped);
        Require(scoped.Declare(scoped.C("SOV"),scoped.C("POL"),true));
        check(parliament.Hostile("GER") && !parliament.Hostile("SOV"),
            "A remote guarantor need not add another great-power enemy under a restricted pledge");
        var open=Quiet();
        var ally=open.C("ENG");ally.Auto=true;
        Require(open.Guarantee(ally,open.C("POL"),true));
        Require(open.Declare(open.C("SOV"),open.C("POL"),true));
        check(ally.Hostile("SOV"),"An unrestricted defence promise remains enforceable against the same aggressor");
    }


    private static Simulation Occupation()
    {
        // Scenario setup only. The test explicitly creates a western
        // occupation and a small eastern bridgehead, then tests changeover.
        var game=Quiet("SOV");
        var west=game.C("GER");var east=game.C("SOV");var poland=game.C("POL");
        Require(game.Pact(west,east,true));
        Require(game.Annex(west,poland,"defeat"));
        Require(game.Reassign(east,Origins["POL"].Where(i=>Map[i].Longitude>24.65).ToArray(),false));
        game.S.Eastern=new(){Stage=EasternStage.Intervention,Signed=0,Entered=0};
        foreach(var unit in east.Armies)unit.Order="hold";
        foreach(var unit in west.Armies)unit.Order="hold";
        game.Advance(3);
        return game;
    }

    private static void Handover(Action<bool,string> check)
    {
        var game=Occupation();
        var order=Question(game,"eastline");
        var refusal=Simulation.Deserialize(game.Serialize());
        int westBefore=game.Lands("GER").Count;
        Require(refusal.Decide(order.Id,"b"));refusal.Advance(12);
        check(refusal.Lands("GER").Count==westBefore && refusal.S.Eastern?.Stage==EasternStage.Refused,
            "A demarcation refusal keeps the actual line of occupation");
        var west=game.C("GER");var east=game.C("SOV");
        double w=west.Power,e=east.Power;
        Require(game.Decide(order.Id,"a"));
        game.Advance(3);
        check(game.S.Eastern?.Handovers==0 && game.Lands("GER").Count==westBefore &&
            west.Power<w && east.Power<e,"Negotiation costs political power but grants no unattended territory");
        int bridge=Origins["POL"].Where(i=>game.Controller(i)==east &&
            Map[i].Adjacent.Any(j=>game.Controller(j)==west && Map[j].Tag=="POL"))
            .OrderBy(i=>Distance(i,Find("布列斯特"))).First();
        Require(game.Spawn(east,"infantry",bridge,2));
        var lead=east.Armies[^1];
        Simulation.ResetOrder(lead);
        game.Advance(3);
        int next=lead.To;
        check(lead.Duty=="demarcation" && lead.Arrive>game.D && lead.At==bridge &&
            Map[bridge].Adjacent.Contains(next) && game.Controller(next)==west,
            "An assembled receiving column marches over one adjacent edge while the prior controller remains in place");
        string inTransit=game.Serialize();
        int days=lead.Arrive-game.D;
        var guarded=Simulation.Deserialize(inTransit);
        Require(guarded.Spawn(guarded.C("GER"),"infantry",next,2));
        guarded.Advance(days);
        check(guarded.Controller(next).Tag=="GER" && guarded.C("GER").Armies[^1].At==next &&
            guarded.C("SOV").Armies.Single(u=>u.Id==lead.Id).At==bridge,
            "A late manual garrison vetoes the post exchange without displacing any army");
        var revoked=Simulation.Deserialize(inTransit);
        revoked.S.Agreements.RemoveAll(r=>r.Kind=="pact" && r.Matches("GER","SOV"));
        revoked.Advance(days);
        check(revoked.Controller(next).Tag=="GER" && revoked.S.Eastern?.Stage==EasternStage.Closed,
            "The commission cannot continue moving the boundary after a diplomatic rupture");
        var replay=Simulation.Deserialize(inTransit);
        game.Advance(days);replay.Advance(days);
        check(lead.At==next && game.Controller(next)==east && game.R(next).Owner=="POL" &&
            game.S.Eastern?.Handovers==1 && game.Lands("GER").Count==westBefore-1 &&
            game.S.Movements.Any(m=>m.Id==lead.Id && m.From==bridge && m.To==next && m.Kind=="march"),
            "One completed march exchanges one occupied post and preserves Polish ownership");
        check(game.Serialize()==replay.Serialize(),"A saved changeover replays exactly across arrival");
        game.Validate();
    }

    private static void Flank(Action<bool,string> check)
    {
        var game=Quiet();
        var actor=game.C("GER");var enemy=game.C("FRA");
        var belgium=Simulation.Interests.Single(i=>i.Actor==actor.Tag && i.Target=="BEL");
        var netherlands=Simulation.Interests.Single(i=>i.Actor==actor.Tag && i.Target=="HOL");
        check(game.Evaluate(actor,belgium).Value==0,
            "A neutral transit state is not targeted when no opposing front exists");
        Require(game.Declare(actor,enemy,true));
        int[] direct=Origins[enemy.Tag].Where(i=>Map[i].Adjacent.Any(j=>Map[j].Tag==actor.Tag)).ToArray();
        foreach(int at in direct)game.R(at).Fort=0;
        var open=game.Evaluate(actor,belgium);
        foreach(int at in direct)game.R(at).Fort=8;
        string before=game.Serialize();
        var fortified=game.Evaluate(actor,belgium);
        var overseas=game.Evaluate(actor,netherlands);
        check(open.Value==0 && fortified.Value>=38 && fortified.Reason.Contains("正面阻力"),
            $"A fortified frontage can justify the cost of a landward turning move. Clear {open.Value:0.#}, defended {fortified.Value:0.#}. {fortified.Reason}");
        check(overseas.Value==0 && overseas.Reason.Contains("连通两国本土"),
            "A French-Dutch frontier in South America is not an approach to Paris");
        var alternatives=game.Assess(actor);
        check(alternatives.Any(a=>a.Target=="SWI") && !actor.Hostile("SWI") &&
            !game.Agreement("GER","SWI","access") && game.Serialize()==before,
            "The staff can study another contiguous neutral road without gaining passage or changing state");
        foreach(var unit in actor.Armies)Require(game.MoveNow(actor,unit,actor.Capital));
        var estimate=game.Evaluate(actor,belgium);
        int[] hidden=Origins[enemy.Tag].Where(i=>Map[i].Adjacent.Any(j=>Map[j].Tag=="BEL") &&
            !game.InSight(actor,enemy,i)).ToArray();
        foreach(int at in hidden)game.R(at).Fort=10;
        check(hidden.Length>0 && game.Evaluate(actor,belgium).Reason==estimate.Reason,
            "Unobserved construction on the far side of the neutral route remains unknown");
        game.Conflict(actor.Tag,enemy.Tag)!.Milestones["bypass/"+actor.Tag]=game.D;
        check(game.Evaluate(actor,belgium).Value==0 && !game.Assess(actor).Any(a=>a.Target=="SWI"),
            "An existing diversion cannot be reused to open successive neutral wars");
        game.Validate();
    }

    public static void Run(Action<bool,string> check)
    {
        Protocol(check);
        Invasion(check);
        Refusals(check);
        Handover(check);
        Flank(check);
    }
}
