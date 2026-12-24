using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // Preserve the exact map key for navigation and searches. The suffix on a
    // rural cell is a cartographic disambiguator, not a town in its own right.
    public static string DispatchPlace(int id)
    {
        var p=Map[id];
        int cut=p.Name.LastIndexOf('·');
        if(p.IsHub || cut<0)return p.Name;
        var direction=p.Name.AsSpan(cut+1).TrimEnd("0123456789");
        return direction is "北" or "南" or "东" or "西" or "东北" or "东南" or "西北" or "西南"?
            string.Concat(p.Name.AsSpan(0,cut),direction):p.Name;
    }

    // One call to arms can open several wars. Publish only after all parties
    // have answered. Two unconnected wars in the same month remain separate.
    private void ReportEscalation(Country actor,Country target)
    {
        if(S.WorldWarDay>=0 || S.Exercise!=null)return;
        var parties=new HashSet<string>{actor.Tag};
        var next=new Queue<Country>();
        next.Enqueue(actor);
        while(next.TryDequeue(out var side))
            foreach(string rival in side.Rivals)
                if(parties.Add(rival))next.Enqueue(C(rival));
        if(parties.Count<4)return;
        var powers=Active.Where(c=>parties.Contains(c.Tag) && c.Def.GreatPower).ToArray();
        if(powers.Length<3 || !powers.Any(c=>powers.Any(p=>p.Hostile(c.Tag))))return;
        S.WorldWarDay=D;
        int fronts=Fighting.Count(w=>parties.Contains(w.A));
        Report("world",actor.Tag,target.Tag,actor.Capital,
            $"随着{actor.Name}与{target.Name}交战，卷入这场战争的政权已达 {parties.Count} 个，共有 {fronts} 对交战方。",
            string.Join("、",powers.Select(c=>c.Name)));
    }

    // A gate can already be shut (e.g. by an expeditionary garrison). Take
    // the same before/after test used to dispatch real convoys, so a change
    // of flag alone cannot produce a fictitious blockade or reopening.
    private (Country Side,bool Closed)[]? PassageBefore(int id)
    {
        int n=Array.IndexOf(Oceans.Gates,id);
        if(n<0)return null;
        return Active.Where(c=>c.AtWar).Select(c=>(c,(ClosedLanes(c)&(1<<n))!=0)).ToArray();
    }

    private string PassageAfter(int id,(Country Side,bool Closed)[]? before)
    {
        if(before==null)return "";
        int bit=1<<Array.IndexOf(Oceans.Gates,id);
        var barred=new List<string>();
        var open=new List<string>();
        foreach(var (side,previous) in before)
        {
            bool closed=(ClosedLanes(side)&bit)!=0;
            if(previous!=closed)(closed?barred:open).Add(side.Name);
        }
        static string Names(List<string> countries)=>countries.Count<=3?string.Join("、",countries):
            string.Join("、",countries.Take(2))+$"等 {countries.Count} 国";
        return (barred.Count==0?"":Names(barred)+"的船队已不能经此通行。")+
            (open.Count==0?"":Names(open)+"的船队可重新使用这条航道。");
    }
}
