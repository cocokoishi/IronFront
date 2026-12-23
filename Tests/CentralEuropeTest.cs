using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class CentralEuropeTest
{
    private static void Must(Result r){if(!r.Ok)throw new Exception(r.Message);}
    private static Simulation Crisis()
    {
        var g=new Simulation(79);
        g.S.GlobalAI=false;g.S.Tension=59;
        foreach(var c in g.Active)c.Power=500;
        var ger=g.C("GER");
        Must(g.Annex(ger,g.C("AUS"),"union"));
        ger.Aim="CZE";ger.Pressure=.91;ger.Readiness=.80;
        g.S.Pressures["GER/CZE"]=248;
        return g;
    }

    private static Incident Send(Simulation g,string key)
    {
        var terms=Simulation.Negotiations[key];
        g.Switch(terms.From);
        var result=g.Propose(key);
        if(!result.Ok)throw new Exception(key+" "+result.Message);
        if(!terms.Internal){g.Switch(terms.To);g.Advance(1);}
        return g.S.Choices.Single(q=>q.Brief==key);
    }
    private static void Vote(Simulation g,string key,bool yes=true)
    {
        var q=Send(g,key);
        Must(g.Decide(q.Id,yes?"a":"b"));g.Validate();
    }

    public static void Run(Action<bool,string> check)
    {
        var g=Crisis();var ger=g.C("GER");var cze=g.C("CZE");
        int size=g.Lands("CZE").Count;
        check(!g.Conference("sudeten").Available && g.Conference("whitehall").Available &&
            g.Conference("quai").Available && !g.Conference("prague").Available,
            "A live border crisis starts with independent allied consultations");
        Vote(g,"whitehall");Vote(g,"quai");
        var pending=Send(g,"sudeten");
        var belt=g.Conference("sudeten").Parcels;
        check(belt.Length>20 && belt.All(i=>Map[i].Tag=="CZE") && !belt.Contains(959) &&
            !belt.Contains(960) && !belt.Contains(961) && g.Lands("CZE").Count==size,
            "The demand covers frontier cells, with no land transferred before a reply");
        var counter=Simulation.Deserialize(g.Serialize());
        Must(counter.Decide(pending.Id,"b"));
        check(counter.C("CZE").Active && counter.Lands("CZE").Count==size && !counter.C("GER").Hostile("CZE") &&
            !counter.Conference("prague").Available && !counter.Conference("vienna").Available,
            "A refusal keeps the fortifications and removes downstream concessions");
        Must(g.Decide(pending.Id,"a"));
        check(cze.Active && g.Controller(959)==cze && g.Controller(960)==cze && g.Controller(961)==cze &&
            g.Controller(965)==ger && g.Controller(966)==ger && g.Lands("CZE").Count==size-belt.Length &&
            !g.Conference("prague").Available,"A settlement transfers only the declared belt and cannot immediately occupy Prague");
        Vote(g,"zaolzie");Vote(g,"vienna");
        check(g.Controller(2716).Tag=="POL" && g.Controller(962)==cze && g.Controller(964).Tag=="HUN" &&
            g.Controller(963)==cze && g.Controller(967)==cze,
            "Separate Polish and Hungarian claims do not transfer Ostrava, Bratislava or the entire eastern region");
        var federal=Simulation.Deserialize(g.Serialize());
        Vote(federal,"bratislava",false);
        check(!federal.C("SLO").Exists && !federal.Conference("carpathia").Available &&
            federal.Controller(963).Tag=="CZE","Preserving the federation prevents an automatic Carpathian takeover");
        double people=cze.Population,guns=cze.Guns;int troops=cze.Divisions;
        Vote(g,"bratislava");var slo=g.C("SLO");
        check(slo.Active && slo.Overlord=="GER" && slo.Capital==963 && g.Controller(963)==slo &&
            g.Controller(959)==cze && g.Controller(967)==cze && Math.Abs(cze.Population+slo.Population-people)<.01 &&
            Math.Abs(cze.Guns+slo.Guns-guns)<.01 && troops==slo.Divisions+cze.Divisions,
            "Slovakia forms from the actual remaining districts, people, stocks and units");
        Vote(g,"carpathia");Vote(g,"prague");
        check(g.Controller(967).Tag=="HUN" && g.Controller(959)==ger && g.R(959).Owner=="CZE" &&
            cze.Occupied && slo.Active && g.R(963).Owner=="SLO" && g.R(2716).Owner=="POL",
            "The occupation of Prague preserves earlier transfers, Slovak administration and a claim to liberation");
        Vote(g,"memel");
        check(g.Controller(Find("梅梅尔"))==ger && g.C("LIT").Active && g.Controller(1109).Tag=="LIT" &&
            g.Controller(1111).Tag=="LIT" && g.Controller(6426).Tag=="LIT",
            "The Memel handover affects a harbour strip, leaving Lithuania and inland districts intact");
        ger.Aim="POL";ger.Pressure=.63;
        var beforeDanzig=Simulation.Deserialize(g.Serialize());
        Vote(g,"danzig",false);
        check(g.Controller(935).Tag=="POL" && !ger.Hostile("POL") && !g.Agreement("GER","POL","pact"),
            "Danzig refusal does not itself declare a war");
        Vote(beforeDanzig,"danzig");
        check(beforeDanzig.Controller(935).Tag=="GER" && beforeDanzig.Controller(1995).Tag=="POL" &&
            !beforeDanzig.MayFight(beforeDanzig.C("GER"),beforeDanzig.C("POL")) &&
            !beforeDanzig.Friendly(beforeDanzig.C("GER"),1995),
            "A Polish compromise leaves the corridor and prohibits immediate hostilities or free passage");
        var defended=Crisis();
        Vote(defended,"whitehall",false);Vote(defended,"quai",false);
        var demand=Send(defended,"sudeten");
        check(defended.C("FRA").Guarantees.Contains("CZE") && defended.C("ENG").Guarantees.Contains("CZE") &&
            defended.Examine(demand).Recommended=="b","Concrete allied guarantees change the Czech recommendation");
        Must(defended.Decide(demand.Id,"b"));
        Must(defended.Declare(defended.C("GER"),defended.C("CZE"),true));
        check(!defended.Conference("sudeten").Available && defended.Lands("CZE").Count==size,
            "Fighting cannot silently implement a rejected border concession");
        var coast=Crisis();var actor=coast.C("GER");var enemy=coast.C("SOV");
        Must(coast.Reassign(actor,[1110],true));Must(coast.Annex(enemy,coast.C("LAT")));
        var depth=Simulation.Interests.Single(i=>i.Actor=="GER" && i.Kind=="depth");
        check(coast.Evaluate(actor,depth) is {Value:0} isolated && isolated.Reason.Contains("宽正面"),
            "A Baltic port bordering a newly transferred district is not a continental invasion route");
        Must(coast.Annex(actor,coast.C("POL")));
        check(!coast.Evaluate(actor,depth).Reason.Contains("宽正面"),
            "A broad connected mainland frontier can be evaluated for eastern operations");
        g.ValidateNewsroom();
    }
}
