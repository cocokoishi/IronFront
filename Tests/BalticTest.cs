using IronFront.Core;
using static IronFront.Core.Catalog;
internal static class BalticTest
{
    private static void Require(Result action){if(!action.Ok)throw new Exception(action.Message);}
    private static Simulation Crisis()
    {
        var g=new Simulation(1936,"SOV");g.S.GlobalAI=false;
        var east=g.C("SOV");var west=g.C("GER");
        g.S.Tension=70;
        east.Readiness=.75;east.Power=500;
        Require(g.Pact(west,east,true));Require(g.Declare(west,g.C("POL"),true));
        Require(g.Reassign(west,[937],false));
        return g;
    }

    private static void Vote(Simulation g,string key,bool yes)
    {
        var terms=Simulation.Negotiations[key];
        g.Switch(terms.From);Require(g.Propose(key));
        if(!terms.Internal){g.Switch(terms.To);g.Advance(1);}
        var item=g.S.Choices.Single(x=>x.Brief==key);Require(g.Decide(item.Id,yes?"a":"b"));
    }

    public static void Run(Action<bool,string> check)
    {
        var early=new Simulation(1936,"SOV");early.S.Tension=100;early.Player!.Readiness=.85;
        check(!early.Conference("tallinn").Available && !early.Conference("estonian").Available &&
            early.Evaluate(early.C("SOV"),Simulation.Interests.Single(i=>i.Actor=="SOV" && i.Target=="LAT")).Value==0,
            "An unrelated conflict cannot directly absorb the Baltic republics");
        var g=Crisis();
        var sov=g.C("SOV");var est=g.C("EST");
        Vote(g,"tallinn",true);
        check(g.HasStation(sov,est) && !g.HasStation(est,sov) && g.R(1103).Owner=="EST" &&
            g.Controller(1103)==est && !g.LaunchRight(sov,est,g.C("LAT")) &&
            g.Friendly(sov,1103) && !g.Friendly(est,237),
            "A Soviet base agreement permits a one-way deployment without sovereignty or third-country attack rights");
        Require(g.Reassign(g.C("GER"),[121],false));
        g.Advance(80);
        check(!g.Conference("estonian").Available,"A paper agreement and absent troops cannot occupy Estonia");
        int count=sov.Divisions;
        var unit=sov.Armies.First(u=>!u.Afloat && !u.Withdrawing(g.D));
        Require(g.MoveNow(sov,unit,1103));
        check(g.Conference("estonian").Available && sov.Divisions==count,"An existing deployed column can change the balance with no new divisions");
        var clone=Simulation.Deserialize(g.Serialize());
        Vote(clone,"estonian",false);
        check(clone.C("EST").Active && clone.R(1103).Control=="EST","Estonia can refuse an enforced government change");
        Vote(g,"estonian",true);
        check(!est.Active && est.Occupied && g.R(1103).Owner=="EST" && g.R(1103).Control=="SOV" &&
            g.S.Player=="" && unit.At==1103,"Military occupation keeps the local claim and does not repatriate the actual occupying unit");
        g.Validate();
        var fin=Crisis();
        check(!fin.Conference("karelia").Available,"An active Polish intervention cannot be double-booked for a second border ultimatum");
        Require(fin.Reassign(fin.C("SOV"),[948],false));
        Require(fin.Annex(fin.C("GER"),fin.C("POL"),"defeat"));
        var before=fin.Serialize();
        Vote(fin,"karelia",true);
        check(fin.R(8944).Owner=="SOV" && fin.R(8781).Owner=="FIN" && fin.R(1094).Owner=="FIN" &&
            !fin.MayFight(fin.C("SOV"),fin.C("FIN")) && !fin.Conference("helsinki").Available,
            "A voluntary two-way frontier adjustment protects Vyborg and removes the immediate cause for war");
        var refusal=Simulation.Deserialize(before);
        Vote(refusal,"karelia",false);
        check(refusal.R(8944).Owner=="FIN" && refusal.R(8781).Owner=="SOV" &&
            refusal.MayFight(refusal.C("SOV"),refusal.C("FIN")) && !refusal.C("FIN").AtWar,
            "A rejected exchange leaves both sides in place pending an independent war decision");
        var station=Crisis();Vote(station,"tallinn",true);
        station.Switch("");
        foreach(var side in station.Active)side.Auto=side.Tag=="SOV";
        station.S.GlobalAI=true;
        var troops=station.C("SOV");int strength=troops.Divisions;
        var field=station.S.Regions.Select(r=>r.Control).ToArray();
        station.Advance(6);
        var detachment=troops.Armies.FirstOrDefault(u=>u.Duty=="mission" && u.Post==1103);
        check(detachment!=null && detachment.At!=1103 && detachment.Route.Count>0 && station.Friendly(troops,detachment.At) &&
            strength==troops.Divisions && Origins["EST"].All(i=>station.R(i).Control==field[i]),
            "A base receives real marching orders without instantaneous deployment or conquest");
        var replay=Simulation.Deserialize(station.Serialize());
        station.Advance(35);replay.Advance(35);
        check(station.Serialize()==replay.Serialize(),"A foreign garrison on the road replays exactly after a save");
        station.Validate();station.ValidateNewsroom();
    }
}
