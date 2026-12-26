using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed record RetainedOrder(int Unit,string Name,int Divisions,string Reason);
public sealed record DispatchReceipt(string Action,int Target,int[] Issued,RetainedOrder[] Retained);

public sealed partial class Simulation
{
    // Ctrl-click is an invitation to adjacent fire support. Selecting the
    // battle leader in the same box must never turn it into its own support.
    public string? SupportRestriction(Country c,Army u,int target)
    {
        if(u.Afloat || u.Withdrawing(D))return "正在海运或撤退整编";
        if(target<=0 || target>=Map.Length || !c.Hostile(R(target).Control))return "目标不属于交战国";
        if(InAction(u.Id) || Pinned(u.At))return "已在交战";
        if(u.Order=="attack" && u.Objective==target)return "正在向同一目标进攻";
        if(!Map[u.At].Adjacent.Contains(target))return "未与目标相邻";
        if(!HostileBase(c,Controller(target),u.At))return "驻地无参战权限";
        return null;
    }

    // The map can dispatch the available part of a mixed selection. The
    // 'order' command retains its all-or-nothing contract for automation.
    public Reply Dispatch(Country c,int[] ids,string action,int target=0)=>
        PrepareDispatch(c,ids,action,target,true);

    // The map preview must use the very same route, permissions and mixed
    // selection checks. Never publish the drafts or trigger a new volley.
    public DispatchReceipt? PreviewDispatch(Country c,int[] ids,string action,int target=0)=>
        PrepareDispatch(c,ids,action,target,false).Data as DispatchReceipt;

    private Reply PrepareDispatch(Country c,int[] ids,string action,int target,bool apply)
    {
        bool spatial=action is "move" or "attack" or "support";
        if(!spatial && action is not ("auto" or "hold" or "stop"))return Reply.No("未知的现场指令");
        if(spatial && (target<=0 || target>=Map.Length) || !spatial && target!=0)return Reply.No("请核对命令目标");
        var group=c.Armies.Where(u=>ids.Contains(u.Id)).ToArray();
        if(!Deployable(c,group,ids))return Reply.No("请选择本国现役部队");
        var issued=new List<(Army unit,Army order)>();
        var retained=new List<RetainedOrder>();
        foreach(var unit in group)
        {
            string? issue=action=="support"?SupportRestriction(c,unit,target):
                unit.Afloat?"正在海运":unit.Withdrawing(D)?"正在撤退整编":null;
            if(issue==null)
            {
                var draft=unit.Draft();
                if(action=="move" && target==unit.At)
                {
                    ManualOrder(draft);draft.Order="hold";
                }
                else
                {
                    var result=DirectArmy(c,draft,action,target);
                    if(!result.Ok)issue=result.Message;
                }
                if(issue==null){issued.Add((unit,draft));continue;}
            }
            retained.Add(new(unit.Id,unit.Name,unit.Divisions,issue));
        }
        var receipt=new DispatchReceipt(action,target,issued.Select(q=>q.unit.Id).ToArray(),[..retained]);
        if(!apply)return new(issued.Count>0,"",receipt);
        if(issued.Count==0)return new(false,"没有部队接令 · "+retained[0].Reason,receipt);
        // Publish only after all routes have been resolved against the
        // same front. Contact reviews may alter the active battle roster.
        foreach(var (unit,draft) in issued)unit.Accept(draft);
        foreach(var (unit,_) in issued)ReviewContactOrder(unit);
        RetireOrders();
        string rest=retained.Count==0?"":$"   保留原令 {retained.Count} 军\n"+
            string.Join("   ",retained.Take(5).Select(r=>$"#{r.Unit} {r.Reason}"))+(retained.Count>5?" …":"");
        return Reply.Yes($"{issued.Count} 军 {issued.Sum(x=>x.unit.Divisions)} 师接令"+(target>0?$" → {At(target)}":"")+rest,receipt);
    }
}
