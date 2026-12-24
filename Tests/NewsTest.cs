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
                headlines.All(n=>n.Captured>=50000 && n.Captured==assault.Prisoners && n.Evidence.Length>0 &&
                    n.Battle==assault.Id && n.Title.Contains("万人被俘")),
                $"Loss of {companies} isolated commands preserves actual returns and prints at most one major encirclement");
        }
        var blockade=new Simulation(82);blockade.S.GlobalAI=false;
        blockade.Declare(blockade.C("USA"),blockade.C("JAP"),true);
        blockade.AdvanceHours(27);
        var collapse=blockade.Report("maritimecollapse","JAP","USA",note:"海运通达率仅为 16%。");
        blockade.Annex(blockade.C("USA"),blockade.C("JAP"),"defeat");
        var folded=blockade.S.News.Single(x=>x.Topic=="defeat");
        check(!blockade.S.News.Contains(collapse) && blockade.S.Journal.Contains(collapse) &&
            folded.Text.Contains("16%") && folded.Text.Contains("1936-01-01") && folded.Photo==collapse.Photo &&
            folded.Hour==3 && !blockade.S.News.Any(n=>n.Text.Contains("政府宣战")),
            "A surrender after blockade retains the reported cause, actual dates and maritime illustration in one edition");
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
        // Manual orders over a real border. An empty sector is evidence of
        // movement, not proof of fighting. A declaration alone is neither.
        var front=new Simulation(32,"GER");front.S.GlobalAI=false;
        var invader=front.C("GER");var local=front.C("POL");
        front.RemoveUnits(invader,0,false);front.RemoveUnits(local,0,false);
        front.Declare(invader,local,true);
        var positions=Map.Where(p=>p.Tag==local.Tag && p.Adjacent.Any(i=>Map[i].Tag==invader.Tag))
            .OrderBy(p=>p.Latitude).ToArray();
        int routes=0;
        foreach(var site in positions.Where((p,i)=>i%Math.Max(1,positions.Length/10)==0))
        {
            int from=site.Adjacent.First(i=>Map[i].Tag==invader.Tag);
            var column=front.Raise(invader,"infantry",5,from);
            if(front.Direct(invader,column.Id,"attack",site.Id).Ok)routes++;
        }
        var resistance=front.Fork();
        foreach(var site in positions)resistance.Raise(resistance.C("POL"),"infantry",2,site.Id).Order="hold";
        check(routes>=5 && front.S.News.All(n=>n.Topic!="offensive" && n.Topic!="barbarossa"),
            "A war plan and dispatched orders alone do not make a front-page offensive");
        front.AdvanceHours(1);resistance.AdvanceHours(1);
        var drive=front.S.News.Single(n=>n.Topic=="offensive");
        var opposed=resistance.S.News.Single(n=>n.Topic=="offensive");
        check(drive.Hour==1 && drive.Battle>0 && drive.Conflict==front.Conflict("GER","POL")!.Id &&
            drive.Evidence.Contains("前线战报") && drive.Text.Contains("尚未收到") &&
            opposed.Text.Contains("波兰守军") && !opposed.Text.Contains("尚未收到"),
            "A broad attack distinguishes an unopposed advance from resistance on a verified axis");
        var campaign=Simulation.Deserialize(front.Serialize());
        campaign.Advance(3);
        check(campaign.S.News.Count(n=>n.Topic=="offensive")==1 &&
            campaign.S.News.All(n=>n.Topic!="barbarossa") && campaign.Article(drive.Id)?.Text==drive.Text,
            "The publication snapshot survives further movement and never assigns an unrelated codename");
        var north=new Simulation(12,"GER");
        north.S.GlobalAI=false;
        var sea=Oceans.Zone("NS")!;
        var coast=Oceans.Zone("CH")!;
        north.S.MerchantLosses.AddRange([new(0,sea.Id,"GER","ENG",8.5),new(0,coast.Id,"GER","ENG",9),
            new(0,sea.Id,"ITA","ENG",6)]);
        north.Advance(12);
        check(north.S.News.All(t=>t.Topic!="convoyloss") && north.LossesAtSea(sea.Id).Count()==1,
            "Distinct sea zones and raiders cannot pool small losses or leak a neutral's waybills");
        north.S.MerchantLosses.Add(new(24,sea.Id,"GER","ENG",7.5));
        north.Advance(12);
        var specialSea=north.S.News.Single(t=>t.Topic=="convoyloss");
        check(specialSea.At==0 && specialSea.Zone==sea.Id && specialSea.Text.Contains("16 艘") &&
            specialSea.Evidence.Contains("2 份") && north.Archive("@NS").Single()==specialSea &&
            north.Archive("@北海").Single()==specialSea && !north.Archive("@柏林").Contains(specialSea),
            "Convoy dispatches follow real shipping returns and navigate to the correct water rather than the capital");
        var last=Simulation.Deserialize(north.Serialize());
        last.S.MerchantLosses.Add(new(36,sea.Id,"GER","ENG",7));
        last.Advance(12);
        check(last.S.News.Count(t=>t.Topic=="convoyloss")==1 && last.LossesAtSea(sea.Id).Count()==3,
            "New sinkings stay in the naval ledger without reprinting an existing campaign");
        last.Advance(84);
        last.S.MerchantLosses.AddRange([new(132,sea.Id,"GER","ENG",8),new(132,sea.Id,"GER","ENG",11)]);
        last.Advance(12);
        check(last.S.News.Count(t=>t.Topic=="convoyloss")==1 && specialSea.ShipsLost==16,
            "A similar merchant loss in the same sea and campaign still stays off the front page after ninety days");
        last.S.MerchantLosses.AddRange([new(144,sea.Id,"GER","ENG",9),new(144,sea.Id,"GER","ENG",7)]);
        last.Advance(12);
        check(last.S.News.Count(t=>t.Topic=="convoyloss")==2 &&
            last.S.News.Single(t=>t.ShipsLost==35).Title.Contains("损失加重"),
            "Losses more than twice the published scale carry a new dated maritime return");
        var air=new Simulation(31);air.S.GlobalAI=false;
        void Flight(int day,string a,string b,int tile,double cost,double opposing)
        {
            air.S.Strikes.Add(new Strike{Day=day,Side=a,Target=b,Kind="bomb",At=tile,
                Attack=270,Defense=180,Lost=cost,Intercepted=opposing});
        }
        Flight(1,"GER","ENG",Find("伦敦"),14,8);
        Flight(1,"GER","ENG",Find("开罗"),15,6);
        Flight(1,"ITA","ENG",Find("伦敦"),14,8);
        air.Advance(1);
        check(air.S.News.All(n=>n.Topic!="airbattle"),"Air losses from unrelated opponents and theatres remain separate");
        Flight(2,"ENG","GER",Find("多佛"),17.2,18.4);
        Flight(2,"GER","ENG",Find("伦敦"),20.3,17.8);
        air.Advance(1);
        var high=air.S.News.Single(n=>n.Topic=="airbattle");
        check(high.AircraftLost==96 && high.Text.Contains("96 架") && high.Text.Contains("53 架") && high.Text.Contains("43 架") && high.Evidence.Contains("3 份") && high.At==Find("伦敦"),
            "A sustained air battle combines only opposing missions over the same local area");
        Flight(3,"ITA","ENG",Find("多佛"),103,32);
        air.Advance(1);
        check(air.S.News.Count(n=>n.Topic=="airbattle")==1 && air.S.Strikes.Any(f=>f.Lost==103),
            "Further allied raids in the same air campaign stay in the operational records");
        air.Advance(180);
        Flight(184,"ENG","GER",Find("伦敦"),70,70);
        air.Advance(1);
        check(air.S.News.Count(n=>n.Topic=="airbattle")==1,
            "Reversing the roles after the air cooldown does not reprint a routine local campaign");
        Flight(185,"GER","ENG",Find("多佛"),55,16);
        air.Advance(1);
        check(air.S.News.Count(n=>n.Topic=="airbattle")==2 &&
            air.S.News.Any(n=>n.AircraftLost==211 && n.Title.Contains("空战升级")),
            "A verified doubling of air losses justifies a fresh edition");
        g.ValidateNewsroom();
    }
}
