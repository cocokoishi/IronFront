using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // Edit a whole operation. Replacing only a selection creates a separate
    // order, so its independent timetable is still handled by MarkPlan.
    public Result ReshapeFront(Country side,int id,int first,int last=0)
    {
        var p=S.FieldPlans.Find(f=>f.Id==id && f.Tag==side.Tag && f.Finished<0);
        if(p==null || p.Kind is not ("border" or "advance"))
            return Result.No("请选择一份国境前线或全线进攻计划");
        var foe=C(p.Enemy);
        var line=FrontSector(side,foe,first,last);
        if(line.Length==0)return Result.No("新防区没有连续陆上边界，原计划已保留");
        int[] goals=p.Goals.Where(i=>Controller(i)==foe).ToArray();
        if(p.Offensive && !line.Any(i=>goals.Any(g=>FacesObjective(i,g))))
            return Result.No("该段前线无法抵达当前目标，原计划已保留");
        var troops=side.Armies.Where(u=>u.FieldPlan==id).ToArray();
        if(troops.Length==0)return Result.No("请先让手操部队归队");
        var occupied=new HashSet<int>();
        var available=new List<Army>();
        int locked=0;
        foreach(var u in troops)
        {
            if(InAction(u.Id) || Pinned(u.At) || u.Afloat || u.Withdrawing(D))
            {
                if(u.To==0 && !u.Withdrawing(D))occupied.Add(u.At);
                locked++;continue;
            }
            available.Add(u);
        }
        int Next(Army u)=>u.To>0?u.To:u.At;
        var posts=line.Where(i=>!occupied.Contains(i)).ToArray();
        if(posts.Length==0)posts=line;
        // Cross as few columns as possible on the march. Keep the hour of
        // arrival on the current leg even if the new post lies behind it.
        var columns=available.OrderBy(u=>Distance(Next(u),posts[0])-Distance(Next(u),posts[^1])).ThenBy(u=>u.Id).ToArray();
        var drafts=new Army[columns.Length];
        for(int k=0;k<columns.Length;k++)
        {
            var u=columns[k];int start=Next(u);
            int post=posts[Spread(k,columns.Length,posts.Length)];
            if(!Friendly(side,start) || !Friendly(side,post))return Result.No("行军道路已中断，原部署保留");
            var route=Route(side,start,post,embark:false);
            if(start!=post && route.Count==0)return Result.No($"#{u.Id} 不能经陆路抵达{At(post)}，原部署保留");
            var draft=u.Draft();
            if(u.To>0)route.Insert(0,u.To);
            draft.Station=draft.Front=post;
            draft.Route=route;
            draft.Objective=p.Offensive?goals[Spread(k,columns.Length,goals.Length)]:post;
            drafts[k]=draft;
        }
        for(int i=0;i<columns.Length;i++)columns[i].Accept(drafts[i]);
        p.Line=line;
        p.Anchors=last>0?[line[0],line[^1]]:[line[0]];
        p.NextReview=D;p.ContactLost=false;
        string detail=locked>0?$"，{locked} 支部队继续当前任务":"";
        return Result.Yes($"计划 #{id} · 防区调整为 {line.Length} 格{detail}");
    }
}

public sealed partial class Desk
{
    private Reply ReshapeDesk()
    {
        if(_args.Length is <3 or >4)return Reply.No("reshape 计划号 前线起点 [终点]");
        int id=Number(1,1);
        var result=Game.ReshapeFront(Me,id,Loc(2),_args.Length==4?Loc(3):0);
        return result.Ok?Reply.Yes(result.Message,Game.Inspect(S.FieldPlans.Single(p=>p.Id==id))):result;
    }
}
