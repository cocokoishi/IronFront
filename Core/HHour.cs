using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // The campaign uses a single reference clock. A simple local mean time
    // by longitude allows all armies in a plan to use the same H-hour. The
    // two 12-hour watches are a game convention, not civil time zones.
    private static readonly int[] SolarOffset=Map.Select(p=>(int)Math.Round(p.Longitude/15)).ToArray();
    private static int LocalHour(int tile,int stamp)=>(stamp+SolarOffset[tile]+24)%24;
    public int LocalHour(int tile)=>LocalHour(tile,Hour);
    public bool Daylight(int tile)=>LocalHour(tile) is >=6 and <18;
    public static string LocalWatch(int tile,int stamp)
    {
        int h=LocalHour(tile,stamp);
        return $"当地 {h:00}:00 · "+(h is >=6 and <18?"白昼":"夜间");
    }
    public string LocalWatch(int tile)=>LocalWatch(tile,Hour);
    public int ToDawn(int tile)=>(29-LocalHour(tile))%24+1;
    public static string AtHour(int stamp)=>Format(stamp/24,stamp%24);

    public bool CanSchedule(Army unit)=>unit.Order is "attack" or "move" or "support" &&
        unit.Objective>0 && unit.FieldPlan==0 && !unit.Afloat && !unit.Withdrawing(D) &&
        unit.To==0 && !InAction(unit.Id) && (unit.Order=="support" ||
        unit.Route.Count>0 && Map[unit.At].Adjacent.Contains(unit.Route[0]));

    public Result Schedule(Country side,int[] ids,int hours)
    {
        if(hours is <0 or >8760 || (TotalHours+hours)/24>1000000)
            return Result.No("请指定当前时刻起 0 至 8760 小时内的出发时间");
        var units=side.Armies.Where(a=>ids.Contains(a.Id)).ToArray();
        if(units.Length==0 || units.Length!=ids.Distinct().Count())return Result.No("请选择本国部队");
        foreach(var u in units)
            if(!CanSchedule(u))return Result.No($"#{u.Id} 需要尚未出发的陆上移动、进攻或支援命令，编组未改动");
        int stamp=hours>0?TotalHours+hours:0;
        foreach(var u in units){u.ExecuteAt=stamp;u.Executing=stamp==0;ReviewContactOrder(u);}
        S.Revision++;
        return Result.Yes(hours==0?$"{units.Length} 支部队取消等待，下个整点按原令行动":
            $"{units.Length} 支部队约定在 {AtHour(stamp)} 开始行动");
    }

    private void ReviewContactOrder(Army unit)
    {
        foreach(var battle in S.Battles)
        {
            bool joined=unit.Objective==battle.To && unit.Executing && unit.Order is "attack" or "support";
            if(joined || unit.At==battle.To || battle.Garrison.Divisions>0 && battle.Attacking(unit.Id))
                battle.Reassemble=true;
        }
    }

    private bool AwaitOrders(Country side,Army unit)
    {
        if(unit.ExecuteAt>TotalHours)return true;
        unit.ExecuteAt=0;
        // The objective, the right of passage or even the war may have
        // changed during the wait. A new owner never inherits an attack.
        int goal=unit.Objective;
        if(goal<=0 || (unit.Order=="move"?!Friendly(side,goal):
           !side.Hostile(unit.Theatre) || R(goal).Control!=unit.Theatre))
        {
            ManualOrder(unit);unit.Order="hold";
            return true;
        }
        unit.Executing=true;
        if(unit.Order is "attack" or "support" && S.Battles.Find(e=>e.To==goal && e.Attacker==side.Tag) is {} action)
            action.Reassemble=true;
        return false;
    }
}

public sealed partial class Engagement
{
    // A player can save between issuing a relief order and the next volley.
    public bool Reassemble;
}
