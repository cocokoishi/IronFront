using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class IntelligenceTest
{
    public static void Run(Action<bool,string> check)
    {
        var s=new Simulation(44,"GER");
        var c=s.Player!;var pol=s.C("POL");var desk=new Desk(s);
        var rough=s.Intelligence(c,pol);
        check(!rough.Shared && rough.Divisions.Low<=pol.Divisions && rough.Divisions.High>=pol.Divisions &&
            rough.Divisions.Low>=rough.Visible && rough.Divisions.Low!=rough.Divisions.High &&
            s.Intelligence(c,c) is {Shared:true,Confidence:1},
            "Non-allied staff reports bound foreign forces while honoring actual local sightings");
        int target=pol.Capital,baseId=c.Capital;
        var trial=s.Serialize();
        check(desk.Run("intel POL").Ok && desk.Run("recon").Ok &&
            !desk.Run("wing create 柏林 40 recon 重庆").Ok && trial==s.Serialize(),
            "Reading the intelligence desk and declining an impossible flight are side-effect free");
        var alliance=s.Consider(c,pol,"ally");
        check(desk.Run("proposals POL").Ok && !alliance.Available && alliance.Cost==70 &&
            !s.Ally(c,pol).Ok && trial==s.Serialize(),
            "Foreign affairs reports share the command checks without spending power");
        var agency=Simulation.Deserialize(trial);
        var official=agency.C("GER");var counterpart=agency.C("POL");
        double before=official.Power;
        var notes=agency.Consider(official,counterpart,"justify");
        check(notes.Available && notes.Days>0 && agency.Justify(official,counterpart).Ok &&
            agency.S.Orders.Single().Due==agency.S.Day+notes.Days && before-official.Power==notes.Cost &&
            !agency.Consider(official,counterpart,"justify").Available,"Prospective costs and due dates match signed orders");
        check(desk.Run("ai off").Ok && desk.Run("ai off").Ok && !s.S.GlobalAI &&
            desk.Run("ai on").Ok && s.S.GlobalAI && desk.Run("ai").Ok && !s.S.GlobalAI,
            "Explicit global AI settings are idempotent and the shorthand still toggles");
        c.AirMission="reserve";
        foreach(var u in c.Armies.Concat(pol.Armies))u.Order="hold";
        int vacancies=s.AvailableRoom(c,baseId);
        check(s.Spawn(pol,"armor",target,4).Ok && desk.Run("wing create 柏林 60 recon 华沙").Ok &&
            s.AvailableRoom(c,baseId)==vacancies-60,"Photo squadrons occupy airfield capacity");
        s.Advance(4);
        check(c.Reports.Count==0 && c.Wings[0].Sorties==0 && s.AirCover(c,target).Power==0,
            "No photo missions over neutral territory and no duplicate combat power");
        s.Declare(c,pol,true);
        var control=Simulation.Deserialize(s.Serialize());
        double health=s.R(target).Damage;
        s.Advance(4);control.Advance(4);
        var photo=c.Reports.Single();
        var column=s.LastSighting(c,target)!;
        check(photo.Day==s.D && photo.At==target && photo.Home==baseId && photo.Target=="POL" && photo.Lost>0 &&
            column.Mobile>=4 && photo.Positions.All(t=>Distance(t.At,photo.At)<=photo.Radius) &&
            c.Wings[0].Losses==photo.Lost && c.Wings[0].Sorties==photo.Aircraft && s.R(target).Damage==health &&
            s.S.Strikes.Any(x=>x.Kind=="recon" && x.Wing==1 && x.From==baseId && x.At==target) &&
            s.Serialize()==control.Serialize(),"A real reconnaissance sortie produces a reproducible dated report and attrition without bombing");
        control.Advance(4);
        var sortie=control.Player!;
        check(sortie.Reports.Count==2 && sortie.Reports[1].Day==12 &&
            Math.Abs(sortie.Reports.Sum(r=>r.Aircraft)-sortie.Wings[0].Sorties)<.00001 &&
            Math.Abs(sortie.Reports.Sum(r=>r.Lost)-sortie.Wings[0].Losses)<.00001,
            "A shared air and naval cycle never launches or charges a second survey at day twelve");
        int seen=column.Divisions;
        s.RemoveUnits(pol,0,false);
        check(s.LastSighting(c,target)!.Divisions==seen && desk.Run("recon GER").Message.Contains("华沙") &&
            s.Intelligence(c,pol).Photos==1 && s.S.Journal.Any(n=>n.Topic=="photo"),
            "A dated report does not follow subsequent troop movements");
        s.TaskWing(c,1,"reserve");
        var copy=Simulation.Deserialize(s.Serialize());
        s.Advance(14);
        check(c.Reports.Count==1 && s.LastSighting(c,target)!=null,"The most recent picture remains available for fourteen days");
        s.Advance(1);copy.Advance(15);
        check(c.Reports.Count==0 && s.LastSighting(c,target)==null && s.Serialize()==copy.Serialize(),
            "An unrefreshed report expires on schedule across save and load");
        s.Validate();
    }
}
