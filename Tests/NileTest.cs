using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class NileTest
{
    private const int PortSaid=1174,Suez=1173;
    private static void Require(Result r)
    {
        if(!r.Ok)throw new InvalidOperationException(r.Message);
    }

    private static void Vote(Simulation g,string key,bool agree=true)
    {
        var topic=Simulation.Negotiations[key];
        g.Switch(topic.From);
        Require(g.Propose(key));
        if(!topic.Internal){g.Switch(topic.To);g.Advance(1);}
        var item=g.S.Choices.Single(x=>x.Brief==key);
        Require(g.Decide(item.Id,agree?"a":"b"));
    }

    private static Relation Treaty(Simulation g)=>g.S.Agreements.Single(r=>r.Kind=="base" &&
        r.A=="ENG" && r.B=="EGY" && r.Stations.Contains(Suez));

    private static int[] Course(Simulation g,string tag)=>g.SeaRoute(g.C(tag),
        Oceans.Zone("AEG")!.Id,Oceans.Zone("RED")!.Id);

    public static void Run(Action<bool,string> check)
    {
        NileScopeTest.Run(check);
        var g=new Simulation(414,"ENG");
        g.S.GlobalAI=false;
        var britain=g.C("ENG");var egypt=g.C("EGY");var italy=g.C("ITA");
        var declined=Simulation.Deserialize(g.Serialize());
        Vote(declined,"sueztreaty",false);
        Require(declined.Declare(declined.C("ITA"),declined.C("ENG"),true));
        declined.Advance(15);
        check(!declined.Friendly(declined.C("ENG"),Suez) && Course(declined,"ITA").Length==2 &&
            !declined.C("EGY").AtWar,"A refusal keeps the British out, even when the guarantor is under attack");

        int prior=britain.Divisions;
        Vote(g,"sueztreaty");
        check(britain.Divisions==prior && !britain.Armies.Any(u=>Map[u.At].Tag=="EGY") &&
            g.Controller(Suez)==egypt && !g.Allies(egypt,britain) && !g.LaunchRight(britain,egypt,italy),
            "The canal treaty transfers neither sovereignty, divisions nor permission to attack");
        check(g.HasStation(britain,egypt,Suez) && g.Friendly(britain,PortSaid) &&
            !g.Friendly(britain,1170) && !g.Friendly(britain,egypt.Capital) && !g.Friendly(britain,1172) &&
            !g.Friendly(egypt,48),"The peacetime concession is limited to the two canal districts");
        var guard=britain.Armies.Single(a=>a.At==48);
        Require(g.Direct(britain,guard.Id,"move",PortSaid));
        g.Advance(12,_=>guard.Afloat);
        check(guard.Convoy is {Hulls:>0,PaidFuel:>0} && guard.At==48 && guard.To==PortSaid,
            "An existing British unit pays for its sea movement before assuming duty");
        var diverted=Simulation.Deserialize(g.Serialize());
        var away=diverted.C("ENG").Armies.Single(u=>u.Id==guard.Id);
        diverted.Cancel(Treaty(diverted));diverted.Advance(1);
        check(away.Convoy is {Diverted:>0} && away.To!=PortSaid && !diverted.Friendly(diverted.C("ENG"),PortSaid),
            "Revocation while at sea sends the convoy to an authorised port");
        Require(g.Declare(italy,britain,true));
        check(!egypt.AtWar && Course(g,"ITA").Length==2,
            "Neither a contingent still at sea nor an unstaffed grant can close Suez");
        g.Advance(20,_=>!guard.Afloat);
        check(guard.At==PortSaid && !guard.Afloat && Course(g,"ITA").Length==0 &&
            Course(g,"USA").Length==2 && Course(g,"ENG").Length==2 && !egypt.AtWar,
            "Only belligerent traffic is denied after a physical arrival, without automatic Egyptian entry");
        var copy=Simulation.Deserialize(g.Serialize());
        check(Course(copy,"ITA").Length==0 && copy.Serialize()==g.Serialize(),
            "Canal access follows the saved treaty, guard and political relations");
        g.Cancel(Treaty(g));
        check(Course(g,"ITA").Length==2 && !g.Friendly(britain,PortSaid),
            "Revoking the base reopens the passage immediately despite a past signature");
        var coast=new Simulation(712);coast.S.GlobalAI=false;
        Require(coast.Declare(coast.C("ITA"),coast.C("DEN"),true));
        double near=coast.SailingKm(coast.C("ITA"),475,478);
        Require(coast.Reassign(coast.C("DEN"),[PortSaid],false));
        check(Course(coast,"ITA").Length>5 && coast.SailingKm(coast.C("ITA"),475,478)>near+6000 &&
            Course(coast,"USA").Length==2,"Hostile control of the northern entrance reroutes traffic around the Cape");
        Require(coast.Reassign(coast.C("EGY"),[PortSaid],false));
        Require(coast.Reassign(coast.C("DEN"),[Suez],false));
        check(Course(coast,"ITA").Length>5,"Hostile control of the southern entrance alone also blocks passage");
        g.Validate();declined.Validate();diverted.Validate();copy.Validate();coast.Validate();
    }
}
