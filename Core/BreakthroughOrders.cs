using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // A road through an isolated pocket cannot reach an objective in
    // another pocket. Both shores of a friendly corridor can still fight.
    private bool FacesObjective(int tile,int goal)
    {
        foreach(int n in Map[tile].Adjacent)if(Connected(n,goal))return true;
        return false;
    }
    private static int StrikeWidth(Army[] group)=>group.Length<3?1:group.Length<12?3:5;

    // Project the start of a dragged arrow onto its own connected front.
    // Do not silently substitute the opposite bank of an impassable gap.
    private int[] MusteringLine(Country side,Country foe,IEnumerable<int> posts,int pivot,int width)
    {
        var cells=posts.ToHashSet();
        if(!cells.Contains(pivot))return [];
        if(width==1)return [pivot];
        // The connected-front traversal order is not a path at a fork.
        // Limit actual neighbours first, then sort the small selected set.
        var chosen=new HashSet<int>{pivot};
        var queue=new PriorityQueue<int,(double,int)>();
        queue.Enqueue(pivot,(0,pivot));
        while(queue.TryDequeue(out int here,out var cost) && chosen.Count<width)
        {
            foreach(int tile in AlongFront(cells,here,side,foe).OrderBy(n=>Distance(n,pivot)).ThenBy(n=>n))
            {
                if(!chosen.Add(tile))continue;
                queue.Enqueue(tile,(cost.Item1+Distance(tile,here),tile));
                if(chosen.Count>=width)break;
            }
        }
        return ConnectedFront(chosen,pivot,side,foe);
    }

    private bool StageBreakthrough(Country side,Country foe,Army[] troops,List<int> front,
        FieldPlan draft,int dragFrom,FieldPlan? prior,ref bool keepPosts)
    {
        int goal=draft.Goals[draft.Goals.Length/2];
        if(dragFrom!=0 && (dragFrom<0 || dragFrom>=Map.Length || !Friendly(side,dragFrom)))return false;
        var posts=front.Where(i=>FacesObjective(i,goal)).ToArray();
        if(posts.Length==0)return false;
        int pivot;
        if(dragFrom>0)
        {
            pivot=posts.Where(i=>i==dragFrom || Connected(i,dragFrom) || Map[dragFrom].Adjacent.Contains(i))
                .MinByOrDefault(i=>Distance(i,dragFrom));
            if(pivot==0)return false;
        }
        else
        {
            var preferred=draft.Line.Where(posts.Contains).ToArray();
            pivot=(preferred.Length>0?preferred:posts).MinBy(i=>Distance(i,goal)-R(i).Rail*4+R(i).Damage*44);
        }
        draft.Pivot=draft.Origin=pivot;
        if(keepPosts && draft.Line.Contains(pivot) && draft.Line.Length<=Math.Max(2,StrikeWidth(troops)))return true;
        var selected=keepPosts && draft.Line.Contains(pivot)?draft.Line.Where(posts.Contains):posts;
        var line=MusteringLine(side,foe,selected,pivot,StrikeWidth(troops));
        if(line.Length==0)return false;
        if(keepPosts && prior?.Kind=="border" && side.Armies.Count(u=>u.FieldPlan==prior.Id)==troops.Length)
            draft.Wings=CoverPosts(draft.Line,line,troops);
        draft.Line=line;draft.Anchors=[];keepPosts=false;
        return true;
    }

    // Distribute marching orders by load and road distance. Reserve a
    // share of the central route for the mobile column and the infantry
    // needed to keep its single road of retreat open.
    private int[] BreakthroughPosts(FieldPlan p,ColumnDraft[] columns)
    {
        var chosen=new int[columns.Length];
        var loads=new int[p.Line.Length];
        int centre=Array.IndexOf(p.Line,p.Pivot);
        if(centre<0)throw new InvalidOperationException("突破阵地不在集结线上");
        foreach(int wing in p.Wings)
        {
            int i=Array.FindIndex(columns,col=>!Mobile(col.Unit) && col.Unit.Station==wing);
            chosen[i]=wing;
        }
        var order=Enumerable.Range(0,columns.Length).Where(i=>chosen[i]==0)
            .OrderByDescending(i=>Mobile(columns[i].Unit)).ThenByDescending(i=>columns[i].Unit.Divisions)
            .ThenBy(i=>Distance(columns[i].Unit.At,p.Pivot)).ThenBy(i=>columns[i].Unit.Id).ToArray();
        foreach(var n in order)
        {
            var u=columns[n].Unit;
            int pick=centre;
            double low=double.MaxValue;
            for(int j=0;j<p.Line.Length;j++)
            {
                var post=p.Line[j];
                double price=(loads[j]+u.Divisions*.45)*(j==centre?.54:1)+
                    (j==centre?0:Mobile(u)?2:.55)+Math.Min(3,Distance(u.At,post)/150);
                if(price<low){low=price;pick=j;}
            }
            chosen[n]=p.Line[pick];loads[pick]+=u.Divisions;
        }
        if(loads[centre]==0)chosen[order[0]]=p.Pivot;
        return chosen;
    }

    private List<int> BreakthroughSector(Country side,Country foe,FieldPlan p,Army[] troops,List<int> sites,int goal)
    {
        // The pivot advances only with a real capture. Other columns
        // arriving on a neighbouring road retain their supporting role.
        if(!sites.Contains(p.Pivot))
        {
            int prior=p.Pivot>0?p.Pivot:p.Line[p.Line.Length/2];
            p.Pivot=sites.Where(i=>troops.Any(u=>u.At==i || u.Route.LastOrDefault()==i || Connected(u.At,i)))
                .MinByOrDefault(i=>Distance(i,prior)+.67*Distance(i,goal)+
                    (troops.Any(u=>u.At==i && !u.Withdrawing(D))?0:75));
        }
        if(p.Pivot==0)return [];
        if(p.Pivot!=p.Origin)
        {
            // A column sharing the next battlefield can add another axis.
            // Other reserves follow the leading units up the main road.
            int target=AssaultPath(p.Pivot,goal,foe.Tag).FirstOrDefault();
            if(target>0)sites.RemoveAll(post=>post!=p.Pivot && !Map[post].Adjacent.Contains(target));
        }
        int width=StrikeWidth(troops);
        if(p.Line.Length==2 && p.Line.Contains(p.Pivot) && p.Line.All(sites.Contains))width=Math.Max(2,width);
        var contact=MusteringLine(side,foe,sites,p.Pivot,width).ToList();
        ReviewCorridor(side,p);
        // Put follow-on infantry on the shoulders of the actual advance
        // instead of ordering every train into the same captured field.
        for(int i=p.Corridor.Length-2;i>=0 && contact.Count<troops.Length;i--)
        {
            int post=p.Corridor[i];
            if(Friendly(side,post) && !contact.Contains(post) && FacesObjective(post,goal))contact.Add(post);
        }
        return contact;
    }

    // Issue one coordinated attack at the head of a narrow arrow. Troops
    // on adjoining posts can widen the battle or protect the shoulders.
    private void ExecuteBreakthrough(FieldPlan p,War war,Country side,Country enemy)
    {
        if(ReinforceCorridor(side,enemy,war,p))return;
        WidenBreach(p,war,side,enemy);
        foreach(var battle in S.Battles)
            if(battle.To==p.Breach && battle.Attacker==p.Tag && FieldArmy(side,battle.Lead)?.FieldPlan==p.Id)
            {
                JoinApproach(p,side,battle);
                return;
            }
        Army? lead=null;
        double best=double.NegativeInfinity;
        bool pending=false;
        foreach(var u in side.Armies)
        {
            if(u.FieldPlan!=p.Id || !u.Executing || u.Order!="plan" || u.Afloat || u.Withdrawing(D))continue;
            if(u.Front==p.Pivot && (u.To>0 || u.Route.Count!=0) && u.At!=p.Pivot)pending=true;
            if(!CanPush(u,D) || u.Route.Count!=0 || !p.Line.Contains(u.At) || InAction(u.Id) ||
                u.At!=p.Pivot && p.Corridor.Contains(u.At) ||
                Pinned(u.At) || !HostileBase(side,enemy,u.At) || u.Objective==0 || Controller(u.Objective)!=enemy ||
                CheckAdvance(side,u)!=Delay.None || !FacesObjective(u.At,u.Objective))continue;
            double quality=Math.Sqrt(u.Divisions)*u.Strength*u.Org*u.Usable*(.4+.6*u.Supply);
            double score=quality*(Mobile(u)?1.65:1)+.32*u.Prepared+(u.At==p.Pivot?10:0)-
                Distance(u.At,p.Pivot)*.004;
            if(score>best){best=score;lead=u;}
        }
        if(lead==null || lead.At!=p.Pivot && pending)return;
        int next=AssaultPath(p.Pivot,lead.Objective,p.Enemy).FirstOrDefault();
        if(!Map[lead.At].Adjacent.Contains(next))return;
        if(next==0 || Pinned(next))return;
        if(AwaitHandover(side,p,lead,next))
        {
            p.Note=$"等待接防{At(lead.At)}，避免突破口被切断。";
            return;
        }
        p.Breach=next;
        Begin(war,side,enemy,lead.At,next,lead,false);
    }

    private bool AwaitHandover(Country side,FieldPlan p,Army lead,int next)=>
        lead.Stance!="rapid" && p.Pivot!=p.Origin && !GuardedRoad(side,lead.At,lead) &&
        side.Armies.Any(u=>u!=lead && u.FieldPlan==p.Id && u.Order=="plan" && u.Route.LastOrDefault()==lead.At) &&
        (next>0 || (next=AssaultPath(p.Pivot,lead.Objective,p.Enemy).FirstOrDefault())>0) &&
        Map[next].Adjacent.Count(i=>Friendly(side,i))==1;

    private void JoinApproach(FieldPlan p,Country side,Engagement battle)
    {
        var lead=FieldArmy(side,battle.Lead);
        if(lead==null || battle.Reassemble)return;
        foreach(var u in side.Armies)
        {
            if(u.FieldPlan!=p.Id || u.LastCombat>=D || !CanPush(u,D) || InAction(u.Id) ||
                !Map[u.At].Adjacent.Contains(battle.To) || !SharedAdvance(lead,u) || Pinned(u.At) ||
                !HostileBase(side,C(p.Enemy),u.At))continue;
            if(CheckAdvance(side,u) is Delay.None or Delay.Screen or Delay.Guard)
            {battle.Reassemble=true;break;}
        }
    }
}
