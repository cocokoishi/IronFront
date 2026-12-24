using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class PoliticalChoicesTest
{
    public static void Run(Action<bool,string> check)
    {
        static bool Same(double a,double b)=>Math.Abs(a-b)<.0001;
        static Simulation Blank()
        {
            var g=new Simulation(1411,"GER");
            g.S.GlobalAI=false;g.Player!.NextInitiative=900;
            return g;
        }
        static Incident Request(Simulation g,string key)
        {
            var ask=g.Convene(g.Player!,key);
            if(!ask.Ok)throw new Exception(key+" / "+ask.Message);
            return g.S.Choices.Single(q=>q.Key==key);
        }

        var game=Blank();var side=game.Player!;
        var desk=new Desk(game);var snapshot=game.Serialize();
        check(desk.Run("homefront").Ok && desk.Run("agenda").Ok && !desk.Run("domestic CHI").Ok &&
            !desk.Run("homefront shelter").Ok && !desk.Run("homefront airraid").Ok && snapshot==game.Serialize(),
            "The cabinet can quote domestic needs without raising false alarms, exposing another government or drawing on the RNG");
        var order=Request(game,"officers");
        double fuel=side.Fuel,ammo=side.Ordnance.Stock,xp=side.Experience,trained=side.Training;
        side.Fuel=0;snapshot=game.Serialize();
        var blocked=game.Examine(order);var choices=desk.Run("actions 内政");
        check(!blocked.FirstAllowed && blocked.SecondAllowed && blocked.Recommended=="b" &&
            !choices.Message.Contains($"decide {order.Id} a") && choices.Message.Contains($"decide {order.Id} b") &&
            !game.Decide(order.Id,"a").Ok && game.Serialize()==snapshot,
            "Changing stock after a proposal disables only the unaffordable order and a failed signature is atomic");
        side.Fuel=fuel;
        check(game.Decide(order.Id,"a").Ok && side.Fuel<fuel && side.Ordnance.Stock<ammo &&
            side.Home.DrillDays==14 && side.Experience==xp && side.Training==trained && !game.Decide(order.Id,"a").Ok,
            "Peacetime exercises draw real ammunition and fuel once, with no immediate training bonus");
        game.Advance(3);
        check(side.Home.DrillDays==11 && side.Experience>xp && side.Training>trained && !game.Convene(side,"officers").Ok,
            "A course gradually trains its participants and cannot be bought again while under way");
        game.Declare(side,game.C("POL"),true);game.Advance(1);
        check(side.Home.DrillDays==0,"Mobilization interrupts peacetime training");
        game.Validate();

        var quiet=Blank();var q=quiet.Player!;
        q.Training=1;q.Readiness=1;q.NextInitiative=1;
        quiet.Advance(45);
        check(quiet.HomeFront(q).Available.Length==0 && quiet.S.Choices.Count==0 && q.Home.Minutes.Count==0,
            "A country with no material pressure receives no random cabinet events");
        q.Training=.61;q.Readiness=.55;q.NextInitiative=quiet.D+1;quiet.AdvanceHours(32);
        check(quiet.S.Choices.Single(t=>t.Tag==q.Tag).Key=="officers","A real change in readiness raises an issue at the next review");
        quiet.S.Choices.Single(t=>t.Tag==q.Tag).Expire=quiet.D+1;
        quiet.Advance(1);
        check(!quiet.S.Choices.Any(t=>t.Tag==q.Tag) && q.Home.DrillDays==0 && q.Home.Minutes.Single().Answer=="b",
            "Expired training proposals preserve supplies and record the decision");
        var bot=new Simulation(1411);var b=bot.C("GER");
        b.NextInitiative=1;b.NextPlan=100;bot.AdvanceHours(32);
        check(b.Home.Minutes.Single() is {Key:"officers",Delegated:true,Answer:"a"} && b.Home.DrillDays==14 &&
            b.Ordnance.Stock<ammo && bot.S.Choices.Count==0,"AI cabinets sign the same funded training orders without interrupting observation");
        var stopped=Blank();var off=stopped.C("FRA");off.NextInitiative=1;off.Training=.31;
        stopped.AdvanceHours(32);
        check(off.Home.Minutes.Count==0,"Disabling the global AI prevents foreign cabinet orders");

        var science=Blank();var school=science.Player!;
        string tech=Simulation.Techs.Values.First(t=>t.Available(school) && t.Days>70).Id;
        science.Research(school,tech);
        var funding=Request(science,"university");double money=school.Bank;
        school.Bank=0;snapshot=science.Serialize();
        check(!science.Decide(funding.Id,"a").Ok && science.Serialize()==snapshot,
            "A laboratory cannot spend funds already committed to imports");
        school.Bank=money;
        double oldRate=science.CivilCapacity(school),research=Simulation.ResearchSpeed(school);
        check(science.Decide(funding.Id,"a").Ok && school.Studies[0].Progress==0 && school.Bank<money &&
            Same(science.CivilCapacity(school),oldRate*.92) && Same(Simulation.ResearchSpeed(school),research*1.15),
            "Loaned engineers slow real construction while speeding research instead of adding a block of days");
        science.Advance(23);var replay=Simulation.Deserialize(science.Serialize());
        science.Advance(22);replay.Advance(22);
        check(science.Serialize()==replay.Serialize() && school.Home.LabDays==0 && school.Studies[0].Progress>45,
            "The research loan expires after exactly 45 working days across a save boundary");

        var crisis=Blank();var c=crisis.Player!;
        c.Displaced=crisis.S.Displaced=80000;c.Home.Waiting=c.Home.Registered=5400;c.Losses=30000;
        var train=Request(crisis,"shelter");var houses=Request(crisis,"refugee");
        double rifles=c.Guns;double petrol=c.Fuel;
        check(crisis.Decide(train.Id,"a").Ok && crisis.Decide(houses.Id,"a").Ok && c.Fuel<petrol &&
            c.Guns==rifles && c.Home.Settled==0 && c.Recovered==0 && c.Home.TrainDays==21 && c.Home.HousingDays==30,
            "Medical trains and housing compete for existing resources, without instant recovery or equipment");
        crisis.Advance(1);
        check(c.Home.TrainShare>0 && c.Home.Wards.Count==1 && c.Home.Settled>0 && c.Displaced==80000 &&
            c.Home.Settled<80000 && c.Home.HousingDays==29,"Daily housing and treatment preserve historical displacement and casualty totals");
        crisis.Validate();

        var raid=Blank();var defender=raid.Player!;
        raid.Declare(defender,raid.C("ENG"),true);
        int city=defender.Capital,flak=raid.R(city).Flak;
        raid.Construct(defender,"rail",Find("汉堡"));
        raid.S.Strikes.Add(new Strike{Side="ENG",Target=defender.Tag,Kind="bomb",Damage=.06,At=city,Day=raid.D});
        var offer=Request(raid,"airraid");
        check(offer.At==city && raid.Decide(offer.Id,"a").Ok && defender.Building[0] is {Kind:"aa",Done:0} &&
            raid.R(city).Flak==flak,"A bomber report can prioritize a real construction job only at the threatened city");
        defender.WarDays=96;defender.Fatigue=42;
        double military=Simulation.MillRate(defender);
        var works=Request(raid,"strike");
        check(raid.Decide(works.Id,"a").Ok && Same(Simulation.MillRate(defender),military*.88) &&
            defender.Fatigue==42,"Rest days trade measured factory output for later fatigue relief");

        var coalition=new Simulation(32,"CHI");var host=coalition.Player!;
        coalition.Declare(coalition.C("JAP"),host,true);
        var council=coalition.S.Choices.Single(t=>t.Key=="joint");
        host.Power=0;snapshot=coalition.Serialize();
        check(!coalition.Examine(council).FirstAllowed && !coalition.Decide(council.Id,"a").Ok &&
            snapshot==coalition.Serialize(),"An unaffordable joint defense order remains on the agenda intact");
        host.Power=40;
        check(coalition.Decide(council.Id,"a").Ok && host.Bloc==Simulation.CommonFront && host.Power==15,
            "After funding the same invitation the cabinet can authorize joint defense exactly once");
    }
}
