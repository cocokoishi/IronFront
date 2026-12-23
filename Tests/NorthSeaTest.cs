using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class NorthSeaTest
{
    private static void Require(Result action){if(!action.Ok)throw new Exception(action.Message);}
    private static void Vote(Simulation g,string key,bool yes)
    {
        var terms=Simulation.Negotiations[key];
        g.Switch(terms.From);Require(g.Propose(key));
        if(!terms.Internal){g.Switch(terms.To);g.Advance(1);}
        var item=g.S.Choices.Single(x=>x.Brief==key);
        Require(g.Decide(item.Id,yes?"a":"b"));
    }
    public static void Run(Action<bool,string> check)
    {
        var g=new Simulation(1936,"ENG");g.S.GlobalAI=false;
        var london=g.C("ENG");var berlin=g.C("GER");var den=g.C("DEN");
        foreach(var side in new[]{london,berlin})
        {
            side.Power=500;side.SeaAccess=.85;side.Readiness=.81;side.Fuel=1800;
        }
        check(!g.Conference("northpatrol").Available && !g.Conference("belts").Available &&
            !g.Conference("norway").Available,"The ore route and Danish straits are not a permanent invitation to attack");
        Require(g.Declare(berlin,london,true));
        check(!g.Conference("belts").Available,"War in the west alone does not trigger a Danish ultimatum");
        var manual=Simulation.Deserialize(g.Serialize());
        Vote(g,"northpatrol",true);
        double quota=g.NorthernOreShare();
        check(london.SeaMission=="raid" && london.Patrol==Oceans.Harbor[1072] &&
            quota is >.45 and <.99 && Math.Abs(london.Fuel-1760)<.0001,
            "A patrol diverts real ships and fuel and leaves Sweden an alternative Baltic route");
        var sweden=g.C("SWE");sweden.Steel=1000;berlin.Bank=5000;
        Require(g.Buy(berlin,sweden,"steel",4));
        var trade=g.S.Agreements.Single(x=>x.A=="GER" && x.B=="SWE" && x.Goods=="steel");
        check(g.QuoteFreight(trade) is {Constraint:"北方矿运受阻",At:1072} q && Math.Abs(q.Loaded-4*quota)<.001,
            "The supply ceiling appears on the actual iron consignment at Narvik");
        Require(manual.SetNavalTask(manual.C("ENG"),"raid",0,Oceans.Harbor[1072]));
        check(manual.Conference("belts").Available && !manual.Conference("northpatrol").Available,
            "An equivalent player patrol can cause a crisis and is never charged twice");
        Require(manual.SetNavalTask(manual.C("ENG"),"escort",0));
        check(!manual.Conference("belts").Available && manual.NorthernOreShare()==1,
            "Redirecting a manual patrol removes the cause of the crisis");
        var decline=Simulation.Deserialize(g.Serialize());
        Vote(decline,"belts",false);
        check(!decline.C("DEN").AtWar && !decline.HasStation(decline.C("GER"),decline.C("DEN")) &&
            !decline.Conference("norway").Available,"Denmark can refuse without a scripted declaration or a free passage");
        Vote(g,"belts",true);
        check(g.HasStation(berlin,den) && g.LaunchRight(berlin,den,g.C("NOR")) &&
            !g.LaunchRight(berlin,den,g.C("SWE")) && !g.HasStation(den,berlin),
            "Permission in the straits is one-way and restricted to the Norwegian operation");
        g.Advance(7);
        check(g.Controller(1057)==den && !g.Conference("northatlantic").Available &&
            trade.Freight is {At:1072} && trade.Delivered>0,"No mainland handover without soldiers in Copenhagen");
        g.Validate();g.ValidateNewsroom();
        Vote(g,"norway",false);
        check(!berlin.Hostile("NOR") && !g.HasStation(berlin,g.C("NOR")),
            "Rejecting the port demand does not deliver Norwegian ports or start a war");
        var unit=berlin.Armies.First(u=>!u.Afloat && !u.Withdrawing(g.D));
        Require(g.MoveNow(berlin,unit,1057));
        var replay=Simulation.Deserialize(g.Serialize());g.Advance(7);replay.Advance(7);
        check(g.Controller(1057)==berlin && g.R(1057).Owner=="DEN" && g.Controller(1059)==den &&
            g.Controller(1062)==den && g.Controller(1060)==den && g.Controller(1064)==den &&
            den.Active && den.Capital==1059 && !g.HasStation(berlin,den) && g.Serialize()==replay.Serialize(),
            "Arrival in Copenhagen occupies the mainland only and replays with the overseas administration intact");
        Vote(g,"northatlantic",true);
        check(g.HasStation(london,den) && !g.LaunchRight(london,den,berlin) && g.Controller(1059)==den,
            "Britain can negotiate Atlantic access without receiving sovereignty");
        g.Validate();g.ValidateNewsroom();
    }
}
