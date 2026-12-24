using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class FrenchSettlementTest
{
    private static void Require(Result r){if(!r.Ok)throw new Exception(r.Message);}
    private static bool Same(double x,double y)=>Math.Abs(x-y)<.0001;
    public static void Run(Action<bool,string> check)
    {
        var test=new Simulation(40,"FRA");
        var world=test.S;world.GlobalAI=false;
        var fr=test.C("FRA");var ger=test.C("GER");var britain=test.C("ENG");
        var vic=test.C("VIC");
        check(!vic.Exists && !test.Active.Any(c=>c.Tag is "VIC" or "CRO" or "SLO") &&
            !test.Propose("armistice").Ok,"No successor administration or armistice is available at the opening");
        Require(test.Declare(ger,fr,true));Require(test.Declare(ger,britain,true));
        Require(test.Reassign(ger,[121],false));
        check(!test.Propose("armistice").Ok,"A raid on Paris alone cannot partition France");
        Require(test.Reassign(ger,[122,125,127,128,129,131,132],false));
        check(test.Conference("armistice").Available,"The armistice requires a substantial actual breakthrough");
        var blocked=Simulation.Deserialize(test.Serialize());
        Require(blocked.Reassign(blocked.C("GER"),[145],false));
        check(!blocked.Propose("armistice").Ok,"Losing the southern seat closes the proposed Vichy settlement");
        var colony=fr.Armies.First();
        Require(test.MoveNow(fr,colony,156));
        int chosen=colony.Id;
        var frenchUnit=fr.Armies.Last();
        Require(test.MoveNow(fr,frenchUnit,147));
        var expedition=britain.Armies[0];Require(test.MoveNow(britain,expedition,133));
        Require(test.Propose("armistice"));
        test.Switch("GER");test.Advance(1);
        var q=world.Choices.Single(x=>x.Brief=="armistice");
        check(!vic.Active && q.Tag=="GER" && test.Examine(q).Decision.First.Contains("维希"),
            "Germany still has to accept the armistice before any boundary changes");
        var retreat=test.Fork();var axis=retreat.C("GER");var troops=retreat.C("FRA");
        var approach=Map[121].Adjacent.First(x=>retreat.Controller(x)==troops &&
            Map[x].Adjacent.Any(y=>retreat.Controller(y)==troops));
        var fallback=Map[approach].Adjacent.First(y=>retreat.Controller(y)==troops);
        var vanguard=retreat.Raise(axis,"armor",3,121);
        var column=retreat.Raise(troops,"infantry",5,approach);
        Require(retreat.Direct(axis,vanguard.Id,"attack",approach));
        retreat.AdvanceHours(1);
        Require(retreat.BreakOff(troops,approach,fallback));
        Require(retreat.Reassign(axis,[approach],false));
        check(column.Retreat!=null && retreat.Controller(column.At)==axis && retreat.Controller(column.To)==troops,
            "A French column can be on a road between an already occupied origin and a future armistice post");
        int eta=column.ArrivesAt;
        int hour=retreat.TotalHours;
        Require(retreat.Decide(q.Id,"a"));
        var result=retreat.S.BattleReports.SelectMany(t=>t.Retreats).Single(t=>t.Unit==column.Id);
        check(result.Outcome=="interned" && result.HaltedAt==hour && !troops.Armies.Contains(column) &&
            !retreat.C("VIC").Armies.Any(a=>a.Id==column.Id) && column.Retreat==null,
            "The armistice accounts for columns bound for surrendered posts at the signing hour");
        var terms=Simulation.Deserialize(retreat.Serialize());
        terms.AdvanceHours(eta-hour+1);
        check(!terms.S.Journal.Any(n=>n.Topic=="encircle" && n.Other=="FRA" && n.At==fallback) &&
            terms.S.News.Count(n=>n.Topic=="armistice")==1,
            "A column interned by treaty cannot be taken prisoner again at a later arrival hour");
        terms.Validate();
        var refuse=Simulation.Deserialize(test.Serialize());
        Require(refuse.Decide(q.Id,"b"));
        check(!refuse.C("VIC").Exists && refuse.Controller(147).Tag=="FRA" && refuse.C("GER").Hostile("FRA"),
            "The counterparty can refuse and continue the existing war");
        var recover=Simulation.Deserialize(test.Serialize());
        Require(recover.Reassign(recover.C("FRA"),[121],false));
        recover.Advance(1);
        check(!recover.C("VIC").Exists && !recover.S.Choices.Any(a=>a.Id==q.Id) &&
            recover.Conference("armistice").Note?.State==NoteStatus.Lapsed,
            "Recapturing Paris while diplomats talk voids the note without a vote");
        Require(recover.Reassign(recover.C("GER"),[121],false));
        recover.Advance(1);
        check(recover.Conference("armistice").Available && recover.S.PriorNotes.Single().State==NoteStatus.Lapsed,
            "A second genuine loss of Paris allows fresh armistice talks while preserving the earlier lapse");
        recover.Switch("FRA");Require(recover.Propose("armistice"));recover.Switch("GER");recover.Advance(1);
        var nextQuestion=recover.S.Choices.Single(i=>i.Brief=="armistice");
        Require(recover.Decide(nextQuestion.Id,"a"));
        var records=recover.ReadConferences("FRA",true).Where(f=>f.Terms.Key=="armistice").ToArray();
        check(records.Length==2 && records.Select(f=>f.Id).Distinct().Count()==2 &&
            records.Any(f=>f.Note!.State==NoteStatus.Lapsed) && records.Any(f=>f.Note!.State==NoteStatus.Signed) &&
            Simulation.Deserialize(recover.Serialize()).ReadConferences("FRA",true).Count(f=>f.Terms.Key=="armistice")==2,
            "Two separate conferences survive in the player's archive and after reloading");
        Require(refuse.Reassign(refuse.C("FRA"),[121],false));refuse.Advance(1);
        Require(refuse.Reassign(refuse.C("GER"),[121],false));refuse.Advance(1);
        check(refuse.Conference("armistice").Note?.State==NoteStatus.Declined &&
            !refuse.Conference("armistice").Available,"Losing Paris twice cannot erase an explicit refusal");
        double pop=fr.Population,ships=fr.Ships,air=fr.Aircraft,convoys=fr.Convoys,crews=fr.Crews;
        double oil=fr.Fuel,arms=fr.Guns,stores=fr.Ordnance.Stock;
        double captured=ger.Guns;
        var old=fr.Armies.ToDictionary(u=>u.Id,u=>u.At);
        int registry=world.NextArmy;
        Require(test.Decide(q.Id,"a"));test.Validate();
        check(fr.Active && vic.Active && vic.Capital==145 && fr.Capital==156 && fr.Hostile("GER") &&
            !vic.AtWar && !test.Allies(vic,ger) && !test.Allies(vic,fr),
            "The southern administration stays outside the war and Free France keeps fighting from Brazzaville");
        check(test.Controller(121)==ger && test.R(121).Owner=="FRA" && test.Controller(141)==ger &&
            test.Controller(147)==vic && test.Controller(151)==vic && test.Controller(160)==vic &&
            test.Controller(170)==fr && test.Controller(177)==fr && test.Controller(166)==fr,
            "Occupied Atlantic ports, Mediterranean France, North Africa, Indochina and rallying districts diverge");
        check(test.Controller(133)==britain && test.R(133).Owner=="FRA" && expedition.At==133,
            "An allied force holding a post neither evaporates nor gains the entire coastline");
        check(Same(fr.Population+vic.Population,pop) && Same(fr.Ships+vic.Ships,ships) &&
            Same(fr.Aircraft+vic.Aircraft,air) && Same(fr.Crews+vic.Crews,crews) &&
            Same(fr.Convoys+vic.Convoys,convoys) && Same(fr.Guns+vic.Guns,arms) && Same(fr.Fuel+vic.Fuel,oil) &&
            Same(fr.Ordnance.Stock+vic.Ordnance.Stock,stores) && Same(ger.Guns,captured),
            "Neither fleet nor munitions, people, aircraft, convoys or oil are created by the partition");
        check(fr.Armies.Any(u=>u.Id==chosen && u.At==156) && world.NextArmy==registry &&
            fr.Armies.Concat(vic.Armies).All(u=>old.TryGetValue(u.Id,out int at) && at==u.At) &&
            fr.Armies.Concat(vic.Armies).Select(u=>u.Id).Distinct().Count()==fr.Armies.Count+vic.Armies.Count,
            "No French division is copied or instantly transported to another continent");
        var save=test.Serialize();var next=Simulation.Deserialize(save);
        check(next.Serialize()==save && next.C("VIC").Jurisdiction.Length>0,"Both governments and their districts survive reload");
        next.Advance(12);next.Validate();
        check(next.C("FRA").Active && next.C("VIC").Active && next.C("FRA").VictoryLoss<.05 && !next.Conference("anton").Available,
            "Lost mainland districts do not retrigger collapse or automatic southern occupation");
        var anton=Simulation.Deserialize(save);
        Require(anton.Reassign(anton.C("ENG"),[151],false));
        Require(anton.Propose("anton"));
        anton.Switch("VIC");anton.Advance(1);
        Require(anton.Decide(anton.S.Choices.Single(x=>x.Brief=="anton").Id,"a"));anton.Validate();
        check(anton.Controller(145).Tag=="GER" && anton.Controller(151).Tag=="ENG" &&
            !Simulation.IsOverseas(anton.C("VIC"),anton.C("VIC").Capital),
            "Allied occupation in North Africa allows a second, independently approved southern occupation");
        Require(test.Reassign(fr,[121],false));
        test.Switch("VIC");Require(test.Propose("levies"));
        var count=fr.Divisions+vic.Divisions;
        Require(test.Decide(world.Choices.Single(x=>x.Brief=="levies").Id,"a"));
        test.Validate();
        check(world.Player=="FRA" && fr.Capital==121 && !vic.Active && test.Controller(145)==fr &&
            fr.Divisions==count && Same(fr.Ships,ships) && Same(fr.Guns,arms) && Same(fr.Population,pop),
            "A restored government reunites the real inventories and transfers player control");
    }
}
