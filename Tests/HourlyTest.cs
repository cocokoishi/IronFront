using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class HourlyTest
{
    public static void Run(Action<bool,string> check)
    {
        ScheduleTest.Run(check);
        var g=new Simulation(119,"GER");g.S.GlobalAI=false;
        var desk=new Desk(g);
        var before=g.Player!.Ledger.Samples;
        check(desk.Run("hour").Ok && desk.Run("step 5h").Ok && desk.Run("hours 7").Ok &&
            g.Timestamp=="1936-01-01 13:00" && g.D==0 && g.Player.Ledger.Samples==before &&
            desk.Run("date").Message.Contains("13:00"),"Single hours do not run a full country's daily accounts");
        var saved=g.Serialize();
        check(!desk.Run("until 1936-01-01 12:00").Ok && !desk.Run("until 1936-01-02 24:00").Ok &&
            !desk.Run("until 1936-01-02T23:30").Ok && !desk.Run("hour -1").Ok && !desk.Run("step -2h").Ok &&
            g.Serialize()==saved,"Backward, out of range and fractional-hour commands do not mutate the world");
        var timed=new Desk(Simulation.Deserialize(saved));
        var limit=timed.Run("rununtil war 4h");
        check(limit.Ok && limit.Message.Contains("limit") && timed.Game.Hour==17 &&
            timed.Run("next 4 2h").Ok && timed.Game.Hour==19 &&
            !timed.Run("rununtil event 0h").Ok && !timed.Run("next 4 4.5h").Ok &&
            timed.Game.Hour==19 && timed.Run("preview step 9h").Ok && timed.Game.Hour==19,
            "News and conditional waits accept a bounded number of hours and preserve the preview clock");
        var other=Simulation.Deserialize(saved);
        check(desk.Run("until 1936-01-02T00:00").Ok && g.TotalHours==24 && g.Player.Ledger.Samples==before+1 &&
            desk.Run("until 1936-01-02 13:00").Ok && other.Advance(1)==1 && other.Hour==13 &&
            g.Serialize()==other.Serialize(),"Partial-day save, CLI until and an integral day settle the same midnight once");
        var crossed=Simulation.Deserialize(g.Serialize());
        int visits=0;
        check(crossed.AdvanceHours(100,s=>{visits++;return s.Hour==18;})==5 && visits==5 && crossed.Hour==18,
            "An hourly stop callback fires at the exact requested hour");
        var note=crossed.Report("war","GER","POL",crossed.C("POL").Capital,severity:3);
        check(note.Hour==18 && note.Timestamp==crossed.Timestamp && crossed.S.News[^1]==note,
            "A published declaration retains the hour at which it was received");
        var side=crossed.Player!;
        side.NextInitiative=9999;
        check(crossed.Convene(side,"officers").Ok && crossed.S.Choices.Single().ExpireHour==18,"The new deadline retains its hour");
        var order=crossed.S.Choices.Single();
        order.Expire=crossed.D+1;
        crossed.AdvanceHours(23);
        check(crossed.S.Choices.Contains(order) && crossed.Hour==17,"No early timeout at midnight");
        crossed.AdvanceHours(1);
        check(!crossed.S.Choices.Contains(order) && side.Home.Minutes.Count==1,"Exactly one decision on the expiry hour");
        var decision=new Simulation(1411,"GER");decision.S.GlobalAI=false;decision.Player!.NextInitiative=1;
        check(new Desk(decision).Run("rununtil decision 4").Ok && decision is {D:1,Hour:8} &&
            decision.S.Choices.Count==1 && decision.S.Choices[0].ExpireHour==8,"The cabinet can interrupt a fast clock at 08:00");
        var drill=Simulation.Practice("assault",44);var task=drill.S.Exercise!;
        drill.Direct(drill.Player!,task.Support,"support",task.Goal);
        drill.Direct(drill.Player!,task.Lead,"attack",task.Goal);
        var stop=new Desk(drill).Run("rununtil battle 72h");
        var contact=drill.S.Battles.Single(b=>b.To==task.Goal);
        check(stop.Ok && contact.BeganAt==1 && drill.TotalHours==1 && contact.Width>0 && contact.Troops.Count>0,
            "Manual contact and a playable battle panel are available one hour after dispatch");
        check(!contact.Unopposed && drill.ApproachHours(contact)>=48,
            "A defended field reports a contact, not an empty road or an immediate capture");
        double km=contact.AdvanceKm;
        var leader=drill.Player!.Armies.Find(u=>u.Id==task.Lead)!;
        check(contact.LastChange>0 && contact.LastChange<=.500001 &&
            contact.LastChange<=24d/drill.LegHours(drill.Player,leader,contact.From,contact.To)*drill.WeatherFactor(drill.Player,contact.To)+.000001,
            "An assault's rate of advance respects both the actual road and the time it takes to secure defended ground");
        double carried=leader.Carried,loss=contact.LossA,org=leader.Org;
        int stamp=drill.TotalHours;
        drill.AdvanceHours(2);
        check(contact.AdvanceKm>km && contact.DailyLog.Count==0,
            "The front advances between daily fire reports");
        var provisional=drill.FireReports(contact).Single();
        check(contact.LossA>loss && leader.Org<org && leader.Carried<carried && provisional.Hours==stamp+2 &&
            provisional.LostA==contact.LossA && provisional.FireA>0 && contact.Pending!=null &&
            new Desk(drill).Run("combatdays 通县").Message.Contains("03:00"),
            "Actual casualties, morale, ammunition and the provisional battle return change every hour");
        var spent=drill.Fork();
        spent.Player!.Armies.Single(u=>u.Id==task.Lead).Org=.119;
        spent.AdvanceHours(1);
        check(spent.S.BattleReports.Single(e=>e.Id==contact.Id) is {Outcome:"repelled",FinishHour:4,Pending:null} &&
            spent.Player.Armies.Single(u=>u.Id==task.Lead).Order=="hold",
            "An exhausted attack breaks at the current hour and closes its partial report");
        spent.Validate();
        var shaken=Simulation.Practice("defense",61);
        var defenders=shaken.Player!;var place=shaken.S.Exercise!;
        shaken.AdvanceHours(3);
        var failing=defenders.Armies.Single(t=>t.Id==place.Lead);
        failing.Org=.066;
        shaken.AdvanceHours(1);
        check(failing.Retreat is {Forced:true,StartHour:4} &&
            shaken.S.Battles.Any(b=>b.To==place.Goal && !b.TakingPart(failing.Id)),
            "A collapsing defensive column with an open road leaves the line in mid-watch");
        shaken.Validate();
        var pause=drill.Fork();
        double ammunition=pause.Player!.Armies.Sum(u=>u.Carried);
        var cancelled=pause.S.Battles.Single(b=>b.Id==contact.Id);
        check(pause.BreakOff(pause.Player!,task.Goal).Ok && cancelled.Pending==null &&
            cancelled.DailyLog.Single() is {Hour:3,Hours:3} brief && brief.FireA==provisional.FireA &&
            brief.LostB==provisional.LostB && pause.Player.Armies.Sum(u=>u.Carried)==ammunition,
            "A break-off closes the partial day at the actual hour without firing another round");
        pause.Validate();
        var reload=Simulation.Deserialize(drill.Serialize());
        drill.AdvanceHours(124);
        for(int i=0;i<124;i++)reload.AdvanceHours(1);
        check(drill.Serialize()==reload.Serialize(),"Repeated hourly stepping from a battle save matches a single batch across five midnights");
        drill.Validate();reload.Validate();
        var relief=Simulation.Practice("assault",1936);
        var plan=relief.S.Exercise!;
        var own=relief.Player!;var guard=relief.Controller(plan.Goal);
        relief.RemoveUnits(guard,0,false);
        relief.Direct(own,plan.Lead,"attack",plan.Goal);
        relief.Direct(own,plan.Support,"support",plan.Goal);
        own.Armies.Find(u=>u.Id==plan.Lead)!.Divisions=5;
        own.Armies.Find(u=>u.Id==plan.Support)!.Divisions=5;
        relief.AdvanceHours(1);
        var advance=relief.Encounter(plan.Lead)!;
        string travelling=relief.Serialize();
        check(advance.Unopposed && relief.ApproachHours(advance) is >=24 &&
            new Desk(relief).Run("battles").Message.Contains("未接敌") && relief.Serialize()==travelling,
            "An open field shows approach time instead of a fight and a read-only ETA cannot advance the clock");
        var leadTask=relief.DescribeOrder(own,own.Armies.Single(u=>u.Id==plan.Lead));
        var supportTask=relief.DescribeOrder(own,own.Armies.Single(u=>u.Id==plan.Support));
        check(leadTask is {Moving:true,Fighting:false} && leadTask.Next==plan.Goal &&
            leadTask.Hours==relief.ApproachHours(advance) && supportTask is {Moving:false,Fighting:false,Waiting:true} &&
            relief.Serialize()==travelling,"Advancing on an empty field moves the lead, never its fire support");
        var sector=new ArmyFront{Orders=[new AxisOrder{State="active",Battle=advance.Id},new AxisOrder{State="queued",Start=83}]};
        check(relief.FrontPhase(sector)=="推进 1 · 待发 1" && relief.OrderState(sector.Orders[0])=="推进",
            "A pending second wave cannot hide an unopposed advance behind a false battle count");
        var reliefFork=Simulation.Deserialize(travelling);
        var clashCopy=reliefFork.Encounter(plan.Lead)!;
        int offset=reliefFork.ApproachHours(clashCopy)!.Value;
        reliefFork.Raise(reliefFork.Controller(plan.Goal),"infantry",3,plan.Goal);
        clashCopy.Reassemble=true;reliefFork.AdvanceHours(1);
        check(!clashCopy.Unopposed && clashCopy.Id==advance.Id && clashCopy.Garrison.Divisions>0 &&
            reliefFork.FrontPhase(sector)=="交战 1 · 待发 1" && reliefFork.OrderState(sector.Orders[0])=="交战" &&
            reliefFork.ApproachHours(clashCopy) is null or >=47 && offset>0,
            "Fresh relief turns the same road order into a real fight and supersedes the empty-field ETA");
        relief.AdvanceHours(23);
        var clash=relief.S.Battles.Single(b=>b.To==plan.Goal);
        var width=clash.Width;
        int actual=clash.Assault.Width;
        check(clash.Directions==2 && actual<=width && actual>width*.75,
            "A two-axis fire report can commit more than one approach permits");
        relief.Direct(own,plan.Support,"hold");
        clash.AdvanceKm=clash.Km;clash.LastChange=1;
        relief.AdvanceHours(1);
        check(!clash.Active && clash.Outcome=="taken" && clash.FinishHour==1 && clash.Directions==2 &&
            clash.Width==width && clash.Assault.Width==actual && Simulation.Deserialize(relief.Serialize()).S.BattleReports
                .Any(b=>b.Id==clash.Id && b.Width==width),
            "A later support withdrawal does not shrink the recorded frontage during occupation or break a save");
        var road=new Simulation(119,"GER");
        var a=road.Player!.Armies.First();road.Direct(road.Player,a.Id,"move",Find("马格德堡"));
        road.AdvanceHours(1);
        var eta=a.ArrivesAt;var destination=a.To;
        var resume=Simulation.Deserialize(road.Serialize());
        road.AdvanceHours(eta-road.TotalHours-1);
        check(a.At!=destination && a.DepartedAt==1 && a.ArrivesAt==eta,"A ground column does not arrive an hour early");
        road.AdvanceHours(1);resume.AdvanceHours(eta-resume.TotalHours);
        check(a.At==destination && a.DepartedAt==eta && resume.Serialize()==road.Serialize(),
            "The next leg leaves at the exact arrival hour after reloading in transit");
        var a1=new Simulation(1936);var a2=new Simulation(1936);
        a1.Advance(32);
        for(int i=0;i<32;i++)
        {
            a2.AdvanceHours(7);a2.AdvanceHours(10);
            if(i==8 || i==18)a2=Simulation.Deserialize(a2.Serialize());
            a2.AdvanceHours(7);
        }
        check(a1.Serialize()==a2.Serialize(),"A month of autonomous play is independent of batching and mid-day saves");
        var invalid=Simulation.Deserialize(a1.Serialize());invalid.S.Hour=24;
        bool failed=false;try{invalid.Validate();}catch(InvalidDataException){failed=true;}
        check(failed,"Integrity checks reject invalid clock hours");
    }
}
