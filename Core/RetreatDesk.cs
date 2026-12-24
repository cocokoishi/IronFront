using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed record RetreatChoice(int Battle,int From,int To,bool Recommended,string Command,LandExit Route);
public sealed record RetreatColumn(int Unit,string Name,int Divisions,int From,int To,int Arrival,int Ready,
    double Stocks,string Phase,LandRetreat? Retreat);
public sealed record RetreatResult(int Battle,WithdrawalLog Withdrawal);
public sealed record RetreatBrief(string Tag,int Day,RetreatChoice[] Choices,RetreatColumn[] Columns,
    RetreatResult[] Recent,int[] Blocked);

public sealed partial class Simulation
{
    // The map and command clients present the same exits in the same order.
    public LandExit[] RetreatRoutes(Country side,int from)
    {
        if(InspectRetreat(side,from) is not {} best)return [];
        return Map[from].Adjacent.Select(i=>i==best.To?best:InspectRetreat(side,from,i))
            .OfType<LandExit>().OrderByDescending(r=>r.To==best.To)
            .ThenBy(r=>r.Pinned).ThenBy(r=>r.Hours+24*r.Gather).ToArray();
    }
}

public sealed partial class Desk
{
    private Reply RetreatDesk()
    {
        if(Game.Player==null && Arg(1)=="")return Reply.No("观察模式请在 retreats 后指定政权代号");
        var side=NationAt(1,Game.Player);
        if(S.Fog && Game.Player is {} actor && !Game.Allies(actor,side))
            return Reply.No("战争迷雾下只能查看本国和盟军的撤退部署");
        var options=new List<RetreatChoice>();
        var blocked=new List<int>();
        var lines=new List<string>();
        foreach(var battle in S.Battles)
        {
            if(battle.Attacker==side.Tag || !battle.Involves(side.Tag) ||
                !side.Armies.Any(a=>a.At==battle.To && !a.Withdrawing(S.Day) && !a.Afloat))continue;
            var roads=Game.RetreatRoutes(side,battle.To);
            if(roads.Length==0)
            {
                blocked.Add(battle.To);
                lines.Add($"#{battle.To} {Map[battle.To].Name} 陆路已断"+
                    (Map[battle.To].Port?$"   可查 portexit {battle.To}":""));
            }
            foreach(var road in roads)
            {
                string command=$"breakoff {road.From} {road.To}";
                bool best=road==roads[0];
                options.Add(new(battle.Id,road.From,road.To,best,command,road));
                lines.Add((best?"建议   ":"备选   ")+command+"   "+road.Summary);
            }
        }
        var columns=side.Armies.Where(u=>u.Withdrawing(S.Day)).Select(u=>new RetreatColumn(
            u.Id,u.Name,u.Divisions,u.At,u.To>0?u.To:u.At,u.To>0?u.Arrive:u.LastMoved,
            u.RegroupUntil,u.Stocks,u.Retreat==null?"regrouping":"marching",u.Retreat)).ToArray();
        foreach(var u in columns)
        {
            var r=u.Retreat;
            string status=r==null?$"在{Map[u.To].Name}整编":
                (r.Diverted>0?"改道":r.Forced?"溃退":"撤退")+$" → {Map[u.To].Name}，{Format(u.Arrival,r.ArrivalHour)} 抵达"+
                (r.Caught>0?"，遭遇追击":r.Pursuer>0?"，追兵接近":"")+$"，掩护 {r.Cover:P0}，途中损失 {r.Losses:N0} 人";
            lines.Add($"#{u.Unit} {u.Name}   {u.Divisions} 师   {status}   随军 {u.Stocks:0.0} 天   {Format(u.Ready)} 可调动");
        }
        var recent=S.Battles.Concat(S.BattleReports)
            .SelectMany(b=>b.Retreats.Where(r=>r.Tag==side.Tag && r.Outcome!="marching")
                .Select(r=>new RetreatResult(b.Id,r)))
            .OrderByDescending(x=>x.Withdrawal.ResolvedAt).Take(12).ToArray();
        foreach(var result in recent)
        {
            var r=result.Withdrawal;
            string status=r.Outcome=="cutoff"?$"被俘 {r.Prisoners:N0} 人":r.Status;
            if(r.HaltedAt>=0)status=Simulation.AtHour(r.HaltedAt)+" "+status;
            lines.Add($"战报 #{result.Battle}   军 #{r.Unit}   {Map[r.From].Name} → {Map[r.To].Name}   {status}"+
                (r.Caught>0?"   遭遇追击":"")+$"   途中损失 {r.Losses:N0} 人   {r.Materiel.Text}");
        }
        var data=new RetreatBrief(side.Tag,S.Day,[..options],columns,recent,[..blocked]);
        return Reply.Yes(lines.Count==0?"暂无陆上撤退记录":string.Join("\n",lines),data);
    }
}
