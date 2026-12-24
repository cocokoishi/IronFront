using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed record BattleMethod(string Code,string Name,bool Attack,int Cost,int Days,double Stock,string Effect,string Counter);
public sealed record MethodChoice(BattleMethod Method,string Block)
{
    public bool Available=>Block=="";
}
public sealed record BattleInstruction(string Tag,string Code,int Day,int Through,int Cost,double Cargo,bool Automatic,int Hour=0)
{
    public int StartsAt=>Day*24+Hour+1;
    public int EndsAt=>Through*24+Hour;
}

public sealed partial class Engagement
{
    public List<BattleInstruction> Instructions=[];
    public BattleInstruction? Direction(string side,int day,int hour=0)=>Instructions.FindLast(
        i=>i.Tag==side && i.StartsAt<=day*24+hour && i.EndsAt>=day*24+hour);
    public BattleInstruction? CurrentOrder(string side,int day,int hour=0)=>Instructions.FindLast(
        i=>i.Tag==side && i.StartsAt-1<=day*24+hour && i.EndsAt>day*24+hour);
    internal bool TacticChanged(int stamp)
    {
        foreach(var order in Instructions)
            if(stamp==order.StartsAt || stamp==order.EndsAt+1 || order.Code=="probe" && stamp==order.EndsAt+73)return true;
        return false;
    }
}

public sealed partial class Simulation
{
    public static readonly IReadOnlyDictionary<string,BattleMethod> FieldMethods=new[]
    {
        new BattleMethod("probe","试探进攻",true,2,2,.10,
            "伤亡与组织损耗降 36%，火力降 15%，推进减半。随后三天利用侦察成果。","dig"),
        new BattleMethod("barrage","集中炮击",true,5,3,.68,
            "火力增 25%，压低守军回击，推进减慢 16%。需要炮兵。","dig"),
        new BattleMethod("breach","工兵开路",true,4,4,.37,
            "渡河、攻城或攻坚时削减 48% 地形加成，突击部队额外承受 8% 损耗。",""),
        new BattleMethod("flank","侧翼包抄",true,5,3,.42,
            "多路进攻时火力增 16%，推进加快 28%，掩护减弱。",""),
        new BattleMethod("dig","固守工事",false,3,4,.20,
            "依托工事增加 14% 防守火力，延缓敌军推进。密集阵地易遭炮击。",""),
        new BattleMethod("elastic","弹性防御",false,3,3,.10,
            "以纵深换取时间，损耗降 32%，回击减弱，敌军能夺取更多阵地。","barrage"),
        new BattleMethod("screen","侧翼警戒",false,3,4,.16,
            "应对多方向夹攻，削弱对方包抄，守军掩护增 18%。","flank"),
        new BattleMethod("riposte","预备队反击",false,5,3,.45,
            "投入待命力量，回击火力增 20%，损耗增 14%，压制工兵作业。","breach")
    }.ToDictionary(s=>s.Code);

    public MethodChoice[] Tactics(Country c,Engagement b)
    {
        if(c.Tag!=b.Attacker && c.Tag!=b.Defender)return [];
        var choices=new List<MethodChoice>(4);
        foreach(var method in FieldMethods.Values)
            if(method.Attack==(c.Tag==b.Attacker))choices.Add(new(method,MethodBlock(c,b,method)));
        return choices.ToArray();
    }

    private static bool InSector(Contingent t,Country side,bool attack)=>t.Tag==side.Tag && t.Left<0 &&
        t.Committed>0 && attack!=(t.Role=="defend");

    private string MethodBlock(Country c,Engagement b,BattleMethod method)
    {
        if(!b.Active || !S.Battles.Contains(b))return "战斗已结束";
        if((method.Attack?b.Attacker:b.Defender)!=c.Tag)return "只有该方向的指挥方可以下令";
        if(b.CurrentOrder(c.Tag,D,Hour) is {} active)return FieldMethods[active.Code].Name+"持续至 "+AtHour(active.EndsAt);
        if(c.CommandPower<method.Cost)return "指挥点不足";
        bool gun=c.Has("artillery"),engineer=c.Has("engineer");
        double stock=0;int n=0;
        foreach(var t in b.Troops)
        {
            if(!InSector(t,c,method.Attack))continue;
            var u=c.Armies.Find(a=>a.Id==t.Unit);
            if(u==null || u.At!=t.At || u.Strength<.02)continue;
            gun|=u.Design?.Artillery>0;
            engineer|=u.Design?.Includes(DivisionDesign.Engineers)==true;
            stock+=u.Stocks*t.Committed;n+=t.Committed;
        }
        if(n==0)return "没有实际投入正面的本国部队";
        if(stock+.00001<method.Stock*n)return $"参战部队随军储备需要 {method.Stock:0.##} 天";
        return method.Code switch
        {
            "barrage" when !gun=>"需要炮兵科技或参战炮兵营",
            "breach" when !engineer=>"需要工兵科技或参战工兵连",
            "breach" when !b.River && b.Fort==0 && !b.Urban=>"仅用于渡河、城市或要塞",
            "flank" or "screen" when b.Directions<2=>"需要两个以上进攻方向",
            "dig" when b.Fort==0 && !b.Urban && !b.Troops.Any(t=>InSector(t,c,false) && t.DugIn>.13)=>"需要掘壕、城镇或要塞",
            "riposte" when b.Garrison.Reserve==0=>"正面没有预备师",
            "riposte" when b.LineState(false).Org<.39=>"防守组织度不足 39%",
            _=>""
        };
    }

    public Result OrderTactic(Country c,Engagement b,string code)=>CommitMethod(c,b,code,false);

    private Result CommitMethod(Country c,Engagement b,string code,bool staff)
    {
        if(!FieldMethods.TryGetValue(code,out var method))return Result.No("未知战术，请先查询 tactics");
        string block=MethodBlock(c,b,method);
        if(block!="")return Result.No(block);
        double stock=0;int n=0;
        var front=new List<(Army unit,int committed)>();
        foreach(var t in b.Troops)
        {
            if(!InSector(t,c,method.Attack))continue;
            var u=c.Armies.Find(a=>a.Id==t.Unit);
            if(u==null || u.At!=t.At || u.Strength<.02)continue;
            front.Add((u,t.Committed));stock+=u.Stocks*t.Committed;n+=t.Committed;
        }
        // Draw proportionally from the participating divisions only. The
        // unit stores its average remaining days across all its divisions.
        double debit=Math.Min(1,n*method.Stock/stock);
        double spent=0;
        foreach(var (u,committed) in front)
        {
            double days=debit*u.Stocks*committed;
            spent+=days*u.Demand;
            u.Stocks=Limit(u.Stocks-days/u.Divisions,0,StorageLimit(c,u));
        }
        c.CommandPower-=method.Cost;
        var order=new BattleInstruction(c.Tag,code,D,D+method.Days,method.Cost,spent,staff,Hour);
        b.Instructions.Add(order);
        return Result.Yes($"{At(b.To)} · {method.Name}，{AtHour(order.StartsAt)} 生效，持续至 {AtHour(order.EndsAt)}");
    }

    private void Maneuvers(Engagement b)
    {
        var left=b.Assault;var right=b.Garrison;
        left.Tactic=b.Direction(b.Attacker,D,Hour)?.Code??"";
        right.Tactic=b.Direction(b.Defender,D,Hour)?.Code??"";
        if(left.Tactic!="" && right.Tactic!="")
        {
            left.Countered=FieldMethods[right.Tactic].Counter==left.Tactic;
            right.Countered=FieldMethods[left.Tactic].Counter==right.Tactic;
        }
        if(b.Instructions.Any(i=>i.Code=="probe" && i.EndsAt<TotalHours && i.EndsAt+72>=TotalHours))
            left.TacticalFire*=1.12;
        switch(left.Tactic)
        {
            case "probe":
                left.TacticalFire*=.85;left.Risk=.64;left.Tempo=.5;break;
            case "barrage":
                left.TacticalFire*=left.Countered?1.03:1.25;
                right.TacticalFire*=left.Countered?.99:.9;
                left.Tempo=.84;break;
            case "breach":
                b.Terrain=1+(b.Terrain-1)*(left.Countered?.9:.52);left.Risk=1.08;break;
            case "flank" when b.Directions>=2:
                left.TacticalFire*=left.Countered?1.01:1.16;
                left.Tempo=left.Countered?.96:1.28;left.Cover*=.9;break;
        }
        switch(right.Tactic)
        {
            case "dig":
                right.TacticalFire*=right.Countered?.95:1.14;
                right.Tempo=right.Countered?1:.72;
                if(right.Countered)right.Risk=1.13;
                break;
            case "elastic":
                right.Risk=.68;right.TacticalFire*=.89;
                right.Tempo=1.22;break;
            case "screen" when b.Directions>=2:
                right.Cover*=1.18;break;
            case "riposte":
                right.TacticalFire*=right.Reserve>0?1.20:1.02;
                right.Risk=1.14;break;
        }
        left.Coordination*=left.TacticalFire;right.Coordination*=right.TacticalFire;
    }

    // The staff gets the same cost, delay and local requirements as a
    // player. It can react to the other side's observed tactic, never to
    // an order that has just been issued behind the lines.
    private void FieldCommand(Engagement b,bool attack)
    {
        if(!b.Active || b.Assault.Divisions==0 || b.Garrison.Divisions==0)return;
        var c=C(attack?b.Attacker:b.Defender);
        if(!AI(c) || b.CurrentOrder(c.Tag,D,Hour)!=null || c.CommandPower<6)return;
        var p=Map[b.To];
        bool key=p.Value>=5 || b.To==c.Priority || b.To==c.Capital || b.Landing;
        if(c.CommandPower<(key?6:28) || b.Forecast is <.14 or >.91)return;
        if(!key && b.Directions<2 && b.Fort==0 && b.LossA+b.LossB<1300)return;
        bool Try(string code)=>CommitMethod(c,b,code,true).Ok;
        if(attack)
        {
            if(b.Forecast>.73)return;
            if(b.Terrain>1.58 && b.Garrison.Tactic!="riposte" && Try("breach"))return;
            if(b.Directions>=2 && b.Garrison.Tactic!="screen" && Try("flank"))return;
            if((b.Fort>0 || b.Urban || b.Forecast<.5) && b.Garrison.Tactic!="elastic" && Try("barrage"))return;
            if(D==b.Begin && b.Forecast<.45)Try("probe");
        }
        else
        {
            if(b.Forecast<.30)return;
            if(b.Assault.Tactic=="barrage" && b.Progress<.75 && Try("elastic"))return;
            if(b.Directions>1 && Try("screen"))return;
            if(b.Garrison.Reserve>0 && b.LineState(false).Org>.6 && Try("riposte"))return;
            if(b.LineState(false).Org<.35 && b.Progress<.52 && Try("elastic"))return;
            Try("dig");
        }
    }
}
