using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class ScheduleTest
{
    public static void Run(Action<bool,string> check)
    {
        var drill=Simulation.Practice("assault",44);
        var staff=new Desk(drill);
        var task=drill.S.Exercise!;
        var own=drill.Player!;
        var lead=own.Armies.First(u=>u.Id==task.Lead);
        var help=own.Armies.First(u=>u.Id==task.Support);
        string both=$"{lead.Id},{help.Id}";
        bool ordered=drill.Direct(own,lead.Id,"attack",task.Goal).Ok;
        check(ordered && !staff.Run($"delay {both} 7").Ok && lead.Executing && lead.ExecuteAt==0 &&
            !staff.Run($"delay {lead.Id} -1").Ok && !staff.Run($"delay {lead.Id} 8761").Ok &&
            !staff.Run($"delay {lead.Id} 1936-01-01T03:30").Ok,
            "Invalid hours or a member without orders leave the whole group unchanged");
        drill.Direct(own,help.Id,"support",task.Goal);
        check(staff.Run($"schedule {both} 1936-01-02 07:00").Ok && lead.ExecuteAt==31 && help.ExecuteAt==31 &&
            !lead.Executing && staff.Run($"unit {lead.Id}").Message.Contains("1936-01-02 07:00"),
            "An attack and its support can share an absolute H-hour in the CLI");
        string untouched=drill.Serialize();
        check(drill.DescribeOrder(own,lead) is {Waiting:true,Hours:31,Moving:false,Fighting:false} &&
            staff.Run($"orders {both} waiting").Data is Array {Length:2} &&
            staff.Run("orders all moving").Data is Array {Length:0} &&
            !staff.Run("orders 999999").Ok && !staff.Run("orders all bad").Ok &&
            staff.Complete("orders all wai").Contains("orders all waiting") && untouched==drill.Serialize(),
            "Scheduled troops have a live countdown and the staff can filter without mutating or revealing foreign orders");
        drill.AdvanceHours(30);
        check(lead.To==0 && !drill.S.Battles.Any(e=>e.To==task.Goal),"Waiting orders survive the midnight operations pass");
        var clone=Simulation.Deserialize(drill.Serialize());
        drill.AdvanceHours(1);clone.AdvanceHours(1);
        var fight=drill.S.Battles.Single(e=>e.To==task.Goal);
        check(fight.BeganAt==31 && fight.Attacking(lead.Id) && fight.Attacking(help.Id) &&
            help.ExecuteAt==0 && drill.Serialize()==clone.Serialize() && !drill.Schedule(own,[lead.Id],5).Ok,
            "The lead and supporting command make contact at exactly H-hour after a save");
        check(drill.DescribeOrder(own,help) is {Fighting:true,Moving:false,Next:0,Phase:"火力支援"} &&
            drill.DescribeOrder(own,lead) is {Fighting:true,Hours:-1} &&
            staff.Run($"orders {both} fighting").Data is Array {Length:2},
            "A real firefight supersedes the countdown without promising that the supporting column will move");
        var late=Simulation.Practice("assault",44);var p=late.S.Exercise!;
        late.Direct(late.Player!,p.Lead,"attack",p.Goal);
        late.Direct(late.Player!,p.Support,"support",p.Goal);
        late.Schedule(late.Player!,[p.Support],5);
        late.AdvanceHours(4);
        var action=late.S.Battles.Single(e=>e.To==p.Goal);
        check(!action.Attacking(p.Support),"An early assault cannot draw in delayed support");
        late.AdvanceHours(1);
        check(action.Attacking(p.Support) && action.DailyLog.Count==0,
            "A delayed supporting axis can join a live fight between fire reports");
        var lateHelp=late.Player!.Armies.Single(a=>a.Id==p.Support);
        double stock=lateHelp.Carried;
        late.Direct(late.Player!,p.Support,"hold");
        var leaving=Simulation.Deserialize(late.Serialize());
        late.AdvanceHours(1);leaving.AdvanceHours(1);
        check(!action.Attacking(p.Support) && Math.Abs(lateHelp.Carried-stock)<1e-6 &&
            late.Serialize()==leaving.Serialize(),"Withdrawing support ends fire from that axis at the next hour, including after reloading");
        late.Validate();
        var road=new Simulation(119,"GER");var desk=new Desk(road);
        var first=road.Player!.Armies.First();int town=Find("马格德堡");
        check(road.Direct(road.Player,first.Id,"move",town).Ok && desk.Run($"delay {first.Id} dawn").Ok &&
            first.ExecuteAt==road.ToDawn(town) && road.ToDawn(town)!=road.ToDawn(Find("南京")) &&
            Simulation.LocalWatch(town,first.ExecuteAt).Contains("06:00"),
            "A rendezvous takes the destination's local dawn and keeps a shared world clock");
        road.AdvanceHours(first.ExecuteAt-road.TotalHours-1);
        check(first.To==0 && !road.Daylight(town) && road.LocalHour(town)==5,"The column is still at its post at 05:00 local");
        road.AdvanceHours(1);
        check(first.To>0 && first.DepartedAt==road.TotalHours && road.Daylight(town) && road.LocalHour(town)==6 &&
            !desk.Run($"delay {first.Id} 2").Ok,"A marching column leaves at local dawn and cannot be put back on a delayed order");
        var other=new Simulation(119,"GER");
        var unit=other.Player!.Armies.First();
        other.Direct(other.Player,unit.Id,"move",town);
        var panel=new Desk(other);
        check(panel.Run($"delay {unit.Id} 12").Ok && panel.Run($"delay {unit.Id} now").Ok && unit.Executing &&
            unit.ExecuteAt==0 && panel.Run($"delay {unit.Id} 5").Ok && other.CommandMany(other.Player,[unit.Id],"hold").Ok &&
            unit.ExecuteAt==0 && unit.Order=="hold","Immediate and hold orders both clear the previous schedule");
        var truce=Simulation.Practice("assault",44);
        var conflict=truce.S.Exercise!;var side=truce.Player!;
        truce.Direct(side,conflict.Lead,"attack",conflict.Goal);
        truce.Schedule(side,[conflict.Lead],4);
        truce.Reassign(side,[conflict.Goal],false);
        truce.AdvanceHours(4);
        var held=side.Armies.First(u=>u.Id==conflict.Lead);
        check(held.Order=="hold" && held.ExecuteAt==0 && held.To==0 && !truce.S.Battles.Any(b=>b.To==conflict.Goal),
            "An objective taken before H-hour cancels the attack instead of reinterpreting it as a move");
    }
}
