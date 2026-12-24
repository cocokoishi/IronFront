using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class MethodTest
{
    public static void Run(Action<bool,string> check)
    {
        var game=Simulation.Practice("assault",493);
        game.S.GlobalAI=false;
        var own=game.Player!;var other=game.C("EHB");var drill=game.S.Exercise!;
        own.Technologies.Add("artillery");
        var desk=new Desk(game);
        ExerciseTest.Act(desk,drill);
        game.Advance(1);
        var b=game.S.Battles.Single(e=>e.To==drill.Goal);
        var baseline=game.Serialize();
        check(game.Tactics(own,b).Length==4 && game.Tactics(other,b).Length==4 &&
            desk.Run("tactics").Ok && desk.Run("tactics 通县").Ok && baseline==game.Serialize(),
            "Inspecting all eight tactical choices never spends resources or advances the world");
        check(!game.OrderTactic(other,b,"probe").Ok && !game.OrderTactic(own,b,"invented").Ok &&
            baseline==game.Serialize(),"A method from the wrong side or an unknown code has no side effects");
        var fresh=Simulation.Deserialize(baseline);
        fresh.Player!.CommandPower=0;
        check(!fresh.OrderTactic(fresh.Player,fresh.S.Battles.Single(),"flank").Ok,
            "A coordinated flanking order requires available command power");
        fresh.Player.CommandPower=60;
        foreach(var u in fresh.Player.Armies)u.Stocks=0;
        check(!fresh.OrderTactic(fresh.Player,fresh.S.Battles.Single(),"barrage").Ok,
            "An empty carriage cannot pay for an artillery order");
        double power=own.CommandPower;
        double Carry()=>own.Armies.Sum(a=>a.Stocks*a.Divisions*a.Demand);
        double before=Carry(),reserve=own.Armies.Single(a=>a.Id==drill.Reserve).Stocks;
        check(desk.Run("tactic 通县 barrage").Ok && b.Instructions.Count==1 &&
            b.Assault.Tactic=="" && b.CurrentOrder(own.Tag,game.D)?.Code=="barrage" &&
            own.CommandPower==power-5 && Math.Abs(before-Carry()-b.Instructions[0].Cargo)<.00001 &&
            own.Armies.Single(a=>a.Id==drill.Reserve).Stocks==reserve,
            "A confirmed order charges deployed participants once before the next hourly exchange");
        var one=game.Serialize();
        check(!desk.Run("tactic 通县 flank").Ok && one==game.Serialize(),
            "Locked orders cannot be overwritten to stack bonuses");
        var immediate=Simulation.Deserialize(one);
        immediate.AdvanceHours(1);
        var atHour=immediate.S.Battles.Single(e=>e.Id==b.Id);
        check(atHour.Assault.Tactic=="barrage" && atHour.Pending is {Hours:1} && immediate.Hour==1 &&
            atHour.Direction(own.Tag,immediate.D,immediate.Hour)?.Code=="barrage" &&
            b.Instructions[0].StartsAt==game.TotalHours+1 && b.Instructions[0].EndsAt==
                game.TotalHours+Simulation.FieldMethods["barrage"].Days*24,
            "An order on the clock takes effect exactly one hour later for its stated duration");
        var undeflected=Simulation.Deserialize(one);
        check(game.OrderTactic(other,b,"elastic").Ok,"The defending commander can answer by trading space");
        var resume=Simulation.Deserialize(game.Serialize());
        game.Advance(1);resume.Advance(1);undeflected.Advance(1);
        var alone=undeflected.S.Battles.Concat(undeflected.S.BattleReports).Single(e=>e.To==drill.Goal);
        check(b.Assault.Tactic=="barrage" && b.Garrison.Tactic=="elastic" &&
            b.Assault.Countered && alone.Assault.TacticalFire>b.Assault.TacticalFire &&
            b.Garrison.Risk<alone.Garrison.Risk && b.LossB<alone.LossB,
            "An elastic defense counters concentrated shelling and reduces casualties under the same weather");
        check(game.Serialize()==resume.Serialize(),"Pending orders and local stocks replay identically after a save");
        var screen=Simulation.Deserialize(baseline);
        var contact=screen.S.Battles.Single();
        check(screen.OrderTactic(screen.Player!,contact,"flank").Ok &&
            screen.OrderTactic(screen.C("EHB"),contact,"screen").Ok,"A second origin enables the flanking and screening choices");
        screen.Advance(1);
        check(contact.Assault.Countered && contact.Assault.Tempo<1 && contact.Garrison.Tactic=="screen",
            "A screened flank loses the expected movement advantage");
        var isolated=Simulation.Practice("assault",493);
        isolated.S.GlobalAI=false;
        var d=isolated.S.Exercise!;var faction=isolated.Player!;
        isolated.Direct(faction,d.Lead,"attack",d.Goal);isolated.Advance(1);
        check(!isolated.OrderTactic(faction,isolated.S.Battles.Single(),"flank").Ok,
            "A single approach cannot claim a second attack axis");
        game.Advance(18);
        int midnights=b.Finish-(b.BeganAt+23)/24+1;
        check(b.DailyLog.Count(d=>d.Hour==0)==midnights && b.DailyLog[0].Day==(b.BeganAt+23)/24 &&
            b.DailyLog[1].AttackOrder=="barrage" && b.DailyLog.All(d=>d.Hour==0 || d.Day==b.Finish && d.Hour==b.FinishHour) &&
            b.DailyLog.Count(d=>d.Hour!=0)<=1 &&
            Math.Abs(b.DailyLog.Sum(d=>d.LostA)-b.LossA)<.001 &&
            Math.Abs(b.DailyLog.Sum(d=>d.LostB)-b.LossB)<.001 &&
            desk.Run("combatdays 通县").Ok && !desk.Run("combatdays 通县 2").Ok,
            "Day-by-day reports reconcile casualties and record the actual date of each maneuver");
        check(b.Finish>=b.Begin && b.Instructions.Count>=2 &&
            !game.OrderTactic(own,b,"probe").Ok,"A completed battle retains its command history and rejects new instructions");
    }
}
