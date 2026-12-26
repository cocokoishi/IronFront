using IronFront.Core;

internal static class OpeningTrial
{
    // Start from the same embedded save for all policies. Leave the rest
    // of the world, including other wars and cabinet deadlines, running.
    public static void Run(string[] args)
    {
        string key=args.ElementAtOrDefault(1)??"all";
        int days=args.Length>2?int.Parse(args[2]):30;
        string mode=args.ElementAtOrDefault(3)??"all";
        if(days is <1 or >365 || mode is not ("run" or "wait" or "observe" or "all") ||
            key!="all" && !Simulation.Openings.Any(entry=>entry.Key==key))
            throw new ArgumentException("trial [all/north/poland/lowlands/east] [1..365] [all/run/wait/observe]");
        Console.WriteLine("front,policy,start,end,days,attacker,defender,finished,captured,opposed,counterattacks,lossA,lossB,prisonersB,objectives,winner");
        foreach(var entry in Simulation.Openings.Where(e=>key=="all" || e.Key==key))
        foreach(string policy in new[]{"run","wait","observe"})
        {
            if(mode!="all" && policy!=mode)continue;
            var g=policy=="observe"?Simulation.ReadOpening(entry.Key):Simulation.StartOpening(entry.Key);
            var a=g.C(entry.Attacker);var b=g.C(entry.Defender);
            var w=g.Conflict(a.Tag,b.Tag)!;
            double la=w.LossA,lb=w.LossB;
            int start=g.D,id=g.S.NextBattle;
            if(policy=="run")
            {
                var result=g.OperateMany(a,g.OpeningStatus()!.Orders,"run");
                if(!result.Ok)throw new InvalidOperationException(result.Message);
            }
            var orders=new Dictionary<int,Engagement>();
            for(int n=0;n<days && w.Active && g.S.EndDay<0;n++)
            {
                g.Advance(1);
                // Keep the original references after the archive rolls over.
                // A withdrawing column's outcome may arrive days later.
                foreach(var e in g.S.Battles.Concat(g.S.BattleReports))
                    if(e.War==w.Id && e.Id>=id)orders[e.Id]=e;
                if(n%15==14)g.Validate();
            }
            g.Validate();
            var attacks=orders.Values.Where(e=>e.Attacker==a.Tag).ToArray();
            int fired=attacks.Count(e=>e.Troops.Exists(t=>t.Role=="defend" && t.Fought));
            int captured=attacks.Sum(e=>e.Prisoners+e.Retreats.Sum(r=>r.Prisoners));
            int held=entry.Cities.Count(name=>g.Allies(a,g.Controller(Catalog.Find(name))));
            double lostA=w.LossA-la,lostB=w.LossB-lb;
            if(w.A!=a.Tag)(lostA,lostB)=(lostB,lostA);
            Console.WriteLine(string.Join(',',entry.Key,policy,entry.Date,g.Today,g.D-start,a.Tag,b.Tag,
                attacks.Count(e=>!e.Active),attacks.Count(e=>e.Outcome=="taken"),fired,
                orders.Values.Count(e=>e.Attacker==b.Tag),(long)Math.Round(lostA),(long)Math.Round(lostB),captured,held,w.Winner));
        }
    }
}
