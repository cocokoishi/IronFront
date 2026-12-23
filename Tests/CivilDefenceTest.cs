using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class CivilDefenceTest
{
    public static void Run(Action<bool,string> check)
    {
        var game=new Simulation(1936,"CHI");
        var c=game.Player!;var foe=game.C("JAP");
        var gov=new Desk(game);
        var origin=c.Capital;
        int target=Find("重庆");
        check(!game.Evacuate(c).Ok,"Government transfers require a war");
        game.Declare(foe,c,true);
        check(!game.Evacuate(c,target).Ok && gov.Run("coordinate JAP").Ok &&
            game.RefugeSites(c).Any(s=>s.At==target && s.Host=="SIC" && s.Workshop!=target),
            "No foreign seat without an accessible allied host and a domestic workshop");
        double pp=c.Power;
        var path=game.RefugeSites(c).First(p=>p.At==target);
        var save=game.Serialize();
        check(!game.Evacuate(c,foe.Capital).Ok && game.Serialize()==save && gov.Run("evacuate 重庆").Ok &&
            c.Power==pp-20 && c.Column!.At==origin && c.GovernmentAt==origin && c.WartimeSeat==0 && c.Column.Civil>0,
            "A bad destination is atomic, a real transfer costs power and starts at the original seat");
        game.S.GlobalAI=false;
        int workshop=c.Column!.Workshop;
        double arms=c.Column.Arms,civil=c.Column.Civil;
        check(arms>0 && game.R(origin).MovedArms==-arms && game.R(origin).MovedCivil==-civil &&
            !game.Evacuate(c,target).Ok,"Evacuated productive capacity leaves the departure city only once");
        game.Advance(9);
        check(c.Column!=null && c.GovernmentAt==c.Column.At,"An administration in transit reports the current convoy position");
        var resume=Simulation.Deserialize(game.Serialize());
        var stop=Simulation.Deserialize(game.Serialize());
        var blocked=stop.Player!;
        var next=blocked.Column!.Route[0];
        stop.Reassign(stop.C("JAP"),[next],false);
        int position=blocked.Column.At;
        stop.Advance(12);
        check(blocked.Column!=null && blocked.Column.At!=next && (position!=blocked.Column.At ||
            blocked.Column.Stranded>=0 || !blocked.Column.Route.Contains(next)),
            "A blocked leg triggers rerouting or a halt, never movement through the attacker");
        var captured=Simulation.Deserialize(game.Serialize());
        var interrupted=captured.Player!;
        captured.Reassign(captured.C("JAP"),[interrupted.Column!.At],false);
        captured.Advance(1);
        check(interrupted.Column==null && interrupted.WartimeSeat==0 && captured.R(workshop).MovedArms==0,
            "Capture of a convoy stops the transfer and does not duplicate its cargo");
        game.Advance(path.Days-10);resume.Advance(path.Days-10);
        check(c.Column!=null && c.GovernmentAt!=target,"The new seat does not take effect early");
        game.Advance(1);resume.Advance(1);
        check(game.Serialize()==resume.Serialize() && c.Column==null && c.GovernmentAt==target &&
            c.Capital==origin && game.R(target).Owner=="SIC" && game.Controller(target).Tag=="SIC" &&
            game.R(workshop).MovedArms==arms && game.R(workshop).MovedCivil==civil,
            "A deterministic convoy restores exact capacity at home without annexing its host");
        check(game.Peace(c,foe,true).Ok && c.AtWar && c.WartimeSeat==target,
            "A bilateral truce with the initial invader does not end other ongoing wars");
        foreach(string tag in c.Rivals.ToArray())game.Peace(c,game.C(tag),true);
        check(c.WartimeSeat==0 && c.GovernmentAt==origin &&
            game.R(workshop).MovedArms==arms,"Peace ends temporary administration while preserving relocated factories");
        game.Validate();
        var optout=new Simulation(1936,"SIC");
        var china=optout.C("CHI");
        optout.Declare(optout.C("JAP"),china,true);
        optout.Coordinate(optout.Player!,optout.C("JAP"));
        check(!optout.RefugeSites(china).Any(site=>site.Host=="SIC"),
            "AI administrations cannot appropriate cities of a human-controlled partner");
    }
}
