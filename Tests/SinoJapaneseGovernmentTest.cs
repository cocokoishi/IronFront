using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class SinoJapaneseGovernmentTest
{
    private static void Require(Result r)
    {
        if(!r.Ok)throw new InvalidOperationException(r.Message);
    }

    private static void Answer(Simulation game,string key,bool yes)
    {
        var q=game.S.Choices.Single(x=>x.Brief==key);
        Require(game.Decide(q.Id,yes?"a":"b"));
    }

    public static void Run(Action<bool,string> check)
    {
        var game=new Simulation(1936,"CHI");
        var china=game.C("CHI");var japan=game.C("JAP");var host=game.C("SIC");
        int original=china.Capital,hub=Find("武汉"),city=Find("重庆");
        Require(game.Declare(japan,china,true));Require(game.Coordinate(china,japan));
        game.S.GlobalAI=false;
        int days=game.RefugeSites(china).First(x=>x.At==hub).Days;
        Require(game.Evacuate(china,hub));
        double plant=china.Column!.Arms,shops=china.Column.Civil;
        var risk=game.Conference("sichuan");
        check(risk.Available && !game.Conference("riverseat").Available,
            "A host can discuss preparations while the first convoy is still in transit. "+risk.Block);
        Require(game.Propose("sichuan"));
        game.Switch("SIC");game.Advance(1);
        var refused=Simulation.Deserialize(game.Serialize());
        Answer(refused,"sichuan",false);refused.Switch("CHI");
        Answer(game,"sichuan",true);game.Switch("CHI");
        check(china.Column is { } caravan && caravan.At==original && !game.Conference("riverseat").Available &&
            game.Controller(city)==host,"Sichuan's permission changes neither the convoy's position nor local control");
        game.Advance(days-1);refused.Advance(days-1);
        check(china.WartimeSeat==hub && china.GovernmentAt==hub && china.Column==null &&
            game.R(hub).MovedArms==plant && game.R(hub).MovedCivil==shops &&
            !game.Conference("riverseat").Available,"Wuhan receives the actual machinery and can remain the wartime seat");
        Require(game.Reassign(japan,[original],false));
        Require(refused.Reassign(refused.C("JAP"),[original],false));
        var travel=game.Conference("riverseat");
        check(travel.Available && !refused.Conference("riverseat").Available &&
            refused.C("CHI").WartimeSeat==hub && refused.Controller(city).Tag=="SIC",
            "The loss of Nanjing cannot override a refusal by the provincial government. "+travel.Block);
        double atStart=china.Power;
        Require(game.Propose("riverseat"));Answer(game,"riverseat",true);
        var train=china.Column!;
        check(train.At==hub && train.Goal==city && train.Route.Count>2 && train.Next>game.D+6 &&
            china.Power<atStart && china.GovernmentAt==hub && train.Arms+game.R(hub).MovedArms==plant &&
            train.Civil+game.R(hub).MovedCivil==shops,
            "The next journey starts at Wuhan and may only load equipment already present there");
        int workshop=train.Workshop;
        var occupied=Simulation.Deserialize(game.Serialize());
        Require(occupied.Reassign(occupied.C("JAP"),[city],false));
        occupied.Advance(1);
        check(occupied.C("CHI").Column==null && occupied.C("CHI").WartimeSeat!=city &&
            occupied.Controller(city).Tag=="JAP","An occupied destination cannot receive the cabinet");
        var cut=Simulation.Deserialize(game.Serialize());int road=train.Route[0];
        Require(cut.Reassign(cut.C("JAP"),[road],false));
        cut.Advance(12);
        check(cut.C("CHI").WartimeSeat!=city && cut.C("CHI").GovernmentAt!=road &&
            (cut.C("CHI").Column is not {} stuck || stuck.Stranded>=0 || !stuck.Route.Contains(road)),
            "A severed route forces a detour or a halt instead of crossing an enemy checkpoint");
        int departure=game.D;
        var replay=Simulation.Deserialize(game.Serialize());
        game.Advance(120,_=>china.Column==null);replay.Advance(game.D-departure);
        check(game.D-departure>7 && china.WartimeSeat==city && game.Controller(city)==host &&
            game.R(city).MovedArms==0 && game.R(workshop).MovedArms==plant &&
            game.R(workshop).MovedCivil==shops && game.Serialize()==replay.Serialize(),
            "The cabinet arrives by road and domestic workshops retain exactly the first shipment");
        game.Validate();occupied.Validate();cut.Validate();refused.Validate();
    }
}
