using System.Text.Json.Serialization;
using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed class FieldPlan
{
    public int Id,Created,Started=-1,Finished=-1,NextReview,ExecuteAt;
    public int Origin,Pivot,Breach,Completed;
    public List<OperationStage> Following=[];
    public int[] Wings=[],Corridor=[];
    public string Tag="",Enemy="",Kind="",Note="";
    public int[] Line=[],Goals=[],Anchors=[];
    public bool Running,ContactLost;
    [JsonIgnore] public bool Offensive=>Kind is "advance" or "thrust";
    [JsonIgnore] public string Mode=>Kind switch
    {
        "advance"=>"全线进攻","thrust"=>"集中突破","border"=>"国境前线","guard"=>"区域防卫",_=>"防御线"
    };
}

public sealed record PlanStatus(int Id,string Tag,string Mode,string Title,string Phase,string Note,
    int[] Line,int[] Goals,int[] Units,int Divisions,int Ready,int Fighting,int Taken,double Preparation,bool Running)
{
    public int[] Detached { get; init; }=[];
    public int Advancing { get; init; }
    public FrontCoverage? Coverage { get; init; }
    // Only the reply to the deployment carries the old-to-new associations.
    public Dictionary<int,int>? SplitFrom { get; init; }
    public int ExecuteAt { get; init; }
    public int Origin { get; init; }
    public int Pivot { get; init; }
    public int[] Wings { get; init; }=[];
    public int[] Corridor { get; init; }=[];
    public int Stage { get; init; }
    public int[][] Following { get; init; }=[];
}

public sealed partial class Simulation
{
    public FieldPlan? FormationPlan(Army army)=>army.FieldPlan==0?null:S.FieldPlans.Find(p=>p.Id==army.FieldPlan);
    public PlanStatus Inspect(FieldPlan p)
    {
        var c=C(p.Tag);
        var force=c.Armies.Where(a=>a.FieldPlan==p.Id).ToArray();
        int[] detached=c.Armies.Where(a=>a.ReturnPlan==p.Id).Select(a=>a.Id).ToArray();
        int size=force.Sum(a=>a.Divisions);
        int ready=force.Where(a=>a.Route.Count==0 && a.To==0 && a.RestUntil<=D && a.Org>=.3 &&
            a.Strength>.08 && !a.Afloat && !a.Withdrawing(D) && !InAction(a.Id)).Sum(a=>a.Divisions);
        int count=0,advancing=0;
        foreach(var a in force)
            if(Encounter(a.Id) is {} action)
            {
                if(action.Unopposed)advancing++;
                else count++;
            }
        int held=p.Goals.Count(i=>Allies(c,Controller(i)));
        string place=p.Kind=="guard"?Map[p.Anchors[0]].DistrictName+(p.Anchors.Length>1?$"等 {p.Anchors.Length} 区":""):
            p.Offensive?GoalLabel(p.Goals):GoalLabel(p.Line);
        double prep=force.Sum(a=>a.Divisions*a.Prepared)/Math.Max(1,size);
        string phase=p.Finished>=0?(held==p.Goals.Length?"达成目标":"计划结束"):
            size==0?"等待归队":p.Running && !c.Hostile(p.Enemy)?"等待开战":p.ExecuteAt>TotalHours?"等待发起":count>0?"交火":advancing>0?"推进中":p.ContactLost?"战线中断":
            p.Running?"执行中":p.Started>=0?"暂停推进":ready<size?"正在集结":p.Offensive?"等待命令":"守备中";
        return new(p.Id,c.Tag,p.Mode,place,phase,p.Note,p.Line,p.Goals,force.Select(u=>u.Id).ToArray(),
            size,ready,count,held,prep,p.Running){Advancing=advancing,Coverage=SpreadLine(p)?Coverage(p):null,Detached=detached,ExecuteAt=p.ExecuteAt,Origin=p.Origin,Pivot=p.Pivot,Wings=p.Wings,Corridor=p.Corridor,
            Stage=p.Completed+1,Following=p.Following.Select(q=>q.Goals).ToArray()};
    }
    private static string GoalLabel(int[] ids)=>ids.Length==0?"":ids[0]==ids[^1]?Map[ids[0]].Name:
        Map[ids[0]].Name+" — "+Map[ids[^1]].Name;

    private void RetireOrders()
    {
        S.FieldPlans.RemoveAll(p=>
        {
            var c=C(p.Tag);
            if(c.Active && c.Armies.Any(u=>u.FieldPlan==p.Id || p.Finished<0 && u.ReturnPlan==p.Id))return false;
            foreach(var u in c.Armies)if(u.ReturnPlan==p.Id)u.ReturnPlan=0;
            return true;
        });
    }
    private static int Spread(int n,int count,int slots)=>count==1?slots/2:
        (int)Math.Round(n*(slots-1.0)/(count-1));

    // Trace an objective only through the chosen opponent. A neutral country
    // or the sea splits a line, even when it would shorten the path.
    public List<int> ObjectiveLine(int start,int end)
    {
        if(start<=0 || end<=0 || start>=Map.Length || end>=Map.Length || Controller(start)!=Controller(end))return [];
        if(start==end)return [start];
        var side=Controller(start);
        var visited=new Dictionary<int,(int from,double distance)>{{start,(0,0)}};
        var queue=new PriorityQueue<int,(double,int)>();
        queue.Enqueue(start,(0,start));
        while(queue.TryDequeue(out int here,out _))
        {
            if(here==end)
            {
                var result=new List<int>();
                for(int i=end;i>0;i=visited[i].from)result.Add(i);
                result.Reverse();return result;
            }
            foreach(int n in Map[here].Adjacent)
            {
                if(Controller(n)!=side)continue;
                double cost=visited[here].distance+Distance(here,n);
                if(visited.TryGetValue(n,out var old) && old.distance<=cost+.001)continue;
                visited[n]=(here,cost);
                queue.Enqueue(n,(cost+Distance(n,end),n));
            }
        }
        return [];
    }

    private List<int> Facing(Country c,Country b)
    {
        var contact=ContactLine(c,b);
        var cells=contact.Where(e=>Friendly(c,e.From) && (!c.Hostile(b.Tag) || HostileBase(c,b,e.From)))
            .Select(e=>e.From).Distinct().ToList();
        if(cells.Count==0 && c.Hostile(b.Tag))
            foreach(var ally in Active.Where(t=>t!=c && Allies(t,c) && t.Hostile(b.Tag)))
                foreach(var e in Border(ally,b))if(!cells.Contains(e.From))cells.Add(e.From);
        return cells;
    }

    // Cover a connected stretch. Pick a near end and a far end across this
    // component, keeping a stable along-front order for station assignment.
    private int[] AutoLine(Country c,Country b,List<int> front,int axis,Army[] columns,bool thrust)
    {
        if(front.Count==0)return [];
        // Avoid gathering a mainland army in an isolated enclave solely
        // because that enclave is a few kilometres closer to the objective.
        int size=columns.Sum(u=>u.Divisions);
        double Price(int target)
        {
            double transport=0;
            foreach(var unit in columns)
            {
                double gap=Distance(unit.At,target);
                if(!Connected(unit.At,target) && Controller(target)==c && Controller(unit.At)==c)
                    gap+=c.Convoys<4?20000:1240;
                transport+=gap*unit.Divisions;
            }
            return Distance(target,axis)+.44*transport/size-R(target).Rail*4;
        }
        int root=front.MinBy(Price);
        int limit=thrust?Math.Max(1,columns.Length/3):Math.Max(3,columns.Length*2+1);
        var selected=new HashSet<int>{root};
        var open=new PriorityQueue<int,(double,int)>();
        open.Enqueue(root,(0,root));
        var set=front.ToHashSet();
        while(open.TryDequeue(out int q,out _) && selected.Count<limit)
        {
            foreach(int n in Map[q].Adjacent)
            {
                if(!set.Contains(n) || !selected.Add(n))continue;
                open.Enqueue(n,(Distance(n,axis),n));
                if(selected.Count>=limit)break;
            }
        }
        int first=selected.MaxBy(i=>Distance(i,root));
        int last=selected.MaxBy(i=>Distance(i,first));
        if(first==last)return [first];
        var path=DefensiveLine(c,first,last);
        if(path.Count==0)return [root];
        return path.Where(i=>HostileBase(c,b,i) || !b.Hostile(c.Tag)).ToArray();
    }

    private static bool Deployable(Country c,Army[] units,int[] ids)=>units.Length>0 &&
        units.Length==ids.Distinct().Count() && c.Active;

    public Result MarkPlan(Country c,int[] ids,string kind,int start,int end=0,string enemy="",int[]? areas=null,bool expand=false,
        Dictionary<int,int>? splitFrom=null,int origin=0)
    {
        if(kind is not ("advance" or "thrust" or "border" or "line" or "guard"))return Result.No("未知战役计划");
        var group=c.Armies.Where(a=>ids.Contains(a.Id)).ToArray();
        if(!Deployable(c,group,ids))return Result.No("请选择本国现役部队");
        if(group.Any(a=>a.Withdrawing(D)))return Result.No("编组内有部队正在撤退整编，暂时无法调动");
        if(group.Any(a=>a.Afloat))return Result.No("乘船部队尚未抵达集结港");
        if(group.Any(a=>InAction(a.Id)))return Result.No("交战中的部队须先脱离战斗");
        var draft=new FieldPlan{Id=S.NextFieldPlan,Tag=c.Tag,Created=D,Kind=kind};
        bool keepPosts=false;
        if(kind=="guard")
        {
            var sites=areas??[start];
            if(sites.Length==0 || sites.Any(i=>i<=0 || i>=Map.Length || Controller(i)!=c))
                return Result.No("请选择本国控制的陆地作为守备区");
            draft.Anchors=sites.DistinctBy(i=>Map[i].District).ToArray();
            draft.Line=GuardSites(c,draft.Anchors,group.Length);
        }
        else if(kind=="line")
        {
            draft.Line=DefensiveLine(c,start,end).ToArray();
            if(draft.Line.Length<2)return Result.No("请指定两个不同且由陆路连通的友方地块");
        }
        else
        {
            if(kind=="border")
            {
                if(!S.Countries.TryGetValue(enemy,out var rival) || !rival.Active)return Result.No("请选择邻国");
                if(start>0)draft.Anchors=end>0?[start,end]:[start];
                else start=rival.Capital;
            }
            if(start<=0 || start>=Map.Length)return Result.No("请指定目标地块");
            var other=kind=="border"?C(enemy):Controller(start);
            if(!other.Active || other==c || Allies(c,other))return Result.No("请在其他非盟国领土上标记方向");
            draft.Enemy=other.Tag;
            var fronts=Facing(c,other);
            if(fronts.Count==0)return Result.No("没有相接的陆上战线，请先取得桥头堡或盟友支援");
            if(draft.Offensive)
            {
                draft.Goals=ObjectiveLine(start,end>0?end:start).ToArray();
                if(draft.Goals.Length==0 || draft.Goals.Length>96)return Result.No("目标线必须在同一政权的连通陆地上，最多 96 格");
            }
            // A user-drawn assembly line remains the point of departure. It
            // is not erased when an objective is added behind the frontier.
            var prior=FormationPlan(group[0]);
            if(kind=="border" && draft.Anchors.Length!=0)
            {
                draft.Line=SectorCells(c,other,fronts,start,end,false);
                if(draft.Line.Length==0)return Result.No("所选两端不在同一段陆地边界，原部署已保留");
            }
            else if(draft.Offensive && prior!=null && prior.Kind!="guard" && (prior.Enemy=="" || prior.Enemy==other.Tag) && group.All(a=>a.FieldPlan==prior.Id) &&
                prior.Finished<0 && !prior.Running && prior.Line.All(i=>Friendly(c,i)))
            {
                draft.Line=[..prior.Line];keepPosts=true;
                if(prior.Kind=="border" && prior.Enemy==other.Tag && prior.Anchors.Length==2)
                    draft.Anchors=[prior.Line[0],prior.Line[^1]];
            }
            else
            {
                int axis=draft.Offensive?draft.Goals[draft.Goals.Length/2]:start;
                draft.Line=AutoLine(c,other,fronts,axis,group,kind=="thrust");
            }
            if(kind=="thrust" && !StageBreakthrough(c,other,group,fronts,draft,origin,prior,ref keepPosts))
                return Result.No("该出发地与目标之间没有可突破的接触线，原计划已保留");
            if(draft.Line.Length==0)return Result.No("无法沿接触线部署");
            if(draft.Goals.Length>1 && Distance(draft.Line[0],draft.Goals[0])+Distance(draft.Line[^1],draft.Goals[^1])>
                Distance(draft.Line[0],draft.Goals[^1])+Distance(draft.Line[^1],draft.Goals[0]))
                Array.Reverse(draft.Goals);
        }
        int west=draft.Line[0],east=draft.Line[^1];
        group=group.OrderBy(u=>Distance(u.At,west)-Distance(u.At,east)).ThenBy(u=>u.Id).ToArray();
        bool spread=expand && kind is "border" or "line";
        var columns=DeploymentColumns(group,spread?draft.Line.Length:0);
        int[]? stations=kind=="thrust" && !keepPosts?BreakthroughPosts(draft,columns):null;
        for(int n=0;n<columns.Length;n++)
        {
            var u=columns[n].Unit;
            int priorSeat=keepPosts?Array.IndexOf(draft.Line,u.Front):-1;
            int index=priorSeat>=0?priorSeat:Spread(n,columns.Length,draft.Line.Length);
            int destination=stations?[n]??draft.Line[index];
            int rank=keepPosts && draft.Line.Length>=columns.Length && draft.Line.Length>1?Spread(index,draft.Line.Length,draft.Goals.Length):
                draft.Offensive?Spread(n,columns.Length,draft.Goals.Length):0;
            int goal=draft.Offensive?draft.Goals[rank]:destination;
            if(!SetAssembly(c,u,draft,destination,goal))
                return Result.No($"#{columns[n].Parent.Id} 无法到达{At(destination)}，未修改原命令");
            if(draft.Wings.Contains(destination))u.Order="front";
        }
        // Redrawing the entire formation also moves its recall point.
        // A partial selection leaves the parent plan with its own reserves.
        var previous=group.Where(u=>u.FieldPlan>0).Select(u=>u.FieldPlan).ToHashSet();
        if(previous.Count>0)
        {
            foreach(var u in c.Armies)
                if(u.FieldPlan>0 && !ids.Contains(u.Id))previous.Remove(u.FieldPlan);
            foreach(var detached in c.Armies)if(previous.Contains(detached.ReturnPlan))detached.ReturnPlan=draft.Id;
            ReplaceOpeningOrders(c,draft,previous);
        }
        ApplyColumns(c,columns);
        if(splitFrom!=null)
            foreach(var col in columns)if(!col.Original)splitFrom[col.Unit.Id]=col.Parent.Id;
        S.NextFieldPlan++;S.FieldPlans.Add(draft);
        RetireOrders();
        draft.Note=kind=="guard"?GuardNote(draft):kind=="thrust"?$"从{At(draft.Pivot)}集中突破，侧翼部队掩护推进。":draft.Offensive?"先行集结，再执行进攻。目标未开战时仅部署到边境。":"抵达后就地构筑阵地。";
        string force=expand?$"{columns.Length} 个编组 / {columns.Sum(t=>t.Unit.Divisions)} 师":$"{columns.Length} 军";
        return Result.Yes($"计划 #{draft.Id} · {draft.Mode} · {force} · {Inspect(draft).Title}");
    }

    public Result Operate(Country c,int id,string action)
    {
        return OperateMany(c,[id],action);
    }
    public Result OperateMany(Country c,int[] ids,string action)
    {
        if(ids.Length==0)return Result.No("请选择进攻计划");
        if(action is not ("run" or "dawn" or "pause" or "toggle" or "erase"))return Result.No("计划可用 run / dawn / pause / toggle / erase");
        var orders=new List<(FieldPlan plan,Army[] force)>();
        foreach(int id in ids.Distinct())
        {
            var plan=S.FieldPlans.Find(p=>p.Id==id && p.Tag==c.Tag);
            if(plan==null)return Result.No($"未找到本国计划 #{id}");
            var troops=c.Armies.Where(u=>u.FieldPlan==id).ToArray();
            if(action!="erase")
            {
                if(troops.Length==0)return Result.No($"计划 #{id} 的部队均在手操，请先归队");
                if(!plan.Offensive)return Result.No($"计划 #{id} 是防御部署，请先标绘进攻目标");
                if(plan.Finished>=0)return Result.No($"计划 #{id} 已结束，请重新标绘");
                if(action=="dawn" && plan.Running && plan.ExecuteAt==0)return Result.No($"请先暂停正在执行的计划 #{id}");
            }
            orders.Add((plan,troops));
        }
        // Validate the entire roster before changing a single clock.
        bool toggle=action=="toggle";
        if(toggle)action=orders.All(o=>o.plan.Running)?"pause":"run";
        if(orders.Count==1)return SignalPlan(c,orders[0].plan,orders[0].force,action);
        foreach(var (plan,troops) in orders)
        {
            if(toggle && action=="run" && plan.Running)continue; // keep a scheduled H-hour
            SignalPlan(c,plan,troops,action);
        }
        string verb=action switch {"pause"=>"暂停","dawn"=>"约定各目标当地黎明发起","erase"=>"撤销",_=>"开始执行"};
        return Result.Yes($"{orders.Count} 份计划 · {verb}");
    }

    private Result SignalPlan(Country c,FieldPlan plan,Army[] units,string action)
    {
        int id=plan.Id;
        if(action=="erase")
        {
            foreach(var u in units){ResetOrder(u);u.Order="hold";ReviewContactOrder(u);}
            foreach(var u in c.Armies)if(u.ReturnPlan==id)u.ReturnPlan=0;
            S.FieldPlans.Remove(plan);
            return Result.Yes("已撤销计划，各军就地驻守");
        }
        bool go=action is "run" or "dawn";
        plan.Running=go;plan.ContactLost=false;plan.NextReview=D;
        plan.ExecuteAt=action=="dawn"?TotalHours+ToDawn(plan.Goals[plan.Goals.Length/2]):0;
        if(go && plan.Started<0)plan.Started=D;
        foreach(var u in units)u.Executing=go && u.Order=="plan";
        if(!go)
        {
            foreach(var u in units)
            {
                // A pause stops the offensive. Columns already marching
                // finish their current friendly leg rather than losing time.
                if(u.Afloat || u.To!=0 && Friendly(c,u.To)){u.Route=[u.To];u.Front=u.To;continue;}
                u.Route.Clear();u.To=u.From=u.Arrive=u.Depart=u.DepartHour=u.ArriveHour=0;
                u.Front=u.At;
            }
            foreach(var e in S.Battles.Where(e=>units.Any(u=>u.Id==e.Lead)).ToArray())
                Record(e,"cancel","暂停战役计划");
        }
        plan.Note=!go?"暂停推进，在途部队完成当前路段后整顿":!c.Hostile(plan.Enemy)?"等待开战，不会自动宣战":"执行推进，部队将自行跟随前线";
        if(plan.ExecuteAt>0)plan.Note=$"预定 {AtHour(plan.ExecuteAt)} 发起，未开战时只集结。";
        return Result.Yes($"计划 #{plan.Id} · {plan.Note}");
    }

    private void GuidePlans(bool prompt=false)
    {
        if(S.FieldPlans.Count==0)return;
        RetireOrders();
        foreach(var plan in S.FieldPlans)
        {
            if(plan.Finished>=0 || prompt && (!plan.Running || plan.NextReview>D))continue;
            var c=C(plan.Tag);
            // Recheck promptly after a breakthrough instead of pointing a
            // column at an already occupied objective for another pulse.
            if(plan.NextReview>D && (!plan.Running || !c.Armies.Any(u=>u.FieldPlan==plan.Id && u.Order=="plan" &&
                (u.LastMoved==D-1 && u.At!=u.Front || u.Objective<=0 || Controller(u.Objective).Tag!=plan.Enemy))))continue;
            plan.NextReview=D+3;
            plan.ContactLost=false;
            var units=c.Armies.Where(u=>u.FieldPlan==plan.Id).ToArray();
            if(units.Length==0)continue;
            if(plan.Kind=="guard"){ReviewGuard(c,plan,units);continue;}
            bool war=plan.Enemy!="" && c.Hostile(plan.Enemy);
            var other=plan.Enemy==""?null:C(plan.Enemy);
            ShiftObjectives(c,plan);
            int[] open=plan.Offensive?plan.Goals.Where(i=>Controller(i)==other).ToArray():[];
            if(plan.Offensive && (other==null || !other.Active || open.Length==0 || Allies(c,other)))
            {
                plan.Finished=D;plan.Running=false;plan.ExecuteAt=0;
                foreach(var u in c.Armies)if(u.ReturnPlan==plan.Id)u.ReturnPlan=0;
                plan.Note=plan.Goals.All(i=>Allies(c,Controller(i)))?"已控制全部目标":"目标方或领土控制发生改变，终止推进";
                foreach(var u in units)
                {
                    if(u.Afloat){u.Executing=false;u.Route=[u.To];u.Front=u.To;continue;}
                    u.Executing=false;u.Front=u.At;u.Route.Clear();
                    u.To=u.From=u.Depart=u.Arrive=0;
                }
                continue;
            }
            if(plan.Started>=0 && !plan.Running)continue;
            bool advance=plan.Running && war;
            bool dynamic=advance || plan.Kind=="border" && war;
            List<int>? contact=null;
            if(dynamic)
            {
                contact=Facing(c,other!);
                if(advance && plan.Wings.Length!=0)
                {
                    WatchFlanks(c,units.Where(u=>u.Order=="front").ToArray(),contact);
                    units=units.Where(u=>u.Order=="plan").ToArray();
                    if(units.Length==0){plan.Note="主攻部队不在队列中，防线继续驻守。";plan.ContactLost=true;continue;}
                }
                if(advance)
                {
                    contact=AdvanceSector(c,other!,plan,units,contact,open);
                    if(contact.Count>0)plan.Line=[..contact];
                }
                else if(plan.Kind=="border" && plan.Anchors.Length>0)
                {
                    contact=[..SectorCells(c,other!,contact,plan.Anchors[0],plan.Anchors.ElementAtOrDefault(1),true)];
                    if(contact.Count>0)plan.Line=[..contact];
                }
                if(contact.Count==0){plan.ContactLost=true;plan.Note="未发现可通行的前线，计划待命";continue;}
            }
            var (gaps,shortfall)=dynamic?FillVacancies(c,plan,units,contact!):(0,0);
            int orders=0,blocked=0,shortages=0,screens=0;
            var used=new Dictionary<int,int>();
            foreach(var u in units)
            {
                bool locked=InAction(u.Id) || Pinned(u.At) || u.RestUntil>D;
                int destination=u.Route.LastOrDefault(u.At);
                if(locked || u.To!=0 || u.Route.Count>0 || dynamic && contact!.Contains(u.At))
                    used[destination]=used.GetValueOrDefault(destination)+u.Divisions;
            }
            foreach(var u in units)
            {
                if(plan.Offensive && (u.Objective<=0 || Controller(u.Objective)!=other))
                    u.Objective=open.MinBy(i=>Distance(u.At,i));
                if(advance && contact!.Contains(u.At) && !FacesObjective(u.At,u.Objective))
                    u.Objective=open.Where(i=>FacesObjective(u.At,i)).MinBy(i=>Distance(u.At,i));
                if(InAction(u.Id) || u.RestUntil>D || u.To!=0 || Pinned(u.At) || u.Afloat || u.Withdrawing(D))continue;
                if(u.Route.Count>0)
                {
                    if(u.Route.All(i=>Friendly(c,i)))continue;
                    u.Route.Clear();
                }
                int station=u.Station;
                List<int>? approach=null;
                if(dynamic)
                {
                    if(contact!.Contains(u.At))
                    {
                        // Don't let a neighbouring country's open front pull a
                        // spearhead off the axis it was explicitly given.
                        bool echelon=plan.Kind=="thrust" && !Mobile(u) && plan.Corridor.Contains(u.At) &&
                            used.GetValueOrDefault(u.At)<=4;
                        if(!advance || echelon || Distance(u.At,u.Objective)<=contact.Min(i=>Distance(i,u.Objective))+170)
                        {u.Front=u.At;continue;}
                    }
                    if(advance && ScreenRequired(c,u,plan.Id) &&
                        (plan.Kind!="thrust" || plan.Corridor.Length<=1 || CriticalPost(c,plan,u.At) || ValuablePost(u.At)) && units.Any(v=>v!=u && contact.Contains(v.At) &&
                        Distance(v.At,u.Objective)<Distance(u.At,u.Objective)))
                    {
                        u.Front=u.At;screens++;continue;
                    }
                    approach=ReachPost(c,u,plan,contact,used,out bool shortage);
                    if(approach.Count==0 && shortage && plan.Kind=="thrust")
                    {
                        int present=used.GetValueOrDefault(u.At);
                        approach=DisperseTrains(c,plan,u,present);
                        if(approach.Count!=0)used[u.At]=present-u.Divisions;
                    }
                    if(approach.Count==0)
                    {
                        if(shortage)shortages++;else blocked++;
                        continue;
                    }
                    station=approach[^1];
                }
                else if(!Friendly(c,station))
                {
                    int next=plan.Line.Where(i=>Friendly(c,i)).MinByOrDefault(i=>Distance(u.Station,i));
                    if(next==0){blocked++;continue;}
                    station=next;
                }
                if(station==u.At)continue;
                var route=approach??Route(c,u.At,station);
                if(route.Count==0){blocked++;continue;}
                u.Front=station;u.Route=route;
                used[station]=used.GetValueOrDefault(station)+u.Divisions;orders++;
            }
            var stalled=advance?units.ToLookup(u=>CheckAdvance(c,u)):null;
            if(stalled!=null && stalled.Contains(Delay.CutOff))
                plan.Note=$"{stalled[Delay.CutOff].Count()} 军的后路已断，受困部队暂停进攻。请打通补给线。";
            else if(stalled!=null && stalled.Contains(Delay.Guard))
            {
                int road=ExposedRoad(c,stalled[Delay.Guard].First().At);
                plan.Note=$"前锋仅余一条退路，等待友军守住{At(road)}。";
            }
            else if(stalled!=null && (stalled.Contains(Delay.Supply) || stalled.Contains(Delay.Shells)))
                plan.Note=stalled.Contains(Delay.Shells)?"弹药余量过低，请检查军工配额和前线运力。":"前锋正在等待补给，请检查前线运力与库存。";
            else if(stalled!=null && stalled.Contains(Delay.Rest))
                plan.Note=$"{stalled[Delay.Rest].Count()} 军暂停进攻，等待补充兵员、装备和恢复组织度。";
            else if(blocked>0)plan.Note=$"{blocked} 军无法到达集结位置，请检查通行权和沿线战斗。";
            else if(shortages>0)plan.Note=$"{shortages} 军等待前线运力恢复，请检查沿途铁路和补给。";
            else if(shortfall>0)plan.Note=(gaps>0?$"已派 {gaps} 军补位。":"")+$"{shortfall} 处空缺受运力限制，暂缓派兵。";
            else if(gaps>0)plan.Note=$"{gaps} 军正沿友方道路前往战线空隙。";
            else if(screens>0)plan.Note=$"{screens} 军留守侧翼，前锋继续向目标推进。";
            else if(plan.Running && !war)plan.Note="尚未开战，部队只集结到边境";
            else if(plan.ExecuteAt>TotalHours)plan.Note=$"等待 {AtHour(plan.ExecuteAt)} 同步发起。";
            else if(advance)plan.Note=orders>0?$"{orders} 支部队调整出发阵地":"按目标方向推进，疲惫的部队就地休整";
            else plan.Note=plan.Offensive?"集结后等待执行命令":"就地防守，修筑野战工事";
        }
    }

    public Result Waypoint(Country c,int[] ids,int point)
    {
        var units=c.Armies.Where(a=>ids.Contains(a.Id)).ToArray();
        if(!Deployable(c,units,ids) || point<=0 || point>=Map.Length)return Result.No("部队或路径点无效");
        var changes=new List<Army>();
        foreach(var u in units)
        {
            if(u.Order=="attack" && u.Route.Count>0 && !u.Afloat && !u.Withdrawing(D))
            {
                // A player may extend a live assault. Preserve the current
                // objective, contact, H-hour and approach until it falls.
                var extra=ExtendAttack(c,u,point);
                if(extra.Count==0 || InAction(u.Id) && Encounter(u.Id)?.Attacking(u.Id)!=true)
                    return Result.No($"{u.Name} 无法沿同一交战方的陆路继续进攻，请避开已排入队列的地块");
                var next=u.Draft();next.Route.AddRange(extra);changes.Add(next);
                continue;
            }
            if(u.Afloat || u.Withdrawing(D) || InAction(u.Id) || u.Route.Count>0 && u.Order!="move")
                return Result.No($"{u.Name} 已在交战或正在执行其他任务，无法追加路线");
            int from=u.Route.LastOrDefault(u.At);
            if(from==point)return Result.No("该地已是路线终点");
            bool attack=c.Hostile(Controller(point).Tag);
            var suffix=CommandRoute(c,from,point);
            if(suffix.Count==0)return Result.No($"{u.Name} 无法从{At(from)}到达{At(point)}，保留原路线");
            var order=u.Draft();
            if(order.Route.Count==0)ManualOrder(order);
            order.Route.AddRange(suffix);
            order.Objective=attack?suffix.First(i=>Controller(i)==Controller(point)):point;
            order.Order=attack?"attack":"move";order.Executing=order.ExecuteAt==0;
            order.Theatre=attack?Controller(point).Tag:"";
            changes.Add(order);
        }
        for(int n=0;n<units.Length;n++)units[n].Accept(changes[n]);
        RetireOrders();
        return Result.Yes($"追加路径点 · {At(point)}，共 {units.Length} 支部队");
    }
}

public sealed partial class Desk
{
    private Reply PlanDesk(string verb)
    {
        if(verb=="plans")
        {
            var owner=Arg(1)==""?Me:NationAt(1);
            if(!Game.SharesGround(owner))return Reply.No("无法取得对方的战役计划");
            var plans=S.FieldPlans.Where(p=>p.Tag==owner.Tag).Select(Game.Inspect).Where(p=>p.Units.Length+p.Detached.Length>0).ToArray();
            return Reply.Yes(plans.Length==0?"没有已部署的战役计划":string.Join("\n",plans.Select(p=>
                $"#{p.Id} {p.Title}  {p.Mode}  {p.Phase}   就绪 {p.Ready}/{p.Divisions} 师   准备 {p.Preparation:P0}"+
                (p.Stage>1 || p.Following.Length>0?$"   第 {p.Stage}/{p.Stage+p.Following.Length} 段":"")+
                (p.Following.Length==0?"":"   后续 "+string.Join(" → ",p.Following.Select(stage=>Map[stage[0]].Name)))+
                (p.Pivot==0?"":$"   突破口 {Map[p.Pivot].Name}")+
                (p.Coverage is {} posts?"   "+posts.Status:"")+
                (p.Detached.Length==0?"":$"   手操 {string.Join(',',p.Detached)}")+
                (p.Goals.Length==0?"":$"   目标 {p.Taken}/{p.Goals.Length}")+$"\n{p.Note}")),plans);
        }
        if(verb=="operation")
        {
            var input=Arg(1).Replace('，',',').Split(',');
            var list=new int[input.Length];
            for(int i=0;i<input.Length;i++)
                if(!int.TryParse(input[i].TrimStart('#','@'),out list[i]) || list[i]<=0)return Reply.No("请用逗号分隔计划号");
            return Game.OperateMany(Me,list,One(2,"run","dawn","pause","erase","toggle"));
        }
        var ids=ListOfUnits(1);
        if(verb=="rejoin")return Game.Attach(Me,ids,Arg(2)==""?0:Number(2,1));
        if(verb=="borderplan")return Game.MarkPlan(Me,ids,"border",Arg(3)==""?0:Loc(3),Arg(4)==""?0:Loc(4),NationAt(2).Tag);
        if(verb=="guardarea")return Game.MarkPlan(Me,ids,"guard",0,areas:_args.Skip(2).Select((_,i)=>Loc(i+2)).ToArray());
        if(verb=="waypoint")return Game.Waypoint(Me,ids,Loc(2));
        if(verb=="axis")return Game.MarkPlan(Me,ids,"thrust",Loc(3),Arg(4)==""?0:Loc(4),origin:Loc(2));
        return Game.MarkPlan(Me,ids,verb=="thrust"?"thrust":"advance",Loc(2),Arg(3)==""?0:Loc(3));
    }
}

