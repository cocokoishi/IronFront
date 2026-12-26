using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed record FrontCoverage(int[] Held,int[] Incoming,int[] Vacant,int Detachable)
{
    public bool CanFill=>Vacant.Length>0 && Detachable>0;
    public string Status=>$"驻守 {Held.Length}   在途 {Incoming.Length}   空位 {Vacant.Length}";
}

public sealed partial class Simulation
{
    private bool CanSpread(Army u,FieldPlan p)=>u.FieldPlan==p.Id && MayDivide(u) &&
        u.RestUntil<=D && u.Org>=.20 && u.Strength>=.20 && u.Order is "front" or "plan";
    private static bool SpreadLine(FieldPlan plan)=>plan.Finished<0 && !plan.ContactLost &&
        plan.Kind is "line" or "border" or "advance";

    // A different army can already cover a post. A column passing through
    // on its way elsewhere doesn't reserve it. Neither do retreating troops.
    public FrontCoverage Coverage(FieldPlan p)
    {
        if(!SpreadLine(p))return new([],[],[],0);
        var c=C(p.Tag);
        var open=p.Line.Where(i=>Friendly(c,i)).ToHashSet();
        var held=new HashSet<int>();
        var incoming=new HashSet<int>();
        int spares=0;
        foreach(var u in c.Armies)
        {
            if(u.Withdrawing(D) || u.Afloat || u.Strength<=.015)continue;
            if(CanSpread(u,p))spares+=u.Divisions-1;
            if(u.Order is "attack" or "land")continue;
            int post=u.Route.LastOrDefault(u.To);
            if(post<=0 && open.Contains(u.At))held.Add(u.At);
            else if(post>0 && open.Contains(post) && u.Route.All(i=>Friendly(c,i)))incoming.Add(post);
        }
        incoming.ExceptWith(held);
        return new(p.Line.Where(held.Contains).ToArray(),p.Line.Where(incoming.Contains).ToArray(),
            p.Line.Where(i=>open.Contains(i) && !held.Contains(i) && !incoming.Contains(i)).ToArray(),spares);
    }

    // Reuse a plan in place. Its phase queue, execution clock, original
    // columns and all manual detachments survive this order.
    public Result FillLine(Country side,int id,Dictionary<int,int>? splitFrom=null)
    {
        var p=S.FieldPlans.Find(x=>x.Id==id && x.Tag==side.Tag);
        if(p==null || !SpreadLine(p))return Result.No("请选择有效的防线、国境前线或全线进攻计划");
        var coverage=Coverage(p);
        if(coverage.Vacant.Length==0)return Result.No("阵位均有驻军或已有部队前往");
        if(coverage.Detachable==0)return Result.No("没有能分兵的部队。行军、交战和整编中的部队暂不抽调");

        var sources=side.Armies.Where(u=>CanSpread(u,p)).ToArray();
        var loads=new Dictionary<Army,List<(int post,List<int> route)>>();
        var blocked=S.Battles.Select(b=>b.To).ToHashSet();
        int sent=0;
        foreach(int post in coverage.Vacant
            .OrderByDescending(t=>Pinned(t)).ThenByDescending(t=>ValuablePost(t))
            .ThenByDescending(t=>Map[t].Value+R(t).Rail+Map[t].Adjacent.Count(i=>side.Hostile(R(i).Control))*2)
            .ThenBy(t=>t))
        {
            if(sent>=coverage.Detachable)break;
            if(p.Enemy!="" && side.Hostile(p.Enemy) && !HostileBase(side,C(p.Enemy),post))continue;
            // Use existing roads, avoiding other active battlefields, never
            // auto-sail a detachment to an isolated post.
            bool fighting=blocked.Remove(post);
            var nearest=sources.Where(u=>(loads.GetValueOrDefault(u)?.Count??0)+1<u.Divisions)
                .OrderBy(u=>Distance(u.At,post)+96d*((loads.GetValueOrDefault(u)?.Count??0)+1)/u.Divisions+
                    (Mobile(u)?60:0)).ThenBy(u=>u.Id);
            foreach(var source in nearest)
            {
                var route=TraceRoads(side,source.At,post,false,false,false,blocked);
                if(route.Count==0 && post!=source.At)continue;
                if(!loads.TryGetValue(source,out var orders))loads[source]=orders=[];
                orders.Add((post,route));sent++;break;
            }
            if(fighting)blocked.Add(post);
        }
        if(sent==0)return Result.No("没有通往空位的友军陆路，原计划保持不变");
        int divisions=0;
        foreach(var source in sources)
        {
            if(!loads.TryGetValue(source,out var orders))continue;
            int size=source.Divisions/(orders.Count+1),extra=source.Divisions%(orders.Count+1);
            for(int i=0;i<orders.Count;i++)
            {
                var (post,route)=orders[i];
                var column=Detach(side,source,size+(i+1<extra?1:0));
                column.Name=DetachmentName(column);
                column.Front=column.Station=post;column.Route=route;
                if(!p.Offensive)column.Objective=post;
                else if(p.Goals.Length>1)column.Objective=p.Goals.MinBy(g=>Distance(g,post));
                if(splitFrom!=null)splitFrom[column.Id]=source.Id;
                divisions+=column.Divisions;
            }
        }
        CargoChanged(side);
        return Result.Yes($"计划 #{id} · 分出 {divisions} 师接防 {sent} 处阵位"+
            (sent==coverage.Vacant.Length?"":$"，仍有 {coverage.Vacant.Length-sent} 处空位"));
    }
}

public sealed partial class Desk
{
    private Reply FillLineDesk()
    {
        if(_args.Length!=2)return Reply.No("fillline 计划号");
        int id=Number(1,1);
        var parents=new Dictionary<int,int>();
        var result=Game.FillLine(Me,id,parents);
        if(!result.Ok)return result;
        return Reply.Yes(result.Message,Game.Inspect(S.FieldPlans.Single(p=>p.Id==id)) with {SplitFrom=parents});
    }
}
