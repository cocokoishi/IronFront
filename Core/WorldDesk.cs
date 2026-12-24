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
        Report("world",actor.Tag,target.Tag,actor.Capital,
            $"{actor.Name}和{target.Name}开战后，已有 {parties.Count} 个国家和地区卷入这场战争。",
            string.Join("、",powers.Select(c=>c.Name)));
    }

    // A decision to go to war does not prove an offensive happened. Use
    // newly opened ground actions, checked after the entire watch. At most
    // one first large offensive per side and conflict can reach the press.
    private void ReviewOffensives(int firstBattle)
    {
        if(S.Exercise!=null)return;
        var checkedFronts=new HashSet<(int War,string Side)>();
        foreach(var action in S.Battles)
        {
            if(action.Id<firstBattle || action.Landing || !checkedFronts.Add((action.War,action.Attacker)))continue;
            var a=C(action.Attacker);var b=C(action.Defender);
            if(!a.Def.GreatPower && !b.Def.GreatPower)continue;
            var war=Conflict(a.Tag,b.Tag);
            string mark="offensive/"+a.Tag;
            if(war==null || war.Id!=action.War || war.Type is "civil" or "limited" || war.Milestones.ContainsKey(mark))continue;

            // Do not pool unrelated armies, fronts, naval landings or
            // old fights. Count a supporting unit only once in the wave.
            var attacks=S.Battles.Where(e=>e.War==war.Id && e.Attacker==a.Tag && !e.Landing &&
                e.Assault.Divisions>0 && TotalHours-e.BeganAt<72).DistinctBy(e=>e.To).ToArray();
            if(attacks.Length<5)continue;
            int divisions=attacks.SelectMany(e=>e.Troops).Where(t=>t.Role!="defend" && t.Left<0 && t.Committed>0)
                .DistinctBy(t=>t.Unit).Sum(t=>t.Committed);
            if(divisions<18)continue;
            double span=0;int left=0,right=0;
            for(int i=0;i<attacks.Length;i++)
                for(int j=0;j<i;j++)
                {
                    double distance=Distance(attacks[i].To,attacks[j].To);
                    if(distance<=span)continue;
                    span=distance;left=attacks[i].To;right=attacks[j].To;
                }
            if(span<220)continue;

            var main=attacks.MaxBy(e=>(e.Garrison.Divisions>0,e.Assault.Divisions,e.LossA+e.LossB))!;
            int fighting=attacks.Count(e=>e.Garrison.Divisions>0);
            // Undefended advances are possible. They are not clashes or
            // victories, and no objective has necessarily changed hands.
            string resistance=fighting==0?"截至发稿，尚未收到这些部队与成建制守军交火的报告。":
                $"在{DispatchPlace(main.To)}方向，{b.Name}守军已经投入战斗。";
            string topic=war.Eastern && war.A==a.Tag && war.Type=="land" &&
                war.Milestones.ContainsKey("staff/depth") && D-war.Start<=30?"barbarossa":
                war.B==a.Tag && war.HighWater>=12?"riposte":"offensive";
            var start=attacks.Min(e=>e.BeganAt);
            string when=start==TotalHours?"本小时":$"自 {AtHour(start)} 以来";
            var story=Report(topic,a.Tag,b.Tag,main.To,
                $"{when}，{a.Name}陆军已分多路向{b.Name}控制的阵地发起进攻。" +
                $"从{DispatchPlace(left)}到{DispatchPlace(right)}，相距约 {Math.Round(span/10)*10:N0} 公里。"+resistance,battle:main);
            story.Evidence=$"综合 {attacks.Length} 份前线战报    主战报 #{main.Id}    {AtHour(start)} 至 {Timestamp}";
            war.Milestones.Add(mark,D);
        }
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
