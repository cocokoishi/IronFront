using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    public bool Friendly(Country c,int at) => at>0 && (R(at).Control==c.Tag || Allies(c,Controller(at)) ||
        Agreement(c.Tag,R(at).Control,"access") || HasStation(c,Controller(at),at));

    private readonly record struct Link(double Base,int To,bool Trunk);
    private static readonly Link[][] Roads=Map.Select(p=>p.Adjacent.Select(to=>
        new Link(Math.Max(28,p.Distance(Map[to]))*Map[to].Difficulty*Rivers.Cost(p.Id,to),to,TrunkLines.Joins(p.Id,to))).ToArray()).ToArray();
    private readonly PriorityQueue<int,double> _marchQueue=new();
    private readonly double[] _roadDistance=new double[Map.Length];
    private readonly int[] _trail=new int[Map.Length];
    private readonly HashSet<int> _departures=[];
    private readonly bool[] _marchAccess=new bool[Nations.Count],_localMarch=new bool[Nations.Count];
    private readonly List<int> _openPiers=[];

    // Supply and strategic redeployment may only touch the enemy in
    // their final step. A player's attack can have a chain of objectives.
    public List<int> Route(Country c,int from,int to,bool attack=false,bool embark=true)
        =>TraceRoads(c,from,to,attack,embark,false,null);

    public List<int> CommandRoute(Country c,int from,int to)
    {
        if(from<=0 || from>=Map.Length || to<=0 || to>=Map.Length || !Friendly(c,from))return [];
        if(!c.Hostile(R(to).Control))return Route(c,from,to);
        if(Map[from].Adjacent.Contains(to) && HostileBase(c,Controller(to),from))return [to];
        return TraceRoads(c,from,to,true,true,true,null);
    }

    public List<int> ExtendAttack(Country c,Army unit,int target)
    {
        if(unit.Order!="attack" || unit.Route.Count==0 || !c.Hostile(unit.Theatre) ||
            target<=0 || target>=Map.Length || R(target).Control!=unit.Theatre || unit.Route.Contains(target))return [];
        int last=unit.Route[^1];
        if(R(last).Control!=unit.Theatre && !HostileBase(c,Controller(target),last))return [];
        if(Map[last].Adjacent.Contains(target))return unit.Route.Count<160?[target]:[];
        var blocked=unit.Route.ToHashSet();blocked.Add(unit.At);
        var leg=TraceRoads(c,last,target,true,false,true,blocked);
        return leg.Count+unit.Route.Count<=160?leg:[];
    }

    private List<int> TraceRoads(Country c,int from,int to,bool attack,bool embark,bool depth,HashSet<int>? skip)
    {
        if(from<=0 || to<=0 || from>=Map.Length || to>=Map.Length || from==to)return [];
        if(!Friendly(c,to) && !(attack && c.Hostile(R(to).Control)))return [];
        var costs=_roadDistance;
        var prev=_trail;
        prev[to]=0;
        Array.Fill(costs,double.PositiveInfinity);
        var queue=_marchQueue;queue.Clear();
        queue.Enqueue(from,0);
        costs[from]=0;
        var departures=_departures;departures.Clear();_openPiers.Clear();
        CompileAccess(c,_marchAccess,_localMarch,true);
        bool invasion=attack && c.Hostile(R(to).Control);
        while(queue.TryDequeue(out int i,out double price))
        {
            if(price>costs[i])continue;
            if(i==to)break;
            bool committed=depth && (skip!=null || _holder[i]==_holder[to]);
            foreach(var road in Roads[i])
            {
                int next=road.To;
                if(costs[next]<=price || skip?.Contains(next)==true)continue;
                bool hostile=invasion && (next==to || depth && _holder[next]==_holder[to]);
                if(hostile)
                {
                    if(!committed && !HostileBase(c,_holder[to],i))continue;
                }
                else if(committed || next!=to && !MayPass(c,next,_marchAccess,_localMarch))continue;
                // Once across the border every leg costs time to seize and
                // reorganise. Never use hidden garrison data to pick the axis.
                double cost=price+RoadCost(road)+(hostile && depth?45:0);
                if(cost>=costs[next])continue;
                costs[next]=cost;
                prev[next]=i;
                queue.Enqueue(next,cost);
            }
            if(committed || !embark || !Map[i].Port || R(i).Port<=0 || c.Convoys<2 || c.SeaAccess<.22 || !departures.Add(Oceans.Harbor[i]))continue;
            if(departures.Count==1)
                foreach(var p in Ports)
                    if(R(p.Id).Port>0 && MayPass(c,p.Id,_marchAccess,_localMarch))_openPiers.Add(p.Id);
            foreach(int port in _openPiers)
            {
                if(costs[port]<=price+380)continue;
                double cost=price+SailingKm(c,i,port)*.21+380;
                if(cost>=costs[port])continue;
                costs[port]=cost;prev[port]=i;queue.Enqueue(port,cost);
            }
        }
        if(prev[to]==0)return [];
        var result=new List<int>();
        for(int i=to;i!=from;i=prev[i])result.Add(i);
        result.Reverse();
        return result;
    }

    private double RoadCost(Link road)
    {
        var r=R(road.To);
        return road.Base*(1+r.Damage*.72+r.Resistance*.003)*(1.24-.067*r.Rail);
    }
    public double RoadCost(int from,int to)
    {
        var r=R(to);var p=Map[to];
        return Math.Max(28,Distance(from,to))*p.Difficulty*(1+r.Damage*.72+r.Resistance*.003)*
            (1.24-.067*r.Rail)*Rivers.Cost(from,to);
    }

    public static void ResetOrder(Army a)
    {
        if(a.Retreat!=null)return;
        a.FieldPlan=a.Station=a.ReturnPlan=0;a.Host="";
        a.Order="auto";a.Objective=a.Front=0;
        if(!a.Afloat)a.To=a.Depart=a.Arrive=a.From=a.DepartHour=a.ArriveHour=0;
        a.Executing=false;a.ExecuteAt=0;a.Route.Clear();a.Theatre="";CancelPost(a);
        if(a.Afloat)a.Route.Add(a.To);
    }

    public Result Direct(Country c,int armyId,string instruction,int at=0)
    {
        var a=c.Armies.Find(x=>x.Id==armyId);
        if(a==null)return Result.No("部队不存在或不归当前国家指挥");
        if(instruction=="plan")return MarkPlan(c,[armyId],"advance",at);
        if(instruction=="execute" && a.FieldPlan>0)return Operate(c,a.FieldPlan,"toggle");
        var result=DirectArmy(c,a,instruction,at);
        if(result.Ok){RetireOrders();ReviewContactOrder(a);}
        return result;
    }
    private Result DirectArmy(Country c,Army a,string instruction,int at)
    {
        if(instruction is "hold" or "stop" && a.Convoy is {Beach.Length:>0} lift)
            return ReverseLanding(c,a,lift)?Result.Yes($"部队返航中，预计 {Format(a.Arrive)} 靠港"):
                Result.No("原港或返程航路已被封锁，无法按原路召回");
        if(a.Afloat)return Result.No("部队已经登船，靠港后才能更改调令");
        if(a.Withdrawing(D))return Result.No($"部队正在撤退整编，预计 {Format(a.RegroupUntil)} 可调动");
        if(instruction is "hold" or "auto" or "stop")
        {
            if(instruction=="auto")ResetOrder(a);
            else {ManualOrder(a);a.Order="hold";}
            return Result.Yes(instruction=="auto"?"交还参谋部调度":"保持阵地");
        }
        if(instruction=="execute")
        {
            if(a.Order is not ("plan" or "front"))return Result.No("请先设置前线或进攻计划");
            a.Executing=!a.Executing;
            return Result.Yes(a.Executing?"执行战役计划":"战役计划已暂停");
        }
        if(at<=0 || at>=Map.Length)return Result.No("目标地块不存在");
        bool friendly=Friendly(c,at),hostile=c.Hostile(R(at).Control);
        if(instruction=="move" && !friendly)instruction="attack";
        if(instruction is "attack" or "support" && !hostile)return Result.No("需要先与目标控制国交战");
        if(instruction=="support")
        {
            if(!Map[a.At].Adjacent.Contains(at) || !HostileBase(c,Controller(at),a.At))
                return Result.No("支援部队须在相邻的参战方地块上");
            ManualOrder(a);a.Order="support";a.Objective=at;a.Theatre=R(at).Control;
            a.Executing=true;
            return Result.Yes($"从{At(a.At)}支援对{At(at)}的攻击，攻克后不跟进");
        }
        if(instruction is not ("attack" or "move" or "front" or "plan" or "land"))return Result.No("未知作战命令");
        if(instruction=="land")
        {
            if(!hostile || R(at).Port==0 || !Map[a.At].Port || R(a.At).Port==0 || !HostileBase(c,Controller(at),a.At) || c.Convoys<AssaultHulls(a) || c.Ships<5)
                return Result.No($"需要友方出发港、敌方目标港、舰队及 {AssaultHulls(a)} 艘运输船");
            if(SailingKm(c,a.At,at)>AmphibiousRange(c))
                return Result.No($"超过登陆航程 {AmphibiousRange(c):N0} 千米，请寻找前进港口");
            ResetOrder(a); a.Order="land"; a.Objective=at;a.Theatre=R(at).Control;
            a.Executing=true;a.PlanDay=D;a.ReadyDay=D+Math.Clamp((int)(SailingKm(c,a.At,at)/340)+8,10,65);
            return Result.Yes("海运准备完成日 "+Format(a.ReadyDay));
        }
        if(instruction is "plan" or "front")
        {
            int front=friendly?at:NearestBorder(c,R(at).Control,at);
            if(front==0)return Result.No("两国之间没有可用的陆上前线");
            var path=Route(c,a.At,front);
            if(front!=a.At && path.Count==0)return Result.No("无法抵达前线，请先移动到可达港口");
            ResetOrder(a);
            a.Order=instruction;a.Front=front;a.Objective=at;a.Theatre=friendly?"":R(at).Control;
            a.Route=path;
            return Result.Yes($"设定集结区 {At(front)}，选择执行后转入攻势");
        }
        if(a.At==at)return Result.No("已在目标位置");
        var route=CommandRoute(c,a.At,at);
        if(route.Count==0)
        {
            if(hostile && Map[at].Port && Map[a.At].Port)return DirectArmy(c,a,"land",at);
            return Result.No("没有合法的进军路线，请检查通行权、出击阵地与可用港口");
        }
        // Reissuing the order or changing a distant destination must not
        // teleport a marching column back to the start of the same leg.
        bool ongoing=a.To!=0 && a.To==route[0] && a.ArrivesAt>TotalHours;
        int departed=a.DepartedAt,arrival=a.ArrivesAt;
        ManualOrder(a);
        if(ongoing)
        {
            a.From=a.At;a.To=route[0];a.Depart=departed/24;a.DepartHour=departed%24;
            a.Arrive=arrival/24;a.ArriveHour=arrival%24;
        }
        a.Order=instruction;a.Route=route;
        a.Objective=hostile?route.First(i=>R(i).Control==R(at).Control):at;
        a.Theatre=hostile?R(at).Control:"";a.Executing=true;
        string contact=hostile && a.Objective!=at?$" · 首攻{At(a.Objective)}，逐格推进":"";
        return Result.Yes($"{a.Name} → {At(at)} · 共 {route.Count} 段"+contact);
    }

    public int NearestBorder(Country c,string enemy,int target) =>
        Lands(c.Tag).Where(i=>Map[i].Adjacent.Any(j=>R(j).Control==enemy))
            .MinByOrDefault(i=>Distance(i,target));

    public Result Split(Country c,int id)
    {
        var a=c.Armies.Find(a=>a.Id==id);
        if(a==null || a.Divisions<2 || a.To!=0 || a.Regrouping(D) || InAction(a.Id))return Result.No("至少两个师，且须停止移动");
        var b=Detach(c,a,a.Divisions/2);
        ResetOrder(b);b.Order="hold";
        return Result.Yes($"组建新部队 #{b.Id}");
    }
    public Result Merge(Country c,int first,int second)
    {
        var a=c.Armies.Find(a=>a.Id==first);var b=c.Armies.Find(a=>a.Id==second);
        if(a==null || b==null || a==b || a.At!=b.At || a.Type!=b.Type || a.Design!=b.Design || a.Divisions+b.Divisions>24 || a.To!=0 || b.To!=0 ||
            a.Regrouping(D) || b.Regrouping(D) || InAction(first) || InAction(second))
            return Result.No("部队须同地、同类、停止移动且合计不超过 24 师");
        if(a.Leader!=b.Leader && Commander(c,a) is {} officer && Assigned(c,a.Leader)+b.Divisions>officer.Capacity)
            return Result.No("合并会超出指挥官的带兵上限");
        double prop=b.Divisions/(double)(b.Divisions+a.Divisions);
        double share=b.RequestedCargo/(a.RequestedCargo+b.RequestedCargo);
        a.Issued+=(b.Issued-a.Issued)*share;
        a.Request+=(b.Request-a.Request)*prop;
        a.Stocks+=(b.Stocks-a.Stocks)*prop;
        a.Magazine+=(b.Magazine-a.Magazine)*prop;
        a.LastIssue+=(b.LastIssue-a.LastIssue)*prop;
        a.Supply+=(b.Supply-a.Supply)*prop;
        a.Experience+=(b.Experience-a.Experience)*prop;a.Org+=(b.Org-a.Org)*prop;
        a.BlendEquipment(prop,b.Rifles,b.ArmorFleet,b.MotorPool);
        a.Strength+=(b.Strength-a.Strength)*prop;a.Divisions+=b.Divisions;
        c.Armies.Remove(b);
        return Result.Yes("合并完成");
    }

    private void Rebase(Country c, Army army,int dest,string kind="march")
    {
        int from=army.At;
        if(from==dest || dest<=0)return;
        MarchWear(c,army,from,dest,kind);
        CargoChanged(c);
        army.At=dest;army.LastMoved=D;army.Dig=0;
        if(kind=="march")ReviewContactOrder(army);
        // An ordinary rail transfer across several small cells must not
        // cost more organization than a fighting withdrawal of equal length.
        double fatigue=kind switch
        {
            "return"=>.21,
            "retreat"=>0, // Disorganization is paid on departure.
            "landing"=>.085,
            "advance"=>.033,
            _=>Limit(Distance(from,dest)*.00029*Map[dest].Difficulty*(1.14-.066*R(dest).Rail),.008,.072)
        };
        army.Org=Limit(army.Org-fatigue,.04,1);
        if(army.Route.FirstOrDefault()==dest)army.Route.RemoveAt(0);
        army.From=0;army.Depart=army.Arrive=0;army.To=0;army.DepartHour=army.ArriveHour=0;
        if(army.At==army.Objective && army.Order is "move" or "attack" or "land")
        {
            int next=army.Route.FirstOrDefault();
            if(army.Order=="attack" && next>0 && Map[dest].Adjacent.Contains(next) &&
                (Friendly(c,next) || c.Hostile(army.Theatre) && Controller(next).Tag==army.Theatre))
                army.Objective=next;
            else {ManualOrder(army);army.Order="hold";}
        }
        if(kind=="march" && army.Route.Count==0 && army.Duty=="relief")TakeOverScreen(c,army);
        if(kind=="march" && army.Duty=="recover" && army.Order=="auto" &&
            army.Post==dest && army.Route.Count==0 && c.Hostile(army.Theatre))
            army.Until=D+RecoveryWindow(c);
        if(kind=="march" && !Map[from].Adjacent.Contains(dest))kind="transport";
        S.Movements.Add(new Movement{Id=army.Id,From=from,To=dest,Side=c.Tag,Kind=kind,Start=D,StartHour=Hour,End=D+5});
    }

    private void ReturnForces(Country c)
    {
        foreach(var army in c.Armies)ReturnForce(c,army);
    }
    private void ReturnForce(Country c,Army army)
    {
        if(army.Afloat || army.Retreat!=null || Friendly(c,army.At))return;
        int next=Lands(c.Tag).MinByOrDefault(i=>Distance(army.At,i));
        ResetOrder(army);
        if(next<=0)return;
        // Repatriation follows a truce or the withdrawal of military
        // access. Units remain unavailable while travelling back.
        int days=(int)Math.Ceiling(Distance(army.At,next)/65);
        Rebase(c,army,next,"return");army.RestUntil=Math.Max(army.RestUntil,D+days);
    }
    public int LegHours(Country c,Army unit,int from,int next)
    {
        if(!Map[from].Adjacent.Contains(next))return 24*Math.Clamp(SeaDays(c,unit,from,next),1,95);
        double hours=24*RoadCost(from,next)/Pace(c,unit,next);
        return (int)Math.Ceiling(Math.Clamp(hours,1,95*24));
    }
    public int LegDays(Country c,Army unit,int from,int next)=>(LegHours(c,unit,from,next)+23)/24;

    private void StartMarch(Country c,Army unit,int next)
    {
        int eta=TotalHours+LegHours(c,unit,unit.At,next);
        // The fleet still sails on daily convoy cycles.
        if(unit.Afloat)eta=(eta+23)/24*24;
        unit.To=next;unit.From=unit.At;unit.Depart=D;unit.DepartHour=Hour;
        unit.Arrive=eta/24;unit.ArriveHour=eta%24;
    }
    private void Travel(Country c,bool hourly=false)
    {
        void Reconsider(Army unit,FieldPlan plan,int closed)
        {
            unit.Front=unit.At;unit.To=unit.From=unit.Arrive=unit.Depart=unit.DepartHour=unit.ArriveHour=0;
            unit.Route.Clear();plan.NextReview=D+1;
            plan.Note=$"前往{At(closed)}的道路已中断，明日重新选择阵地。";
        }
        foreach(var a in c.Armies)
        {
            if(a.ExecuteAt>0 && AwaitOrders(c,a))continue;
            if(a.Afloat){if(!hourly)Sail(c,a);continue;}
            if(hourly && (a.To!=0?a.ArrivesAt>TotalHours:a.Order is "auto" or "assist"))continue;
            if(a.Withdrawing(D) || a.RestUntil>D || a.Route.Count==0 && a.To==0)continue;
            if(InAction(a.Id) || Pinned(a.At))continue;
            if(a.FieldPlan>0 && a.To>0 && !Friendly(c,a.To) && FormationPlan(a) is {} blocked)
            {
                Reconsider(a,blocked,a.To);continue;
            }
            if(a.ArrivesAt>TotalHours)continue;
            if(a.To!=0)
            {
                if(Friendly(c,a.To))Rebase(c,a,a.To);
                else if(a.Order is "move" or "attack"){ManualOrder(a);a.Order="hold";}
                else {a.To=a.Depart=a.Arrive=a.DepartHour=a.ArriveHour=0; a.Route.Clear();}
            }
            if(a.Route.Count==0 || a.To!=0)continue;
            int next=a.Route[0];
            if(!Friendly(c,next))
            {
                if(FormationPlan(a) is {} plan)Reconsider(a,plan,next);
                else if(a.Host!="")a.Route.Clear();
                else if(a.Order=="attack" && (R(next).Control!=a.Theatre || !c.Hostile(a.Theatre) || a.Objective!=next))
                {ManualOrder(a);a.Order="hold";}
                else if(!c.Hostile(R(next).Control) || a.Objective!=next)ResetOrder(a);
                continue;
            }
            bool water=!Map[a.At].Adjacent.Contains(next);
            if(water && hourly)continue;
            if(water && !Embark(c,a,next))
            {
                // A convoy shortage can clear as other formations disembark.
                // Keep valid waiting orders, but release stranded AI columns.
                if(a.Order=="auto" && D-a.LastMoved>42 && D%12==0)ResetOrder(a);
                continue;
            }
            StartMarch(c,a,next);
        }
    }
}

internal static class EnumerableExtensions
{
    public static int MinByOrDefault(this IEnumerable<int> ids,Func<int,double> score)
    {
        int best=0;double value=double.MaxValue;
        foreach(int id in ids)
        {
            double cost=score(id);
            if(cost<value){value=cost;best=id;}
        }
        return best;
    }
}

