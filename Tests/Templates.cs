using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class Templates
{
    public static void Run(Action<bool,string> check)
    {
        var game=new Simulation(29,"GER");var c=game.Player!;game.S.GlobalAI=false;
        var desk=new Desk(game);double xp=c.Experience;
        var original=game.Serialize();
        check(desk.Run("draftdesign 工兵试验 7 0 0 0 0 engineer").Ok &&
            !desk.Run("design 工兵试验 7 0 0 0 0 engineer").Ok &&
            !desk.Run("design 空师 0 0 0 0 0").Ok && game.Serialize()==original,
            "Forecasting a locked or invalid design never spends experience");
        check(desk.Run("design 突击群 0 0 3 6 0 radio").Ok && c.Designs[0] is {Id:"d1",Type:"armor",Width:21} &&
            c.Experience==xp-c.Designs[0].Xp && desk.Run("templates").Message.Contains("突击群") &&
            desk.Run("combatstats d1").Ok,"Custom formations spend experience and expose their own requirements");
        var design=c.Designs[0];
        c.Trucks=40000;c.Guns=100000;c.Tanks=6000;
        var stock=(c.Guns,c.Trucks,c.Tanks,c.Reserves);
        check(desk.Run("train d1 2").Ok && c.Guns==stock.Guns-design.Model.Guns*2 &&
            c.Reserves==stock.Reserves-design.Men*2 && c.Tanks==stock.Tanks-design.Model.Tanks*2 &&
            c.Trucks==stock.Trucks-design.Model.Trucks*2 && desk.Run("cancel train 1").Ok &&
            stock==(c.Guns,c.Trucks,c.Tanks,c.Reserves),"Training escrows and returns exactly the design-specific equipment and manpower");
        var first=c.Armies[0];var next=c.Armies[1];int tile=Find("柏林");
        game.MoveNow(c,first,tile);game.MoveNow(c,next,tile);
        double soldiers=c.Fielded+c.Reserves,vehicles=c.Trucks+c.Armies.Sum(u=>u.Divisions*u.Needs.Trucks*u.MotorPool);
        c.Tanks=0;first.Type=next.Type="infantry";
        string before=game.Serialize();
        check(!game.ConvertDivisions(c,[first.Id,next.Id],"d1").Ok && before==game.Serialize(),
            "Insufficient armor refuses the entire conversion with no partial withdrawals");
        c.Tanks=10000;
        soldiers=c.Fielded+c.Reserves;vehicles=c.Trucks+c.Armies.Sum(u=>u.Divisions*u.Needs.Trucks*u.MotorPool);
        check(game.ConvertDivisions(c,[first.Id,next.Id],"d1").Ok && first.Design==design &&
            Math.Abs(c.Fielded+c.Reserves-soldiers)<1e-6 &&
            Math.Abs(vehicles-c.Trucks-c.Armies.Sum(u=>u.Divisions*u.Needs.Trucks*u.MotorPool))<1e-6 &&
            first.RestUntil>game.D && next.RestUntil>game.D,
            "A refit conserves soldiers and trucks and requires time for retraining");
        check(desk.Run("train d1 1").Ok && desk.Run("retiretemplate d1").Ok &&
            c.Designs.Count==0 && first.Design==design && c.Recruits[0].Design==design,
            "Removing an old pattern leaves independent copies with serving and training formations");
        game.S.FastTraining=true;
        var fork=Simulation.Deserialize(game.Serialize());
        game.Advance(2);fork.Advance(2);
        check(game.Serialize()==fork.Serialize() && c.Armies.Count(a=>a.Design==design)==3 &&
            c.Armies.All(a=>a.Design!=design || a.Width==21 && a.Men<=a.Divisions*design.Men),
            "Training and deployed designs survive a save and cannot merge with a default formation");
        game.Validate();
    }
}
