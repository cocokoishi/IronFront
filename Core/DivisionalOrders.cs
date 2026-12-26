using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // A map column can be one division or several travelling under the
    // same orders. Their stocks, equipment and strength are per division.
    // Form drafts first. Do not even consume an id if a route is blocked.
    private readonly record struct ColumnDraft(Army Parent,Army Unit,bool Original);
    public bool MayDivide(Army unit)=>unit.Divisions>1 && !unit.Afloat && unit.BeachLift==0 &&
        !unit.Withdrawing(D) && !unit.Regrouping(D) && !InAction(unit.Id) && unit.To==0 &&
        !Pinned(unit.At) && unit.Host=="";

    public int DeploymentCount(Army[] troops,int posts)
    {
        int free=0;
        foreach(var u in troops)free+=MayDivide(u)?u.Divisions:1;
        return Math.Clamp(posts,troops.Length,free);
    }

    private static string DetachmentName(Army unit)=>$"第 {unit.Id} {UnitName(unit.Type)}"+(unit.Divisions==1?"师":"支队");

    private ColumnDraft[] DeploymentColumns(Army[] troops,int posts)
    {
        int count=posts<=troops.Length?troops.Length:DeploymentCount(troops,posts);
        int[] pieces=Enumerable.Repeat(1,troops.Length).ToArray();
        if(count>troops.Length)
        {
            // Keep a mobile reserve concentrated while foot troops are
            // available to cover extra posts. Never invent a half division.
            var choices=new PriorityQueue<int,(double,int)>();
            void Offer(int i)
            {
                var u=troops[i];
                if(pieces[i]<u.Divisions)
                    choices.Enqueue(i,(-(double)u.Divisions/pieces[i]*(Mobile(u)?.48:1),u.Id));
            }
            for(int i=0;i<troops.Length;i++)if(MayDivide(troops[i]))Offer(i);
            for(int i=troops.Length;i<count;i++)
            {
                int n=choices.Dequeue();
                pieces[n]++;Offer(n);
            }
        }
        var drafts=new ColumnDraft[count];
        int serial=S.NextArmy,cursor=0;
        for(int i=0;i<troops.Length;i++)
        {
            var parent=troops[i];
            for(int n=0;n<pieces[i];n++)
            {
                var u=parent.Draft();
                u.Divisions=parent.Divisions/pieces[i]+(n<parent.Divisions%pieces[i]?1:0);
                if(n!=0){u.Id=serial++;u.Name=DetachmentName(u);}
                drafts[cursor++]=new(parent,u,n==0);
            }
        }
        return drafts;
    }

    private void ApplyColumns(Country side,ColumnDraft[] columns)
    {
        bool changed=false;
        foreach(var col in columns)
        {
            if(!col.Original)
            {
                side.Armies.Add(col.Unit);
                S.NextArmy++;changed=true;
                continue;
            }
            col.Parent.Divisions=col.Unit.Divisions;
            col.Parent.Accept(col.Unit);
        }
        if(changed)CargoChanged(side);
    }

    public Result DetachDivisions(Country side,int id,int count)
    {
        var parent=side.Armies.Find(u=>u.Id==id);
        if(parent==null || !MayDivide(parent))return Result.No("请先选一支已停驻、未接敌且至少有两个师的部队");
        if(count<1 || count>=parent.Divisions)return Result.No($"可抽调 1 至 {parent.Divisions-1} 个师");
        var child=Detach(side,parent,count);
        child.Name=DetachmentName(child);
        ManualOrder(child);child.Order="hold";CargoChanged(side);
        return Result.Yes($"已抽调 {child.Divisions} 师 · #{child.Id} {child.Name} · {At(child.At)}");
    }

    // Preserve the actual first leg of a column when opening a battle
    // plan on an existing line. A new arrow cannot buy back travel time.
    private bool SetAssembly(Country side,Army u,FieldPlan plan,int post,int goal)
    {
        bool continuing=u.To!=0 && u.Route.LastOrDefault()==post && u.ArrivesAt>TotalHours &&
            u.Route.All(i=>Friendly(side,i));
        int next=u.To,begin=u.DepartedAt,eta=u.ArrivesAt;
        var route=continuing?new List<int>(u.Route):Route(side,u.At,post);
        if(post!=u.At && route.Count==0)return false;
        ResetOrder(u);
        u.Order=plan.Offensive?"plan":"front";
        u.Station=u.Front=post;u.Objective=goal;
        u.Theatre=plan.Enemy;u.FieldPlan=plan.Id;u.Route=route;
        if(next>0 && next==route.FirstOrDefault() && eta>TotalHours)
        {
            u.From=u.At;u.To=next;u.Depart=begin/24;u.DepartHour=begin%24;
            u.Arrive=eta/24;u.ArriveHour=eta%24;
        }
        return true;
    }
}

public sealed partial class Desk
{
    private Reply DeployDesk()
    {
        var ids=ListOfUnits(1);
        if(_args.Length is <4 or >5)return Reply.No("deploy 军号列表 对手或 line 起点 [终点]");
        bool line=Key(2)=="line";
        var splitFrom=new Dictionary<int,int>();
        var result=Game.MarkPlan(Me,ids,line?"line":"border",Loc(3),Arg(4)==""?0:Loc(4),
            line?"":NationAt(2).Tag,expand:true,splitFrom:splitFrom);
        if(!result.Ok)return result;
        var snapshot=Game.Inspect(S.FieldPlans[^1]) with{SplitFrom=splitFrom};
        return Reply.Yes(result.Message,snapshot);
    }

    private Reply DetachDesk()
    {
        var result=Game.DetachDivisions(Me,Number(1,1),Number(2,1,10000,1));
        return result.Ok?Reply.Yes(result.Message,Me.Armies[^1]):result;
    }
}
