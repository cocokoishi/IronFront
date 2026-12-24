using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class SinoJapaneseTest
{
    private static void Require(Result action)
    {
        if(!action.Ok)throw new InvalidOperationException(action.Message);
    }

    private static Simulation District()
    {
        var g=new Simulation(1146,"JAP");
        g.S.GlobalAI=false;
        var side=g.C("JAP");
        Require(g.RemoveUnits(side,0,false));
        side.Readiness=.82;side.Stability=78;side.Support=74;side.Fuel=6000;
        foreach(int post in new[]{Find("秦皇岛"),Find("山海关"),Find("唐山"),Find("迁安")})
        {
            var field=g.Raise(side,"infantry",7,post);
            field.Theatre="CHI";field.Org=.95;field.Stocks=5;field.Magazine=4;
        }
        return g;
    }

    private static void Reply(Simulation game,string key,bool yes)
    {
        var item=game.S.Choices.Single(q=>q.Key=="negotiation" && q.Brief==key);
        Require(game.Decide(item.Id,yes?"a":"b"));
    }

    private static void Send(Simulation game)
    {
        Require(game.Propose("wanping"));
        game.Switch("CHI");
        game.Advance(1);
    }

    private static void Movement(Action<bool,string> check,string state)
    {
        foreach(bool forward in new[]{false,true})
        {
            var game=Simulation.Deserialize(state);
            var jp=game.C("JAP");var cn=game.C("CHI");
            int line=Find("通县"),rear=Map[line].Adjacent.First(i=>game.Controller(i).Tag=="EHB" &&
                Distance(i,Find("卢沟桥"))>Distance(line,Find("卢沟桥")) && game.InSight(cn,jp,i));
            var column=game.Raise(jp,"infantry",4,forward?rear:line);
            Send(game);Reply(game,"wanping",true);
            game.Switch("JAP");
            int target=forward?line:rear;
            Require(game.Direct(jp,column.Id,"move",target));
            game.AdvanceHours(1);
            check(column.At!=target && !game.Conference("northchina").Available,
                $"An order to march cannot by itself break the ceasefire. Moving to {Map[target].Name}.");
            var other=Simulation.Deserialize(game.Serialize());
            game.Advance(16);other.Advance(16);
            var motion=game.Conference("northchina");
            check(column.At==target && motion.Available==forward && game.Serialize()==other.Serialize() && !jp.Hostile("CHI"),
                $"Only an observed advance reopens the cabinet question. Advance {forward}, ruling {motion.State} {motion.Block}");
            game.Validate();
        }
    }

    public static void Run(Action<bool,string> check)
    {
        var game=District();
        var jp=game.C("JAP");var china=game.C("CHI");
        check(!game.Conference("wanping").Available,"A remote concentration cannot manufacture a local clash");
        game.Raise(jp,"infantry",1,Find("通县")).Theatre=china.Tag;
        string opening=game.Serialize();
        double before=jp.Power;
        Send(game);
        check(!game.Signed("wanping") && game.S.Choices.Any(q=>q.Brief=="wanping" && q.Tag==china.Tag) &&
            jp.Power<before && !jp.Hostile(china.Tag),"The proposal costs political power and awaits China's own answer");
        string awaiting=game.Serialize();
        Reply(game,"wanping",true);
        game.Switch("JAP");game.Advance(77);
        check(game.Signed("wanping") && !jp.Hostile(china.Tag) && !game.Conference("northchina").Available &&
            game.Controller(Find("卢沟桥"))==china && game.Controller(Find("通县")).Tag=="EHB",
            "A respected ceasefire leaves both sides in place without a scheduled war");
        var unanswered=Simulation.Deserialize(awaiting);
        unanswered.Advance(12);
        check(unanswered.S.Notes.Single(n=>n.Key=="wanping").State==NoteStatus.Lapsed &&
            !unanswered.C("JAP").Hostile("CHI"),"A human cabinet's silence cannot authorise escalation");
        var refused=Simulation.Deserialize(awaiting);
        Reply(refused,"wanping",false);
        refused.Switch("JAP");
        var vote=refused.Conference("northchina");
        check(vote.Available && !refused.C("JAP").Hostile("CHI"),"A failed local negotiation needs a second decision. "+vote.Block);
        Require(refused.Propose("northchina"));
        var yes=Simulation.Deserialize(refused.Serialize());
        var depleted=Simulation.Deserialize(refused.Serialize());
        var officers=depleted.C("JAP");
        foreach(var u in officers.Armies.Where(u=>u.Divisions>1).ToArray())Require(depleted.RemoveUnits(officers,u.Id,false));
        var q=depleted.S.Choices.Single(i=>i.Brief=="northchina");
        check(!depleted.Decide(q.Id,"a").Ok && !officers.Hostile("CHI"),
            "Losing the assembly force revokes the option to attack before a cabinet vote");
        Reply(refused,"northchina",false);refused.Advance(35);
        check(!refused.C("JAP").Hostile("CHI") && !refused.Propose("northchina").Ok,
            "Declining an operation cancels the mobilisation without an automatic second vote");
        refused.Advance(159);
        check(refused.Conference("wanping").Available && !refused.C("JAP").Hostile("CHI"),
            "A later local crisis can be negotiated without erasing a vote during its cooling period");
        Reply(yes,"northchina",true);
        check(yes.C("JAP").Hostile("CHI") && yes.C("CHI").Bloc=="",
            "Explicit operational approval opens hostilities and preserves the independent defence decision");
        yes.Switch("CHI");
        Require(yes.Coordinate(yes.C("CHI"),yes.C("JAP")));
        check(yes.C("CHI").Bloc==Simulation.CommonFront,"The existing common-front machinery remains available");
        var auto=Simulation.Deserialize(opening);auto.Switch("");auto.S.GlobalAI=true;
        foreach(var side in auto.Active)side.Auto=side.Tag is "JAP" or "CHI";
        var sponsor=auto.C("JAP");sponsor.Aim="CHI";sponsor.Pressure=.81;
        auto.S.Pressures["JAP/CHI"]=Simulation.Interests.Single(i=>i.Actor=="JAP" && i.Target=="CHI").Cost*.81;
        auto.Advance(18);
        check(auto.Signed("wanping") && !sponsor.Hostile("CHI"),
            "An AI initiative uses the same proposal and negotiated standstill");
        Movement(check,opening);
        game.Validate();refused.Validate();unanswered.Validate();yes.Validate();auto.Validate();
        SinoJapaneseCoastTest.Run(check);
        SinoJapaneseGovernmentTest.Run(check);
        SinoJapaneseAidTest.Run(check);
    }
}
