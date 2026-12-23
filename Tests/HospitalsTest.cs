using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class HospitalsTest
{
    public static void Run(Action<bool,string> check)
    {
        static bool Same(double a,double b)=>Math.Abs(a-b)<.00001;
        var game=new Simulation(47,"CHI");
        var china=game.Player!;var enemy=game.C("EHB");
        game.S.GlobalAI=false;
        game.Declare(china,enemy,true);
        var army=china.Armies[0];var guard=enemy.Armies[0];
        int bridge=Find("通县");
        game.MoveNow(china,army,Find("北平"));game.MoveNow(enemy,guard,bridge);
        army.Org=guard.Org=.98;army.Strength=guard.Strength=1;
        army.Order=guard.Order="hold";
        game.Direct(china,army.Id,"attack",bridge);game.Advance(1);
        var row=game.Hospitals(china);
        check(row.Evacuated>0 && row.Casualties>row.Evacuated && Same(row.Waiting,row.Evacuated) &&
            row.InCare==0 && row.Recovered==0,"A field engagement evacuates only its accessible wounded and returns no one on the same day");
        game.Advance(1);
        var first=game.Hospitals(china);
        var desk=new Desk(game);var snapshot=game.Serialize();
        check(first.Admitted>0 && Same(first.InCare,first.Admitted) && first.Schedule[0].Due==game.D+first.Days &&
            desk.Run("hospitals").Ok && !desk.Run("wards EHB").Ok && game.Serialize()==snapshot,
            "Medical reports show dated admissions and withhold hostile registers without changing the game");
        game.Validate();

        var calm=new Simulation(73,"GER");
        var side=calm.Player!;calm.S.GlobalAI=false;
        side.NextInitiative=300;
        foreach(var force in side.Armies)force.Strength=1;
        var service=side.Home;
        double beds=calm.Hospitals(side).Capacity;
        double candidates=service.Registered=service.Waiting=8*beds;
        side.Losses=5*candidates;
        var extra=Simulation.Deserialize(calm.Serialize());
        extra.Player!.Home.TrainDays=21;
        calm.Advance(1);extra.Advance(1);
        var ordinary=calm.Hospitals(side);var priority=extra.Hospitals(extra.Player!);
        check(ordinary.Admitted>0 && Same(ordinary.Admitted*3,priority.Admitted) &&
            priority.Unfit<ordinary.Unfit && priority.TrainShare>.1199 && ordinary.TrainShare==0,
            "Additional trains draw on rail capacity, admit three groups and reduce preventable disability");
        int wait=ordinary.Schedule.First().Due-calm.D;
        calm.Advance(wait-1);
        var ready=calm.Hospitals(side);
        check(ready.Waiting<.01 && ready.Recovered==0 &&
            Same(ready.Evacuated,ready.InCare+ready.Unfit) && Same(ready.InCare,ready.Next30),
            "A full convalescence interval must elapse and the manpower forecast counts only scheduled releases");
        double people=side.Reserves;
        double natural=calm.Personnel(side).Maturing;
        var replay=Simulation.Deserialize(calm.Serialize());
        calm.Advance(1);replay.Advance(1);
        check(Same(side.Reserves-people,ordinary.Admitted+natural) && Same(side.Recovered,ordinary.Admitted) &&
            Same(side.Losses,5*candidates) && replay.Serialize()==calm.Serialize(),
            "The recovery date survives a reload and restores reserves without reducing cumulative casualties");
        calm.Advance(14);
        check(side.Home.Wards.Count==0 && Same(service.Registered,side.Recovered+service.Unfit),
            "Every registered patient has one disposition and cannot be released twice");
        var lower=new Simulation(46,"GER");var country=lower.Player!;
        foreach(var force in country.Armies)force.Strength=1;
        country.Home.Wards.Add(new(1,1450));country.Home.Registered=1450;country.Losses=8000;
        lower.S.GlobalAI=false;country.DraftBalance=-10000;
        people=country.Reserves;natural=lower.Personnel(country).Maturing;
        lower.Advance(1);
        check(Same(country.Reserves,people) && Same(country.DraftBalance,-10000+1450+natural),
            "Above-quota recoveries are discharged before adding people to the reserve");
        lower.Validate();calm.Validate();extra.Validate();
    }
}
