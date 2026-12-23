using IronFront.Core;

internal static class ProgramsTest
{
    public static void Run(Action<bool,string> check)
    {
        var s=new Simulation(1936,"GER");
        var c=s.Player!;
        s.S.GlobalAI=false;
        var desk=new Desk(s);
        var before=s.Serialize();
        var preview=s.Schedule(c,false,"jets");
        check(desk.Run("roadmap research preview jets").Ok && before==s.Serialize() &&
            preview.Count==4 && preview.Count(p=>p.Start==0)==2 &&
            preview.Single(p=>p.Id=="jets").Start==preview.Where(p=>p.Id!="jets").Max(p=>p.Finish),
            "A research preview respects independent work, existing discoveries and shared requirements");
        check(!desk.Run("roadmap focus add jets").Ok && before==s.Serialize() &&
            desk.Run("roadmap research add jets").Ok && c.Studies.Count==2 &&
            c.Studies.Any(t=>t.Id=="fighter") && c.Studies.Any(t=>t.Id=="computing"),
            "Cross-library orders fail atomically and distinct available prerequisites start together");
        s.Advance(17);
        double progress=c.Studies[0].Progress;
        check(desk.Run("roadmap research add closeair").Ok && desk.Run("roadmap research first closeair").Ok &&
            !desk.Run("roadmap research add jets").Ok && c.ResearchTargets[0]=="closeair" &&
            c.Studies[0].Progress==progress && s.Schedule(c,false).Count(t=>t.Id=="fighter")==1,
            "A full laboratory queue can be reprioritized without duplicate research or lost progress");
        var saved=s.Serialize();
        var fork=Simulation.Deserialize(saved);
        var canceled=new Desk(fork);
        check(canceled.Run("cancel research fighter").Ok && fork.Player!.ResearchTargets.Count==0 &&
            fork.Player.Studies.Single().Id=="computing","Cancelling an active prerequisite drops dependent goals and preserves other work");
        var removed=Simulation.Deserialize(saved);
        check(new Desk(removed).Run("roadmap research remove closeair").Ok &&
            removed.Player!.ResearchTargets.SequenceEqual(["jets"]) && removed.Player.Studies.Count==2,
            "Removing a future goal leaves current research untouched");
        c.Power=0;
        check(desk.Run("roadmap focus add mobilize").Ok && c.Focus=="" &&
            s.Schedule(c,true).Select(p=>p.Id).SequenceEqual(["works","electrify","heavy","arsenal","standard","mobilize"]),
            "Underfunded programmes can be planned with all prerequisites, with no premature spending");
        c.Power=55;s.Advance(1);
        check(c.Focus=="works" && c.Power is >=45 and <47,"Political power is charged once when work starts");
        var resume=Simulation.Deserialize(s.Serialize());
        resume.S.InstantBuild=s.S.InstantBuild=true;
        s.Advance(12);resume.Advance(12);
        check(s.Serialize()==resume.Serialize() && c.Has("closeair") && c.Has("jets") && c.ResearchTargets.Count==0 &&
            c.Policies.Take(5).SequenceEqual(["works","electrify","heavy","arsenal","standard"]),
            "Queued research and policy survive a save, start automatically and complete in dependency order");
        c.Power=50;
        s.Advance(3);
        check(c.Has("mobilize") && c.NationalTargets.Count==0 && c.ArmsBonus==8,
            "Queued policies apply industrial rewards exactly once and retire completed targets");
        s.Validate();
    }
}
