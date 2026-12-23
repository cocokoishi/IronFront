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
        var preview=s.Schedule(c,"jets");
        check(desk.Run("roadmap research preview jets").Ok && before==s.Serialize() &&
            preview.Count==4 && preview.Count(p=>p.Start==0)==2 &&
            preview.Single(p=>p.Id=="jets").Start==preview.Where(p=>p.Id!="jets").Max(p=>p.Finish),
            "A research preview respects independent work, existing discoveries and shared requirements");
        check(!desk.Run("roadmap focus add jets").Ok && before==s.Serialize() &&
            desk.Run("roadmap research add jets").Ok && c.Studies.Count==2 &&
            c.Studies.Any(t=>t.Id=="fighter") && c.Studies.Any(t=>t.Id=="computing"),
            "Retired plans fail atomically and distinct available research starts together");
        s.Advance(17);
        double progress=c.Studies[0].Progress;
        check(desk.Run("roadmap research add closeair").Ok && desk.Run("roadmap research first closeair").Ok &&
            !desk.Run("roadmap research add jets").Ok && c.ResearchTargets[0]=="closeair" &&
            c.Studies[0].Progress==progress && s.Schedule(c).Count(t=>t.Id=="fighter")==1,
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
        c.Power=55;
        double arms=c.ArmsBase,civil=c.IndustryBase;
        var beforeCouncil=s.Serialize();
        var notes=s.Council(c);
        check(desk.Run("cabinet").Ok && s.Serialize()==beforeCouncil && notes.Any(n=>n.Key=="works") &&
            notes.Where(n=>n.Command!="").All(n=>new Desk(Simulation.Deserialize(beforeCouncil)).Run(n.Command).Ok),
            "Cabinet diagnosis neither spends resources nor consumes RNG and recommendations are real orders");
        check(!desk.Run("roadmap focus add mobilize").Ok && !desk.Run("focus.autocomplete on").Ok &&
            !desk.Run("rununtil focus 2").Ok && s.Serialize()==beforeCouncil,
            "Removed policy commands cannot start a shadow queue or advance time");
        var resume=Simulation.Deserialize(beforeCouncil);
        resume.S.InstantBuild=s.S.InstantBuild=true;
        s.Advance(12);resume.Advance(12);
        check(s.Serialize()==resume.Serialize() && c.Has("closeair") && c.Has("jets") && c.ResearchTargets.Count==0 &&
            c.Power>55 && c.CivBonus==0 && c.ArmsBonus==0 && c.ArmsBase==arms && c.IndustryBase==civil,
            "Labs resume and complete the technology order without political points or free industry");
        var legacy=System.Text.Json.Nodes.JsonNode.Parse(beforeCouncil)!;
        var old=legacy["countries"]!["GER"]!;
        old["focus"]="heavy";old["focusProgress"]=137;
        old["nationalTargets"]=new System.Text.Json.Nodes.JsonArray("mobilize");
        old["policies"]=new System.Text.Json.Nodes.JsonArray("works","electrify");
        old["civBonus"]=5;
        var migrated=Simulation.Deserialize(legacy.ToJsonString());
        var clean=migrated.Serialize();
        check(migrated.Player!.Power==65 && migrated.Player.CivBonus==5 && !migrated.Player.Has("heavy") &&
            !clean.Contains("\"focus\":") && !clean.Contains("nationalTargets") && !clean.Contains("policies") &&
            Simulation.Deserialize(clean).Serialize()==clean,"Old campaigns retain paid assets and receive one refund for an unfinished order");
        migrated.Advance(5);
        check(migrated.Player.ArmsBonus==0 && migrated.Player.CivBonus==5,
            "Old progress cannot finish a retired plan after a reload");
        var changing=new Simulation(382,"GER");
        changing.S.GlobalAI=false;
        var home=changing.Player!;
        home.Fuel=0;home.Consumption=Simulation.Extraction(home,"oil")+4;
        var shortage=changing.Council(home).Single(n=>n.Key=="oil");
        check(shortage.Command.StartsWith("trade ") && new Desk(changing).Run(shortage.Command).Ok &&
            changing.Council(home).All(n=>n.Key!="oil") && home.TradeSlots>0,
            "A fuel shortage produces an executable purchase and no duplicate order before first delivery");
        var building=changing.Council(home).Single(n=>n.Key=="works");
        check(new Desk(changing).Run(building.Command).Ok && home.Building.Single().At==building.Place &&
            changing.Council(home).All(n=>n.Key!="works") && home.CivBonus==0,
            "An idle builder recommendation goes through ordinary construction and disappears once accepted");
        s.Validate();
    }
}
