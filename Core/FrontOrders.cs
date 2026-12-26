using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    public Country? FrontOpponent(Country side,int tile)
    {
        if(tile<=0 || tile>=Map.Length)return null;
        var host=Controller(tile);
        if(!Allies(side,host))return host;
        return Map[tile].Adjacent.Select(Controller).Where(c=>!Allies(side,c)).GroupBy(c=>c)
            .OrderByDescending(g=>side.Hostile(g.Key.Tag)).ThenByDescending(g=>g.Count())
            .ThenBy(g=>g.Key.Tag,StringComparer.Ordinal).Select(g=>g.Key).FirstOrDefault();
    }

    // Cells on either side of a concave frontier sometimes meet only at
    // one corner. They belong to the same sector if both face the very
    // same enemy field AND share a land road immediately behind the turn.
    // This adds a drawing link, never a shortcut to the movement graph.
    private IEnumerable<int> AlongFront(HashSet<int> cells,int from,Country side,Country foe)
    {
        foreach(int n in Map[from].Adjacent)
            if(cells.Contains(n))yield return n;
        foreach(int back in Map[from].Adjacent)
        {
            if(cells.Contains(back) || !Allies(side,Controller(back)))continue;
            foreach(int next in Map[back].Adjacent)
            {
                if(next==from || !cells.Contains(next) || Map[from].Adjacent.Contains(next))continue;
                foreach(int across in Map[from].Adjacent)
                {
                    if(Controller(across)!=foe || !Map[next].Adjacent.Contains(across))continue;
                    yield return next;
                    break;
                }
            }
        }
    }

    private int[] ConnectedFront(HashSet<int> cells,int start,Country side,Country foe)
    {
        var order=new List<int>();
        var seen=new HashSet<int>();
        void Explore(int root)
        {
            order.Clear();seen.Clear();order.Add(root);seen.Add(root);
            for(int j=0;j<order.Count;j++)
                foreach(int next in AlongFront(cells,order[j],side,foe))
                    if(seen.Add(next))order.Add(next);
        }
        Explore(start);Explore(order[^1]);
        return [..order];
    }

    // Trace the player's side of a frontier. A disconnected enclave must
    // never attract units assigned to a different stretch of the border.
    public int[] FrontSector(Country side,Country other,int first,int last=0)
    {
        if(!side.Active || !other.Active || Allies(side,other))return [];
        return SectorCells(side,other,Facing(side,other),first,last,false);
    }
    private int[] SectorCells(Country side,Country other,List<int> front,int first,int last,bool moved)
    {
        if(front.Count==0 || first<=0 || first>=Map.Length || last<0 || last>=Map.Length)return [];
        var cells=front.ToHashSet();
        int Snap(int tile)
        {
            if(cells.Contains(tile))return tile;
            if(!moved && Controller(tile)!=other && !Allies(side,Controller(tile)))return 0;
            int near=Map[tile].Adjacent.Where(cells.Contains).MinByOrDefault(n=>Distance(tile,n));
            if(near!=0)return near;
            if(!moved && (last!=0 || Controller(tile)!=other))return 0;
            return front.Where(n=>Connected(tile,n) || Map[n].Adjacent.Any(q=>Controller(q)==other && Connected(tile,q)))
                .MinByOrDefault(n=>Distance(tile,n));
        }
        int start=Snap(first),end=last>0?Snap(last):0;
        if(start==0 || last>0 && end==0)return [];
        if(end==0)return ConnectedFront(cells,start,side,other);
        var parent=new Dictionary<int,int>{{start,0}};
        var order=new List<int>{start};
        for(int j=0;j<order.Count && !parent.ContainsKey(end);j++)
            foreach(int next in AlongFront(cells,order[j],side,other))
                if(parent.TryAdd(next,order[j]))order.Add(next);
        if(!parent.ContainsKey(end))return [];
        var path=new List<int>();
        for(int i=end;i!=0;i=parent[i])path.Add(i);
        path.Reverse();return [..path];
    }

    public int[] GuardSites(Country side,int[] areas,int count)
    {
        if(count<=0 || areas.Length==0 || areas.Any(a=>a<=0 || a>=Map.Length))return [];
        double Value(int i)
        {
            var r=R(i);var p=Map[i];
            int pressure=p.Adjacent.Count(n=>side.Hostile(Controller(n).Tag));
            return (i==side.Capital?55:0)+(Pinned(i)?35:0)+12*pressure+p.Value*2.5+
                (p.Port && r.Port>0?14+r.Port:0)+r.Depot*9+r.Fort*2+r.Airfield+r.Rail*.75+
                (p.IsHub?4:0);
        }
        // Give each district one post before distributing spare formations.
        return areas.Select(a=>Map[a].District).Distinct()
            .SelectMany(d=>Districts[d].Where(n=>Controller(n)==side)
                .Select(n=>(at:n,score:Value(n))).OrderByDescending(p=>p.score).ThenBy(p=>p.at)
                .Select((p,index)=>(p.at,p.score,first:index==0)))
            .OrderByDescending(p=>p.first).ThenByDescending(p=>p.score).ThenBy(p=>p.at)
            .Take(count).Select(p=>p.at).ToArray();
    }

    private static string GuardNote(FieldPlan p)
    {
        int coverage=p.Line.DistinctBy(i=>Map[i].District).Count();
        return $"守备 {coverage}/{p.Anchors.Length} 个地区，优先保护受威胁的城市、港口和运输节点。";
    }

    private void ReviewGuard(Country side,FieldPlan plan,Army[] units)
    {
        var sites=GuardSites(side,plan.Anchors,units.Length);
        if(sites.Length==0){plan.Note="守备区已失守，部队原地待命。";return;}
        plan.Line=sites;
        var open=sites.ToHashSet();
        var free=new List<Army>();
        int blocked=0;
        foreach(var u in units)
        {
            if(u.Afloat || u.Withdrawing(D) || u.To!=0 || u.RestUntil>D || InAction(u.Id) || Pinned(u.At))
            {
                open.Remove(u.To>0?u.Station:u.At);continue;
            }
            if(open.Contains(u.Station) && (u.At==u.Station ||
                u.Route.Count>0 && u.Route.All(i=>Friendly(side,i))))
            {
                open.Remove(u.Station);continue;
            }
            free.Add(u);
        }
        foreach(int post in sites)
        {
            if(free.Count==0 || !open.Contains(post))continue;
            Army? chosen=null;
            foreach(var u in free.OrderBy(a=>Distance(a.At,post)).ThenBy(a=>a.Id))
            {
                var path=Route(side,u.At,post);
                if(u.At!=post && path.Count==0)continue;
                u.Station=u.Front=u.Objective=post;u.Route=path;
                chosen=u;break;
            }
            if(chosen==null)blocked++;
            else free.Remove(chosen);
        }
        plan.Note=blocked>0?$"{blocked} 个哨位无法到达，请检查通行权与运输路线。":GuardNote(plan);
    }
}
