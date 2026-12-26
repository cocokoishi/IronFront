using IronFront.Core;
using static IronFront.Core.Catalog;

// Measure control relative to the imported front. A field exchanged three
// times produces three advances but can only count once as a retained gain.
internal static class EasternObservation
{
    internal static void Run(string revision)
    {
        if(revision.Length==0 || revision.Any(c=>!char.IsAsciiLetterOrDigit(c) && c is not ('.' or '-' or '_')))
            throw new ArgumentException("Supply a short revision name");
        var g=Simulation.ReadOpening("east");
        var a=g.C("GER");var b=g.C("SOV");
        var w=g.Conflict(a.Tag,b.Tag)!;
        var from=g.Lands(a.Tag).ToArray();var into=g.Lands(b.Tag).ToArray();
        int minsk=Find("明斯克");
        var seen=new HashSet<int>();
        int won=0,lost=0;
        Console.WriteLine("revision,day,date,heldByGER,heldBySOV,takenByGER,takenBySOV,fuelGER,dailyUseGER,nearestMinskKmGER,lossGERk,lossSOVk");
        for(int day=0;day<=240;day++)
        {
            if(day>0)
            {
                if(!w.Active || g.S.EndDay>=0)break;
                g.Advance(1);
                foreach(var e in g.S.BattleReports)
                {
                    if(e.War!=w.Id || e.Outcome!="taken" || !seen.Add(e.Id))continue;
                    if(e.Attacker==a.Tag)won++;
                    else lost++;
                }
            }
            if(day%15!=0)continue;
            g.Validate();
            int held=into.Count(i=>g.Controller(i)==a);
            int given=from.Count(i=>g.Controller(i)==b);
            int distance=(int)from.Concat(into).Where(i=>g.Controller(i)==a)
                .Select(i=>Distance(i,minsk)).DefaultIfEmpty(-1).Min();
            Console.WriteLine(FormattableString.Invariant(
                $"{revision},{day},{g.Today},{held},{given},{won},{lost},{a.Fuel:0},{a.Consumption:0},{distance},{w.LossA/1000:0},{w.LossB/1000:0}"));
        }
    }
}
