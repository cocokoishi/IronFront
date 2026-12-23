using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed record CapitalWarning(int Axis,int Kilometers,int Visible,int Mobile,int Defenders,int FrontDays,
    int MoveDays,int Margin,bool Urgent,string Reason)
{
    public string Summary=>Axis==0?Reason:
        $"{Map[Axis].Name}方向约 {Kilometers} 公里，观察到 {Visible} 师，沿线守备 {Defenders} 师。"+
        $"估计接敌 {FrontDays} 天，转移 {MoveDays} 天，另留 {Margin} 天应变。";
}

public sealed partial class Simulation
{
    // Count only formations seen at the actual line of contact. A distant
    // hostile border or a single empty occupied district is insufficient
    // evidence of a sustained drive on the seat of government.
    public CapitalWarning CapitalAlert(Country c,int moveDays=0)
    {
        CapitalWarning Quiet(string reason)=>new(0,0,0,0,0,0,moveDays,0,false,reason);
        if(!c.Active || !c.AtWar)return Quiet("目前没有正面战线威胁政府所在地");
        if(c.Column!=null || c.WartimeSeat!=0)return Quiet("政府已离开原驻地");
        int goal=c.Capital;
        var front=Incursion(c);
        if(front.Length==0)return Quiet("本土没有与敌军接壤的正面");
        var seen=new List<(int At,int Divisions,bool Mobile)>();
        var visible=front.ToHashSet();
        foreach(var tag in c.Rivals)
        {
            foreach(var u in C(tag).Armies)
                if(visible.Contains(u.At) && Distance(goal,u.At)<=1100)
                    seen.Add((u.At,u.Divisions,u.Type is "armor" or "motor"));
        }
        bool beset=Pinned(goal);
        if(seen.Count==0 && !beset)return Quiet("首都附近的接触线上未见敌方部队");
        int axis=beset?S.Battles.First(b=>b.To==goal).From:seen.MinBy(s=>Distance(goal,s.At)).At;
        int km=(int)Math.Round(Distance(axis,goal));
        int armor=0,enemy=0,friendly=0;
        foreach(var unit in seen)
        {
            if(Distance(axis,unit.At)>195)continue;
            enemy+=unit.Divisions;
            if(unit.Mobile)armor+=unit.Divisions;
        }
        double effective=0;
        foreach(var u in c.Armies)
        {
            double detour=Distance(u.At,axis)+Distance(u.At,goal)-km;
            if(detour>184 || Distance(u.At,goal)>km+80)continue;
            friendly+=u.Divisions;
            effective+=UnitWeight(u)*u.Supply*(1+u.Dig*.32)*(1-detour/275);
        }
        var invader=beset?C(S.Battles.First(b=>b.To==goal).Attacker):Controller(axis);
        double mobile=armor/(double)Math.Max(1,enemy);
        int assaults=S.Battles.Count(b=>b.Defender==c.Tag && Distance(b.To,axis)<195 && b.LastChange>0);
        double resistance=Limit(effective/Math.Max(1,enemy),0,2.3);
        double speed=(8+7*mobile+Math.Min(4,assaults))*WeatherFactor(invader,goal);
        double road=km*(1.11+.41*(Map[axis].Difficulty-1));
        int approach=beset?0:(int)Math.Ceiling(road*(1+.63*resistance)/Math.Max(2,speed));
        int margin=(c.Doctrine=="纵深"?18:11)+(int)Math.Round(c.VictoryLoss*42);
        bool critical=beset || approach<=moveDays+margin && (enemy>=2 || km<128 || c.VictoryLoss>.19);
        string reason=beset?"首都已经接敌":critical?"车队需要尽快出发":"预计尚有时间组织防御";
        return new(axis,km,enemy,armor,friendly,approach,moveDays,margin,critical,reason);
    }
}
