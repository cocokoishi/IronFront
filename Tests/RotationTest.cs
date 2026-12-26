using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class RotationTest
{
    private static Simulation Start(bool two=false)
    {
        var game=Simulation.Practice("assault",146);
        game.S.GlobalAI=false;
        var d=game.S.Exercise!;var own=game.Player!;
        own.Armies.Single(u=>u.Id==d.Lead).Divisions=8;
        own.Armies.Single(u=>u.Id==d.Support).Divisions=6;
        game.C(d.Enemy).Armies[0].Divisions=4;
        game.Direct(own,d.Lead,"attack",d.Goal);
        if(two)game.Direct(own,d.Support,"support",d.Goal);
        return game;
    }
    public static void Run(Action<bool,string> check)
    {
        AssaultReliefTest.Run(check);
        var game=Start();var desk=new Desk(game);
        var d=game.S.Exercise!;var own=game.Player!;
        var lead=own.Armies.Single(u=>u.Id==d.Lead);
        var original=game.Serialize();
        check(game.Estimate(own,[d.Lead],d.Goal,out var guess).Ok && guess!.Troops[0].Line.Length==8 &&
              game.Serialize()==original,"A predicted line of battle never deploys actual divisions or spends readiness");
        game.Advance(1);
        var e=game.S.Battles.Single(u=>u.To==d.Goal);
        var t=e.Troops.Single(u=>u.Unit==d.Lead);
        check(t.Fresh(game.D)>0 && t.Line.Any(p=>p.OnLine && p.LastLoss>0 && p.LastShock>0) &&
            t.Line.Where(p=>!p.OnLine).All(p=>p.Loss==0 && p.Days==0 && p.Org>t.Org) &&
            t.Line.Count(p=>p.OnLine)*lead.Width==e.Assault.Width,
            "An over-width corps has distinct reserve divisions that have taken neither casualties nor shock");
        var state=game.Serialize();var control=Simulation.Deserialize(state);
        int first=Array.FindIndex(t.Line,part=>part.OnLine);
        int relief=Array.FindIndex(t.Line,part=>!part.OnLine);
        double incurred=t.Line[first].Loss;
        check(desk.Run("lineup 通县").Message.Contains("第 8 师") && !desk.Run($"rotation {d.Lead} swap {relief+1}").Ok &&
            !game.DeployLine(game.C(d.Enemy),d.Lead,"priority").Ok && !game.DeployLine(own,d.Reserve,"auto").Ok &&
            !game.DeployLine(own,d.Lead,"unknown").Ok && state==game.Serialize(),
            "Reports, unavailable replacements and orders to another country leave state unchanged");
        check(desk.Run($"rotation {d.Lead} swap {first+1}").Ok && t.Swap==first+1 && t.Line[first].OnLine &&
            !desk.Run($"rotation {d.Lead} swap").Ok,"Only one relief can be scheduled before the next exchange");
        var resumed=Simulation.Deserialize(game.Serialize());
        game.Advance(1);resumed.Advance(1);control.Advance(1);
        var c=control.S.Battles.Single(b=>b.Id==e.Id);
        check(!t.Line[first].OnLine && t.Line[first].Loss==incurred && t.Line[first].LastLoss==0 &&
            t.Line[first].ReadyOn>game.D && t.Line[relief].OnLine && t.Line[relief].Days==1 &&
            t.Line[relief].Loss>0 && t.Reliefs==1 && t.Swap==0 &&
            e.Assault.Org>c.Assault.Org && e.Attack>c.Attack,
            "A real swap preserves yesterday's loss, rests the old division and sends a fresher line into combat");
        check(game.Serialize()==resumed.Serialize() && Math.Abs(t.Line.Sum(p=>p.Loss)-t.Loss)<.001 &&
            Math.Abs(t.Line.Average(p=>p.Org)-lead.Org)<1e-7 &&
            Math.Abs(t.Line.Average(p=>p.Strength)-lead.Strength)<1e-7,
            "Daily damage and morale reconcile with corps means and survive a pending relief in a save");
        Console.WriteLine($"Relief day 2: line cohesion {c.Assault.Org:P2} → {e.Assault.Org:P2}, pressure {c.Attack:0.000} → {e.Attack:0.000}");
        game.Validate();
        var both=Start(true);both.Advance(1);
        var battle=both.S.Battles.Single(b=>b.To==d.Goal);
        var flank=battle.Troops.Single(p=>p.Role=="support");
        int count=flank.Committed;
        check(count>0 && both.DeployLine(both.Player!,flank.Unit,"reserve").Ok,"A supporting corps may be assigned to the second echelon");
        both.Advance(1);
        check(flank.Committed<count && battle.Assault.Width<=battle.Width &&
            battle.Assault.Divisions+battle.Assault.Reserve==14,
            "Second echelon frees places for the lead corps without duplicating men or bypassing combat width");
        // Newly arrived support must form up unless its staff can signal
        // an immediate commitment. Only the original assault may fire.
        var slow=Start();var fast=Start();
        foreach(var sim in new[]{slow,fast})
        {
            var p=sim.Player!;
            p.Armies[0].Divisions=2;
            p.Armies[1].Leader=0;
            p.Technologies.Remove("radio");
            if(sim==fast)
            {
                p.Technologies.Add("radio");
                p.Armies[1].Design=new DivisionDesign("signal","通信步兵",9,0,0,0,0,DivisionDesign.Signals);
            }
            sim.Advance(1);
            sim.Direct(p,d.Support,"support",d.Goal);
            sim.Advance(1);
        }
        var delayed=slow.Encounter(d.Support)!.Troops.First(u=>u.Unit==d.Support);
        var rapid=fast.Encounter(d.Support)!.Troops.First(u=>u.Unit==d.Support);
        check(delayed.Committed==0 && delayed.Loss==0 && delayed.Line.All(p=>p.ReadyAt>slow.TotalHours) &&
            rapid.Committed>0 && rapid.Loss>0,"Radios and a signals company bring late reinforcements into a live contact earlier");
        int due=delayed.Line.Min(p=>p.ReadyAt);
        slow.AdvanceHours(due-slow.TotalHours-1);
        check(delayed.Committed==0 && due%24!=0 && delayed.Line.All(p=>p.Hours==0),
            "Waiting reserves take neither fire nor frontage before their exact assembly hour");
        var arrival=Simulation.Deserialize(slow.Serialize());
        slow.AdvanceHours(1);arrival.AdvanceHours(1);
        check(delayed.Committed>0 && delayed.Line.Any(p=>p.Hours==1 && p.Loss>0) && slow.Serialize()==arrival.Serialize(),
            "Reinforcements enter open frontage mid-day and spend exactly one hour of fire on arrival");
        slow.Validate();
        both.Advance(17);both.Validate();
        check(both.S.BattleReports.Any(b=>b.Id==battle.Id) &&
            !both.DeployLine(both.Player!,flank.Unit,"priority").Ok,
            "A closed engagement keeps its roster and rejects further deployment orders");
    }
}
