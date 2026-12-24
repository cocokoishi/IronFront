using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class NewsTest
{
    public static void Run(Action<bool,string> check)
    {
        var g=new Simulation(119,"GER");g.S.GlobalAI=false;
        var cmd=new Desk(g);
        var issue=g.S.News.Single();
        var old=g.S.NextNotice;
        var factory=g.Report("factory","GER",at:1);
        var foreign=g.Report("research","USA",amount:"试验记录");
        check(g.S.News.Count==1 && g.S.Journal.Contains(factory) && !cmd.Run("news").Message.Contains(factory.Title)
            && cmd.Run("journal").Message.Contains(factory.Title) && g.Article(foreign.Id)==null &&
            !cmd.Run("article "+foreign.Id).Ok && !cmd.Run("clip "+foreign.Id).Ok,
            "Ordinary matters go to the staff journal and private foreign records are not addressable under fog");
        g.Advance(40);
        check(!g.S.News.Concat(g.S.Journal).Any(n=>n.Topic=="press") &&
            !g.S.Timers.Keys.Any(k=>k.StartsWith("press/")),
            "No filler dispatch runs on a calendar interval");
        var n=g.S.News.Count;
        check(g.Declare(g.C("GER"),g.C("POL"),true).Ok && g.S.News.Count==n+1 &&
            g.S.News[^1] is {Topic:"war",Actor:"GER",Other:"POL"} &&
            cmd.Run("news 1").Message.Contains(g.S.News[^1].Title) &&
            g.S.News[^1].Conflict==g.Conflict("GER","POL")!.Id && g.S.News[^1].Evidence.Contains(g.Timestamp),
            "A real declaration reaches both the newspaper and CLI");
        g.Report("war","GER","POL",g.C("POL").Capital);
        check(g.S.News.Count==n+1 && g.S.Journal[^1].Topic=="war","Duplicate reports from the same crisis stay in the ledger");
        g.Report("liberate","GER","POL",Map.First(p=>p.Tag=="GER" && !p.IsHub).Id);
        check(g.S.News.Count==n+1,"Routine advances do not appear as national liberation stories");
        var oldSheet=new Simulation(5,"GER");
        oldSheet.S.HasJournal=false;
        var item=oldSheet.Report("fuel","GER");
        oldSheet.S.Journal.Clear();item.Topic="press";
        oldSheet.S.News.Add(item);
        oldSheet.S.Clippings.Add(item.Id);
        var loaded=Simulation.Deserialize(oldSheet.Serialize());
        check(loaded.S.News.All(story=>story.Topic!="press") && loaded.Archive("",4).Single().Id==item.Id &&
            loaded.Article(item.Id)?.Text==item.Text && loaded.S.News[0].Id==issue.Id,
            "A pre-upgrade clipping keeps its number and text without crowding current headlines");
        var live=Simulation.Deserialize(g.Serialize());
        check(live.Serialize()==g.Serialize() && live.S.News[0].Id==issue.Id && old==factory.Id,
            "Both ledgers survive a full round trip without renumbering archived decisions");
        var war=g.Conflict("GER","POL")!;
        var frozen=g.S.News.Single(n=>n.Conflict==war.Id);
        string evidence=frozen.Evidence;
        g.AdvanceHours(5);g.Peace(g.C("GER"),g.C("POL"),true);
        check(frozen.Evidence==evidence && g.S.News[^1].Topic=="peace" && g.S.News[^1].Hour==5 &&
            g.S.News[^1].Conflict==war.Id && g.Archive("交战记录").Any(n=>n.Id==frozen.Id),
            "A signed peace and the original declaration point to the same archived war without revising the first report");
        int count=g.S.News.Count;
        foreach(string topic in new[]{"bomb","factory","fuel","resist","discharge","air","capture","attack","redirect","muster"})
            g.Report(topic,"GER","POL",1,"业务回执。",severity:4);
        check(g.S.News.Count==count && !g.S.News.Any(n=>n.Text.Contains("业务回执")),
            "Even a high urgency field message requires an eligible event for the front page");
        var battle=Simulation.Practice("assault",44);
        var exercise=battle.S.Exercise!;
        battle.Direct(battle.Player!,exercise.Lead,"attack",exercise.Goal);
        battle.Direct(battle.Player!,exercise.Support,"support",exercise.Goal);
        battle.AdvanceHours(3);
        var fight=battle.S.Battles.Single(b=>b.To==exercise.Goal);
        var report=battle.S.Journal.Single(t=>t.Topic=="attack" || t.Topic=="siege");
        check(report.Hour==1 && battle.S.News.All(n=>n.Id!=report.Id) && fight.Active,
            "Initial contact remains a staff report even when a player controls one of the forces");
        foreach(int companies in new[]{1,3,4})
        {
            var siege=Simulation.Practice("assault",44);
            var commander=siege.Player!;
            int city=companies==4?siege.S.Exercise!.Goal:Find("唐山");
            var defence=siege.Controller(city);
            siege.Reassign(commander,Map[city].Adjacent,false);
            if(companies!=4)
                siege.MoveNow(commander,commander.Armies.Find(u=>u.Id==siege.S.Exercise!.Lead)!,Map[city].Adjacent[0]);
            siege.RemoveUnits(defence,0,false);
            for(int i=0;i<companies;i++)
            {
                var guard=siege.Raise(defence,"infantry",2,city);
                guard.Org=.025;guard.Strength=1;
            }
            siege.Direct(commander,siege.S.Exercise!.Lead,"attack",city);
            siege.AdvanceHours(1);
            var assault=siege.S.Battles.Single(b=>b.To==city);
            assault.AdvanceKm=assault.Km;assault.LastChange=1;assault.Progress=.96;
            siege.AdvanceHours(72,s=>s.Controller(city)==commander);
            var rolls=siege.S.Journal.Where(m=>m.Topic=="encircle" && m.Captured>0).ToList();
            var headlines=siege.S.News.Where(m=>m.Topic=="pocketlost").ToList();
            if(companies==4)
            {
                check(headlines.Count==0 && siege.S.News.Count(n=>n.Battle==assault.Id && n.Captured==assault.Prisoners)==1,
                    "The capital report includes every prisoner once without an earlier competing headline");
                continue;
            }
            check(rolls.Count==companies && rolls.Sum(m=>m.Captured)==assault.Prisoners &&
                headlines.Count==(companies==1?0:1) &&
                headlines.All(n=>n.Captured>=50000 && n.Captured==assault.Prisoners && n.Evidence.Length>0),
                $"Loss of {companies} isolated commands preserves actual returns and prints at most one major encirclement");
        }
        var expansion=new Simulation(80);expansion.S.GlobalAI=false;
        bool Opens(string a,string b)=>expansion.Declare(expansion.C(a),expansion.C(b),true).Ok;
        check(Opens("JAP","CHI") && Opens("GER","ENG") && expansion.S.WorldWarDay<0,
            "Unconnected European, African and Asian wars do not produce a combined world-war edition");
        expansion.AdvanceHours(7);
        check(Opens("FRA","GER") && Opens("GER","POL") &&
            expansion.S.News.Single(n=>n.Topic=="world") is {Hour:7} special &&
            special.Text.Contains("法国") && special.Text.Contains("英国") &&
            !special.Text.Contains("日本") && !special.Text.Contains("意大利"),
            "The world edition names only powers in the connected conflict after calls to arms");
        int rural=Map.First(p=>p.Name.EndsWith("·东北2")).Id;
        var news=expansion.Report("bridgehead","GER","FRA",rural,amount:"莱茵河");
        check(!news.Text.Contains('·') && news.Text.Contains("东北") && news.At==rural &&
            expansion.Archive(Map[rural].Name).Contains(news) && Simulation.DispatchPlace(121)==Map[121].Name,
            "Public dispatches hide parcel serials but keep their exact map locations and search keys");
        g.ValidateNewsroom();
    }
}
