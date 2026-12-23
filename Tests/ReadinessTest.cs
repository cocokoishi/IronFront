using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class ReadinessTest
{
    public static void Run(Action<bool,string> check)
    {
        var game=new Simulation(312,"GER");
        var c=game.Player!;var target=game.C("POL");
        int east=Find("莫斯科");
        double winter=Simulation.SeasonalRoads(c,east,new DateOnly(1940,1,1),42);
        double mud=Simulation.SeasonalRoads(c,east,new DateOnly(1940,3,2),45);
        double dry=Simulation.SeasonalRoads(c,east,new DateOnly(1940,6,10),80);
        c.Technologies.Add("winter");
        double gear=Simulation.SeasonalRoads(c,east,new DateOnly(1940,1,1),42);
        double rain=Simulation.SeasonalRoads(c,Find("南京"),new DateOnly(1940,6,10),80);
        check(dry>gear && gear>winter && dry>mud && dry>rain,
            "Route outlook follows local frost, thaw, monsoon, and actual winter equipment");
        string save=game.Serialize();
        var study=game.StudyCampaign(c,target);
        check(study.Staging>0 && study.Approach.Length>0 && study.Approach.All(i=>game.Controller(i)==target) &&
            study.Approach.Prepend(study.Staging).Zip(study.Approach).All(pair=>Map[pair.First].Adjacent.Contains(pair.Second)) &&
            game.Serialize()==save && new Desk(game).Run("staging POL").Ok && game.Serialize()==save,
            "A campaign study follows a contiguous border approach without orders, RNG or advance knowledge");
        check(!game.StudyCampaign(c,game.C("USA")).Available,
            "An overseas opponent needs a sea operation before a land approach exists");
        game.S.Agreements.Add(new Relation{A=c.Tag,B=target.Tag,Kind="trade",Goods="oil",Amount=99,Average=99});
        check(game.StudyCampaign(c,target).AssuredOil==study.AssuredOil,
            "Fuel imported from the intended opponent is not counted as secure wartime supply");
        game.S.Agreements.RemoveAt(game.S.Agreements.Count-1);
        foreach(var unit in c.Armies)unit.Org=.12;
        var unfit=game.StudyCampaign(c,target);
        check(!unfit.Available && unfit.Ready==0 && unfit.Needed>0,
            "An exhausted force cannot launch just because pressure is high and roads are clear");
        var alert=new Simulation(18,"CHI");
        var defenders=alert.Player!;var invader=alert.C("JAP");
        alert.Declare(invader,defenders,true);
        alert.RemoveUnits(invader,0,false);
        alert.RemoveUnits(defenders,0,false);
        int at=Map[defenders.Capital].Adjacent.First(i=>alert.Controller(i)==defenders);
        alert.Reassign(invader,[at],false);
        check(!alert.CapitalAlert(defenders,20).Urgent,
            "A nearby change of color without visible troops is insufficient evidence to evacuate");
        check(alert.Spawn(invader,"armor",at,6).Ok,"A visible armored column is at the approaches");
        var pressure=alert.CapitalAlert(defenders,20);
        alert.Spawn(defenders,"infantry",defenders.Capital,12);
        var shield=alert.CapitalAlert(defenders,20);
        check(pressure.Urgent && pressure.Mobile==6 && shield.Defenders==12 && shield.FrontDays>pressure.FrontDays &&
            new Desk(alert).Run("refuges").Message.Contains("沿线守备"),
            "The capital warning weighs visible mobile units, defensive strength and the convoy schedule");
        alert.Validate();
    }
}
