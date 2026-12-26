using static IronFront.Core.Catalog;

namespace IronFront.Core;

// An order is kept until the next staff review. It records what the staff
// knew when it drew the line. Occupation, readiness and permissions are
// checked again when the columns receive the signal to move.
public sealed class ArmyFront
{
    public int Drawn,Anchor,Goal,Ready,Strength;
    public int[] Line=[],Units=[];
    public string Task="";
    public List<AxisOrder> Orders=[];
}

public sealed class AxisOrder
{
    public int Lead,From,To,Start,Battle;
    public bool Counter;
    public int[] Support=[];
    public string State="queued",Reason="";
}

public sealed partial class Engagement
{
    // Null is an independent action. An empty array is a planned solo
    // attack. Direct player support orders still take priority.
    public int[]? AssignedSupport;
}

public sealed partial class Simulation
{
    private bool DirectsFronts(Country c)=>AI(c) || !c.Auto && c.Decisions.Contains("delegate");

    // Build separate connected frontages, including actual bridgeheads.
    // The same contact graph is used by the player's border tool.
    private void PlotFronts(War war,Country side,Country foe,List<Edge> edges)
    {
        var plan=war.For(side.Tag);
        var fronts=plan.Fronts;
        fronts.Clear();plan.NextSignal=-1;
        if(!DirectsFronts(side) || edges.Count==0)return;
        ClosePocket(war,side,foe,edges);
        var fields=edges.Select(e=>e.From).Distinct().Where(i=>HostileBase(side,foe,i)).ToArray();
        var unassigned=fields.ToHashSet();
        var sections=new Dictionary<int,ArmyFront>();
        foreach(int start in fields)
        {
            if(!unassigned.Contains(start))continue;
            var line=ConnectedFront(unassigned,start,side,foe);
            var front=new ArmyFront{Line=line,Drawn=TotalHours};
            foreach(int at in line){unassigned.Remove(at);sections.Add(at,front);}
            fronts.Add(front);
        }
        var columns=side.Armies.Where(u=>u.Theatre==foe.Tag && u.Order=="auto" &&
            !u.Afloat && u.Retreat==null && u.FieldPlan==0).ToLookup(u=>
        {
            int post=u.Route.LastOrDefault(u.At);
            return sections.GetValueOrDefault(post)??sections.GetValueOrDefault(u.Front);
        });
        var pressure=new Dictionary<int,double>();
        foreach(var front in fronts)
        {
            var corps=columns[front];
            front.Units=corps.Select(u=>u.Id).ToArray();
            foreach(var u in corps)
            {
                front.Strength+=u.Divisions;
                if(!StandingGuard(u) || u.RestUntil>D || !FreshColumn(u) || Pinned(u.At) ||
                    sections.GetValueOrDefault(u.At)!=front)continue;
                if(!Posted(u,D))front.Ready+=u.Divisions;
                pressure[u.At]=pressure.GetValueOrDefault(u.At)+u.Divisions*(Posted(u,D)?.3:1);
            }
            bool main=plan.Active && sections.GetValueOrDefault(plan.Staging)==front;
            front.Task=main?(plan.Advancing?"主攻":"集结"):side.Posture=="hold"?"固守":
                front.Ready==0?"整补":"掩护";
            if(main){front.Anchor=plan.Staging;front.Goal=plan.Goal;continue;}
            // A secondary sector concentrates on an adjacent road, a
            // railhead or a counterattack. A remote capital across water
            // gives this force no reason to leave its own front.
            double best=double.NegativeInfinity;
            foreach(int at in front.Line)
            {
                double mass=pressure.GetValueOrDefault(at);
                foreach(int n in Map[at].Adjacent)mass+=pressure.GetValueOrDefault(n)*.36;
                foreach(int target in Map[at].Adjacent)
                {
                    if(Controller(target)!=foe)continue;
                    double gain=Distance(at,foe.Capital)-Distance(target,foe.Capital);
                    double score=Math.Min(12,mass)*2+Map[target].Value+R(target).Rail+
                        (R(target).Owner==side.Tag?12:0)+(side.Priority==target?35:0)+
                        Math.Clamp(gain/17,-5,5)-FortCover(at,target)*2.7-Rivers.Cost(at,target);
                    if(score<=best)continue;
                    best=score;front.Anchor=at;front.Goal=target;
                }
            }
        }
        fronts.RemoveAll(f=>f.Anchor==0 || f.Strength==0);
    }

    private void AssembleWave(Country side,Country foe,Offensive plan)
    {
        // Resolve competing requests before giving any signal. Every lead
        // remains on its assigned axis. Supporting fire can be lent once.
        var booked=new HashSet<int>();
        foreach(var f in plan.Fronts)foreach(var o in f.Orders)booked.Add(o.Lead);
        foreach(var front in plan.Fronts)
        {
            if(front.Orders.Count==0)continue;
            int objective=front.Task is "集结" or "主攻"?front.Goal:front.Orders[0].To;
            if(front.Task is not ("主攻" or "集结"))
            {
                front.Goal=objective;front.Anchor=front.Orders[0].From;
                front.Task=front.Orders[0].Counter?"反击":front.Orders.Count>1?"推进":"突击";
            }
            // All axes in this operation receive the same reference time.
            // Immediate counterattacks protect lost positions even at night.
            int wait=Daylight(objective)?0:ToDawn(objective);
            foreach(var axis in front.Orders)
            {
                axis.Start=TotalHours+(axis.Counter?0:wait);
                var support=new List<int>();
                foreach(var u in side.Armies)
                {
                    if(booked.Contains(u.Id) || u.Theatre!=foe.Tag || u.Order!="auto" || u.FieldPlan>0 ||
                        !Map[axis.To].Adjacent.Contains(u.At) || !CanPush(u,D) || u.Stance=="cautious" ||
                        InTransit(u) || u.Regrouping(D) || u.Org<=.37 || u.LastCombat==D || u.FireDays<.18 ||
                        Posted(u,D) || Pinned(u.At) || InAction(u.Id) || !HostileBase(side,foe,u.At) ||
                        u.At!=axis.From && Map[u.At].Value>=6 && R(u.At).Owner==side.Tag)continue;
                    booked.Add(u.Id);support.Add(u.Id);
                }
                axis.Support=[..support];
            }
        }
    }

    private void ReceiveOrders()
    {
        foreach(var w in S.Wars)
        {
            if(!w.Active)continue;
            if(w.PlanA.NextSignal>=0 && w.PlanA.NextSignal<=TotalHours)Signal(w,C(w.A),C(w.B));
            if(w.PlanB.NextSignal>=0 && w.PlanB.NextSignal<=TotalHours)Signal(w,C(w.B),C(w.A));
        }
    }

    private void Signal(War war,Country side,Country foe)
    {
        var plan=war.For(side.Tag);
        plan.NextSignal=-1;
        HashSet<int>? tasked=null;
        foreach(var front in plan.Fronts)
        foreach(var axis in front.Orders)
        {
            if(axis.State!="queued")continue;
            if(axis.Start>TotalHours)
            {
                if(plan.NextSignal<0 || axis.Start<plan.NextSignal)plan.NextSignal=axis.Start;
                continue;
            }
            void Cancel(string why){axis.State="cancel";axis.Reason=why;}
            var lead=FieldArmy(side,axis.Lead);
            if(!DirectsFronts(side) || !side.Hostile(foe.Tag) || AI(side) && side.Posture=="hold" && !axis.Counter)
            {Cancel("指挥权或作战方针改变");continue;}
            if(lead==null || lead.Order!="auto" || lead.At!=axis.From || InTransit(lead) ||
                lead.Theatre!=foe.Tag || lead.FieldPlan!=0 || Posted(lead,D) || lead.Withdrawing(D) ||
                !CanPush(lead,D) || lead.Strength<.17 || lead.Usable<.23 || lead.Org<.26 || lead.FireDays<.18)
            {Cancel("主攻部队不在位或需要补充");continue;}
            if(Controller(axis.To)!=foe || !front.Line.Contains(axis.From) || Pinned(axis.To) ||
                InAction(lead.Id) || !MayLead(side,lead,foe,axis.To))
            {Cancel("战线已变或部队受到牵制");continue;}
            if(ProtectApproach(side,lead,axis.To) is {} change){Cancel(change);continue;}
            // Recheck actual frontage, cover and weapons at H-hour.
            // An intervening manual order may have removed a whole flank.
            if(!FieldAssessment(war,side,foe,new(axis.From,axis.To),lead,axis.Counter,
                support:axis.Support))
            {Cancel("协同火力不足，停止本次攻击");continue;}
            var action=Begin(war,side,foe,axis.From,axis.To,lead,false);
            action.AssignedSupport=axis.Support;
            axis.State="active";axis.Battle=action.Id;
            if(Mobile(lead) && side!=Player && AI(side) && _holder[lead.At]==side)
                CoverDeparture(side,foe,plan,lead,axis.To,ref tasked);
        }
    }

    private static void ClearFronts(War war)
    {
        war.PlanA.Fronts.Clear();war.PlanA.NextSignal=-1;
        war.PlanB.Fronts.Clear();war.PlanB.NextSignal=-1;
    }
}

public sealed partial class Simulation
{
    public string OrderState(AxisOrder order)=>order.State switch
    {
        "queued"=>"待发","active"=>S.Battles.Find(e=>e.Id==order.Battle) switch
        {
            {Unopposed:true}=>"推进",{Unopposed:false}=>"交战",_=>"执行中"
        },
        "taken"=>"占领","repelled"=>"受阻",_=>"取消"
    };

    public string FrontPhase(ArmyFront f)
    {
        int fighting=0,moving=0,queued=0,first=int.MaxValue,taken=0;
        foreach(var order in f.Orders)
        {
            if(order.State=="queued"){queued++;first=Math.Min(first,order.Start);}
            else if(order.State=="taken")taken++;
            else if(order.State=="active" && S.Battles.Find(e=>e.Id==order.Battle) is {} battle)
            {
                if(battle.Unopposed)moving++;
                else fighting++;
            }
        }
        if(fighting+moving>0)
        {
            var parts=new List<string>(3);
            if(fighting>0)parts.Add($"交战 {fighting}");
            if(moving>0)parts.Add($"推进 {moving}");
            if(queued>0)parts.Add($"待发 {queued}");
            return string.Join(" · ",parts);
        }
        if(queued>0)return "待发 "+AtHour(first);
        if(taken>0)return $"占领 {taken} 格";
        return f.Orders.Count>0?"重新评估":f.Task;
    }

    public string DescribeFront(ArmyFront f)
    {
        string phase=FrontPhase(f);
        return $"{At(f.Anchor)} → {At(f.Goal)}   {f.Task}"+(phase==f.Task?"":" · "+phase)+
            $"   战线 {f.Line.Length} 格   就绪 {f.Ready}/{f.Strength} 师"+
            string.Concat(f.Orders.Select(o=>$"\n  #{o.Lead}  {At(o.From)} → {At(o.To)}  {OrderState(o)}"+
                (o.Support.Length>0?$"  支援 {string.Join(',',o.Support)}":"")+
                (o.Reason!=""?$"  {o.Reason}":"")));
    }
}
