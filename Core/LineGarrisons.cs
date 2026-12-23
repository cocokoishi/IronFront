using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    private static class PreparedLine
    {
        internal static readonly Dictionary<string,int[]> Sites=Map.Where(p=>p.Id!=0 && InitialFortLevel(p.Id)>=3)
            .GroupBy(p=>p.Tag).ToDictionary(g=>g.Key,g=>g.Select(p=>p.Id).ToArray());
    }

    private bool AlertAtFrontier(Country side,Country beyond)
    {
        if(!beyond.Active || Allies(side,beyond))return false;
        if(side.Hostile(beyond.Tag))return true;
        if(S.Tension<25 || side.AtWar && side.VictoryLoss>.1)return false;
        if(beyond.Aim==side.Tag && beyond.Pressure>=.52)return true;
        if(beyond.Captures<=0 || !beyond.Def.Expansionist)return false;
        foreach(var guarantee in side.Guarantees)
            if(beyond.Aim==guarantee && beyond.Pressure>=.4 || beyond.Hostile(guarantee))return true;
        return beyond.AtWar && side.Doctrine=="筑垒" && S.Tension>60;
    }

    // A permanent defensive line still needs people. Post real detachments
    // on the threatened face before the mobile field army is distributed.
    // Nothing here contributes fire from another tile or locks human orders.
    private void ScreenWorks(Country c)
    {
        if(!AI(c) || !PreparedLine.Sites.TryGetValue(c.Tag,out var sites) || c.Divisions<4 ||
            c.VictoryLoss>.32 || c.Besieged!=0)return;
        int budget=(int)(c.Divisions*(c.Doctrine=="筑垒"?.36:.20));
        if(budget<1)return;
        var posts=c.Armies.Where(a=>a.Duty=="bunker" && Posted(a,D) && Friendly(c,a.Post)).ToArray();
        budget-=posts.Sum(a=>a.Divisions);
        if(budget<=0)return;
        var tasks=new List<(int site,string enemy,int size)>();
        foreach(int at in sites)
        {
            if(Controller(at)!=c || R(at).Fort<3 || R(at).Damage>.63 || Pinned(at) ||
                !Connected(at,c.Capital) || posts.Any(a=>a.Post==at))continue;
            foreach(int tile in Map[at].Adjacent)
            {
                var foe=Controller(tile);
                if(foe==c || FortCover(tile,at)<2.4 || !AlertAtFrontier(c,foe))continue;
                int size=R(at).Fort>=8?3:R(at).Fort>=5?2:1;
                tasks.Add((at,foe.Tag,size));break;
            }
        }
        if(tasks.Count==0)return;
        foreach(var (at,target,size) in tasks.OrderByDescending(x=>x.size).ThenBy(x=>x.site))
        {
            if(budget<=0)break;
            int need=Math.Min(size,budget);
            var garrison=c.Armies.Where(u=>u.Order=="auto" && u.FieldPlan==0 && !Posted(u,D) &&
                u.Host=="" && !u.Withdrawing(D) && !u.Regrouping(D) && !InTransit(u) && !InAction(u.Id) &&
                u.Strength>=.5 && u.Org>=.28 && u.RestUntil<=D && Controller(u.At)==c && Connected(u.At,at) &&
                !Pinned(u.At) && (u.At==at || !c.Hostile(u.Theatre) ||
                    !Map[u.At].Adjacent.Any(i=>c.Hostile(Controller(i).Tag))) && Distance(at,u.At)<550)
                .MinBy(u=>(Mobile(u)?120:0)+Distance(u.At,at)+Math.Max(0,need-u.Divisions)*64+(u.At==at?-180:0));
            if(garrison==null)continue;
            if(garrison.Divisions>need)garrison=Detach(c,garrison,need);
            if(PostUnit(c,garrison,target,at,"bunker",36))budget-=garrison.Divisions;
        }
    }
    private void FrontierWatch()
    {
        if(!S.GlobalAI || S.Exercise!=null || D%14!=0)return;
        foreach(string tag in PreparedLine.Sites.Keys)
        {
            var c=C(tag);
            if(!c.Active || c.AtWar || !AI(c))continue;
            foreach(var u in c.Armies)
                if(u.Duty=="bunker" && !Posted(u,D))CancelPost(u);
            ScreenWorks(c);
        }
    }
}
