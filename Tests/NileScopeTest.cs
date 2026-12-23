using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class NileScopeTest
{
    private static void Require(Result result)
    {
        if(!result.Ok)throw new InvalidOperationException(result.Message);
    }

    public static void Run(Action<bool,string> check)
    {
        // Two adjoining sections of a single frontier. One section has a
        // movement pass, the other a separate clause naming the invader.
        var g=new Simulation(246,"USA");g.S.GlobalAI=false;
        var host=g.C("EGY");var guest=g.C("USA");var invader=g.C("ITA");
        Require(g.Declare(invader,host,true));Require(g.Declare(invader,guest,true));
        const int north=12753,south=13080,northApproach=12690,southApproach=13079;
        var transit=new Relation{A=guest.Tag,B=host.Tag,Kind="base",Start=g.D,Stations=[1176]};
        var combat=new Relation{A=guest.Tag,B=host.Tag,Kind="base",Goods=invader.Tag,Start=g.D,Stations=[1172]};
        g.S.Agreements.Add(transit);g.S.Agreements.Add(combat);
        check(g.Friendly(guest,south) && g.LaunchRight(guest,host,invader,north) &&
            !g.LaunchRight(guest,host,invader,south) && !g.LaunchRight(guest,host,invader,Map.Length) &&
            !g.LaunchRight(guest,host,invader,-1) && !g.LaunchRight(guest,host,g.C("ETH"),north),
            "A named local mandate cannot be combined with a different district's passage right");
        var visitor=guest.Armies.First();var attacker=invader.Armies.First();
        Require(g.MoveNow(guest,visitor,north));Require(g.MoveNow(invader,attacker,northApproach));
        Require(g.Estimate(invader,[attacker.Id],north,out var defence));
        check(defence!=null && defence.Garrison.Divisions+defence.Garrison.Reserve==visitor.Divisions &&
            g.Direct(guest,visitor.Id,"support",northApproach).Ok,
            "The visiting column can defend and support a fight in the authorised district");
        Require(g.MoveNow(guest,visitor,south));Require(g.MoveNow(invader,attacker,southApproach));
        Require(g.Estimate(invader,[attacker.Id],south,out var outside));
        check(outside?.Garrison.Divisions==0 && !g.Direct(guest,visitor.Id,"support",southApproach).Ok &&
            !g.Estimate(guest,[visitor.Id],southApproach,out _).Ok,
            "A transit column across the district boundary supplies neither fire nor defenders");
        var replay=Simulation.Deserialize(g.Serialize());
        check(replay.LaunchRight(replay.C("USA"),replay.C("EGY"),replay.C("ITA"),north) &&
            !replay.LaunchRight(replay.C("USA"),replay.C("EGY"),replay.C("ITA"),south),
            "Opponent and district restrictions round trip together");
        combat.Stations=[1170];
        check(g.LaunchRight(guest,host,invader) && g.StudyCampaign(guest,invader).Staging==0,
            "An inland concession cannot turn the host's distant frontier into a foreign launch point");
        combat.Stations=[];
        check(g.LaunchRight(guest,host,invader,south) && g.Direct(guest,visitor.Id,"support",southApproach).Ok,
            "Legacy unrestricted military agreements still work across the host country");
        g.Validate();
    }
}
