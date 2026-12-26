using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    public Result CommandMany(Country c,int[] ids,string command,int target=0,int end=0)
    {
        var group=c.Armies.Where(a=>ids.Contains(a.Id)).ToArray();
        if(group.Length==0 || group.Length!=ids.Distinct().Count())return Result.No("请选择本国部队");
        if(group.Any(a=>a.Withdrawing(D)))return Result.No("编组内有部队正在撤退整编，暂时无法调动");
        if(group.Any(a=>a.Afloat))return Result.No("编组内有部队正在海运，抵港后方可调动");
        if(command=="line")return MarkPlan(c,ids,"line",target,end);
        if(command=="plan")return MarkPlan(c,ids,"advance",target,end);
        if(command=="execute" && group.Any(a=>a.FieldPlan>0))
        {
            if(!group.All(a=>a.FieldPlan==group[0].FieldPlan))
                return Result.No("选中部队属于不同计划，请按计划分别执行");
            return Operate(c,group[0].FieldPlan,"toggle");
        }
        var pending=new List<(Army original,Army order)>();
        if(command=="execute" && group.Select(a=>a.Executing).Distinct().Count()>1)
            return Result.No("编组中的计划执行状态不同，请分开下令");
        // Validate on private drafts. A failed route or missing transport
        // must never leave half of a selected force executing a new order.
        foreach(var unit in group)
        {
            int goal=target;
            var draft=unit.Draft();
            if(command=="move" && goal==unit.At)
            {
                ManualOrder(draft);draft.Order="hold";
            }
            else
            {
                var result=DirectArmy(c,draft,command,goal);
                if(!result.Ok)return Result.No($"#{unit.Id} {unit.Name} · {result.Message}，未更改编组命令");
            }
            pending.Add((unit,draft));
        }
        foreach(var (a,b) in pending){a.Accept(b);ReviewContactOrder(a);}
        RetireOrders();
        return Result.Yes($"{pending.Count} 支部队已接令"+(target>0?$" → {At(target)}":""));
    }

    // Trace a land line, preferring border cells when the two endpoints are
    // both on a frontier. Transport by sea is excluded even between ports.
    public List<int> DefensiveLine(Country c,int start,int end)
    {
        if(start<=0 || end<=0 || start>=Map.Length || end>=Map.Length ||
            !Friendly(c,start) || !Friendly(c,end))return [];
        bool Edge(int id)=>Map[id].Adjacent.Any(n=>!Friendly(c,n));
        bool border=Edge(start) && Edge(end);
        Dictionary<int,(int parent,double cost)> paths=new() { [start]=(0,0) };
        var queue=new PriorityQueue<int,(double,int)>();
        queue.Enqueue(start,(0,start));
        while(queue.TryDequeue(out int here,out var dist))
        {
            if(here==end)
            {
                var path=new List<int>();
                for(int i=end;i!=0;i=paths[i].parent)path.Add(i);
                path.Reverse();return path;
            }
            if(paths[here].cost<dist.Item1)continue;
            foreach(int next in Map[here].Adjacent)
            {
                if(!Friendly(c,next))continue;
                double cost=dist.Item1+Distance(here,next)*(border && !Edge(next)?2.6:1);
                if(paths.TryGetValue(next,out var route) && route.cost<=cost)continue;
                paths[next]=(here,cost);queue.Enqueue(next,(cost,next));
            }
        }
        return [];
    }
}

public sealed partial class Desk
{
    private int[] ListOfUnits(int arg)
    {
        if(Key(arg)=="all")return Me.Armies.Select(a=>a.Id).ToArray();
        if(Arg(arg).StartsWith('@') && int.TryParse(Arg(arg)[1..],out int plan) && plan>0)
        {
            var assigned=Me.Armies.Where(a=>a.FieldPlan==plan).Select(a=>a.Id).ToArray();
            if(assigned.Length==0)throw new ArgumentException("这份计划没有能接令的本国部队");
            return assigned;
        }
        var parts=Arg(arg).Replace('，',',').Split(',');
        int[] ids=new int[parts.Length];
        for(int i=0;i<ids.Length;i++)
            if(!int.TryParse(parts[i].TrimStart('#'),out ids[i]) || ids[i]<=0)
                throw new ArgumentException("军号列表使用逗号分隔，例如 1,2,3");
        return ids.Distinct().ToArray();
    }
    private static string DescribeTask(ArmyOrderInfo task)=>task.Phase+
        (task.Next>0?" · 下一站 "+Map[task.Next].Name:"")+
        (task.Goal>0 && task.Goal!=task.Next?" · 目标 "+Map[task.Goal].Name:"")+
        (task.Hours>=0?$" · 约 {task.Hours} 小时":"")+" · "+task.Reason;

    private Reply OrderList(Country c)
    {
        if(_args.Length>3)return Reply.No("orders [all/军号列表/@计划号] [waiting/moving/fighting/posted]");
        var ids=Arg(1)==""?c.Armies.Select(u=>u.Id).ToArray():ListOfUnits(1);
        var group=c.Armies.Where(u=>ids.Contains(u.Id)).ToArray();
        if(group.Length!=ids.Length)return Reply.No("请选择本国现役部队");
        string filter=Arg(2)==""?"all":One(2,"waiting","moving","fighting","posted","all");
        var rows=group.Select(u=>new{u.Id,u.At,u.Divisions,u.Order,u.FieldPlan,u.ReturnPlan,task=Game.DescribeOrder(c,u)})
            .Where(row=>filter switch
            {
                "waiting"=>row.task.Waiting,"moving"=>row.task.Moving,"fighting"=>row.task.Fighting,
                "posted"=>!row.task.Waiting && !row.task.Moving && !row.task.Fighting,_=>true
            }).ToArray();
        return Reply.Yes(rows.Length==0?"没有符合条件的部队":string.Join("\n",rows.Select(row=>
            $"#{row.Id} {Map[row.At].Name} · "+DescribeTask(row.task))),rows);
    }

    private Reply StaffDesk(string verb)
    {
        if(verb=="abilities")return Reply.Yes(string.Join("\n",Simulation.Directives.Select(pair=>
            $"{pair.Key}  {pair.Value.Name} · {pair.Value.Cost} 指挥点 · {pair.Value.Days} 天 · {pair.Value.Effect}")),Simulation.Directives);
        if(verb is "leader" or "leaders" or "general" or "generals")
        {
            bool single=verb is "leader" or "general";
            int index=single?Number(1,1,12):0;
            int n=single?2:1;
            var side=Arg(n)!=""?NationAt(n):Me;
            var list=side.Officers.Where(o=>index==0 || o.Id==index).Select(o=>new{
                o.Id,o.Name,o.Rank,o.Merit,o.Required,o.Trait,o.Portrait,o.Capacity,o.Engagements,
                ability=o.Until>Game.D?o.Ability:"",o.Until,o.Cooldown,traitName=Simulation.Specialties[o.Trait].Name,
                effect=Simulation.Specialties[o.Trait].Text,divisions=Simulation.Assigned(side,o.Id),
                units=side.Armies.Where(a=>a.Leader==o.Id).Select(a=>a.Id).ToArray()}).ToArray();
            return Reply.Yes($"{side.Name}  指挥点 {side.CommandPower:0.0}\n"+string.Join("\n",list.Select(o=>
                $"#{o.Id} {o.Name} · {o.Rank} 级 {o.traitName} · {o.divisions}/{o.Capacity} 师 · 战功 {o.Merit:0}"+
                (single?$"\n{o.effect}\n下辖军号 {string.Join(',',o.units)}":""))),new {side.Tag,side.CommandPower,officers=list});
        }
        var c=Me;
        switch(verb)
        {
            case "orders":return OrderList(c);
            case "formarmy":return _args.Length==2?Game.FormArmy(c,ListOfUnits(1)):Reply.No("formarmy 军号列表");
            case "assign" or "unassign":return Game.Appoint(c,ListOfUnits(1),verb=="unassign"?0:Number(2,1,12));
            case "promote":return Game.Promote(c,Number(1,1,12));
            case "ability":return Game.Invoke(c,Number(1,1,12),Key(2));
            case "deploy":return DeployDesk();
            case "fillline":return FillLineDesk();
            case "reshape":return ReshapeDesk();
            case "phase":return StageDesk();
            case "retarget":return RetargetDesk();
            case "detach":return DetachDesk();
            case "plans" or "rejoin" or "operation" or "borderplan" or "guardarea" or "waypoint" or "axis" or "thrust" or "offensive":return PlanDesk(verb);
            case "delay":
            {
                var selection=ListOfUnits(1);
                if(selection.Length==0 || c.Armies.Find(u=>u.Id==selection[0]) is not {} first)
                    return Reply.No("请选择本国部队");
                if(_args.Length is <3 or >4 || _args.Length==4 && !Arg(2).Contains('-'))
                    return Reply.No("delay 军号列表 小时数、dawn、now 或日期时间");
                int wait=Key(2) switch
                {
                    "now"=>0,"dawn"=>Game.ToDawn(first.Objective>0?first.Objective:first.At),
                    _ when Arg(2).Contains('-')=>HourIndex(string.Join(' ',_args.Skip(2)))-Game.TotalHours,
                    _=>Number(2,0,8760)
                };
                return Game.Schedule(c,selection,wait);
            }
            case "line":return Game.CommandMany(c,ListOfUnits(1),"line",Loc(2),Loc(3));
            case "dispatch":
            {
                string task=One(2,"move","attack","support","auto","hold","stop");
                bool spatial=task is "move" or "attack" or "support";
                if(_args.Length!=(spatial?4:3))return Reply.No("dispatch 军号列表 指令 [地块]");
                return Game.Dispatch(c,ListOfUnits(1),task,spatial?Loc(3):0);
            }
            case "order" or "group":
                int captain=verb=="group"?Number(1,1,12):0;
                var ids=captain>0?c.Armies.Where(a=>a.Leader==captain).Select(a=>a.Id).ToArray():ListOfUnits(1);
                var kind=One(2,"move","attack","support","land","front","plan","hold","stop","auto","execute","line");
                return Game.CommandMany(c,ids,kind,kind is "auto" or "hold" or "stop" or "execute"?0:Loc(3),kind=="line"?Loc(4):0);
            case "stance":
                var units=ListOfUnits(1);
                string stance=One(2,"rapid","balanced","cautious");
                var forces=c.Armies.Where(a=>units.Contains(a.Id)).ToArray();
                if(forces.Length!=units.Length || forces.Length==0)return Reply.No("请选择本国部队");
                foreach(var army in forces)army.Stance=stance;
                return Reply.Yes($"已调整 {units.Length} 支部队的进攻姿态");
            case "unit" or "rename":
                int id=Number(1,1);
                var a=c.Armies.Find(a=>a.Id==id);
                if(a==null)return Reply.No("军号不属于当前政权");
                if(verb=="rename")
                {
                    string name=string.Join(' ',_args.Skip(2)).Trim();
                    if(name.Length is <1 or >32 || name.Any(char.IsControl))return Reply.No("请输入 1 至 32 字的编制名称");
                    a.Name=name;
                }
                string rotation=Game.InspectRecovery(c,a) is {} rest?
                    $"\n{rest.Title} · {Map[rest.Post].Name} · {Format(rest.Review)} 例行复查"+
                    (rest.Travelling?"":$"\n按今日到货率继续停驻，{rest.Forecast}"):"";
                return Reply.Yes($"#{a.Id} {a.Name} · {Map[a.At].Name} · {a.Order} · {a.Divisions} 师\n"+
                    DescribeTask(Game.DescribeOrder(c,a))+"\n"+
                    $"兵力 {a.Strength:P0} 组织度 {a.Org:P0} 补给 {a.Supply:P0} 指挥官 {Simulation.Commander(c,a)?.Name??"未任命"}\n"+
                    $"今日申请 {a.RequestedCargo:0.0}  到货 {a.Issued:P0}  随军储备 {a.Stocks:0.0} / {Simulation.StorageLimit(c,a):0} 天  "+
                    string.Join(" → ",a.Route.Select(i=>Map[i].Name))+rotation+
                    (a.ReturnPlan>0?$"\n手操中 · rejoin {a.Id} 返回计划 #{a.ReturnPlan}":"")+
                    (a.ExecuteAt>0?$"\n约定行动 {Simulation.AtHour(a.ExecuteAt)}，距今 {a.ExecuteAt-Game.TotalHours} 小时":""),a);
            case "cp" or "command_power":
                c.CommandPower=Limit(c.CommandPower+Number(1,-100,100,100),0,100);
                return Reply.Yes($"指挥点 {c.CommandPower:0.0}");
        }
        return Reply.No("未知部队指令");
    }
}
