using IronFront.Core;

internal static class MusterTest
{
    public static void Run(Action<bool,string> check)
    {
        static bool Same(double left,double right)=>Math.Abs(left-right)<.00001;
        var world=new Simulation(772,"USA");var c=world.Player!;
        world.S.GlobalAI=false;c.Power=590;
        var desk=new Desk(world);
        var snapshot=world.Serialize();
        var proposal=world.Bill(c,true,1);
        check(c.Conscription==0 && proposal.Available && proposal.Pending>1e6 && proposal.Days>30 &&
            !world.Bill(c,true,5).Available && !world.ChangeLaw(c,true,5).Ok && desk.Run("laws").Ok &&
            desk.Run("muster").Ok && snapshot==world.Serialize(),"Read-only law quotes and ineligible laws preserve the entire state");
        double balance=c.Reserves;
        check(world.ChangeLaw(c,true,1).Ok && c.Reserves==balance && Same(c.DraftBalance,proposal.Pending) &&
            Same(c.Stability,proposal.Stability) && Same(c.Power,590-proposal.Cost) &&
            Same(world.CivilCapacity(c),proposal.Civil) && Same(Simulation.MillRate(c),proposal.Military),
            "A signed law has the quoted industrial cost and registers people without instant reinforcements");
        world.Advance(1);
        check(c.DraftBalance>0 && c.Reporting>0 && Same(c.Reporting+c.DraftBalance,proposal.Pending) &&
            c.Reserves<balance+proposal.Pending*.1,"Only one day's processing capacity enters the pool");
        var save=Simulation.Deserialize(world.Serialize());
        world.Advance(37);save.Advance(37);
        check(world.Serialize()==save.Serialize() && world.Personnel(c).Days<proposal.Days,
            "The same cohorts report after an interrupted call-up");
        var before=c.Reserves+c.DraftBalance;
        check(world.ChangeLaw(c,true,0).Ok && Same(c.Reserves+c.DraftBalance,before-proposal.Pending) &&
            c.DraftBalance==0,"Reversal cancels outstanding registrations before releasing the existing reserve");
        var empty=new Simulation(407,"GER");var g=empty.Player!;
        empty.S.GlobalAI=false;g.Power=600;g.Reserves=0;
        check(empty.ChangeLaw(g,true,0).Ok && g.DraftBalance<0 && empty.Personnel(g).OverQuota>0 &&
            empty.ChangeLaw(g,true,2).Ok && g.DraftBalance==0 && g.Reserves==0,
            "Reducing a fully committed quota then restoring it cannot mint a second reserve");
        g.Reserves=14000;g.Guns=12000;
        check(empty.Enlist(g,"infantry",1).Ok && empty.Personnel(g).Training==14000 &&
            empty.ChangeLaw(g,true,0).Ok && empty.CancelRecruit(g,0).Ok && g.Reserves==0 &&
            empty.ChangeLaw(g,true,2).Ok && Same(g.DraftBalance,14000),
            "Returning trainees settle their service obligations and cannot be counted twice");
        double claim=g.Mobilized+g.Reserves+g.DraftBalance;
        double maturing=empty.Personnel(g).Maturing;
        empty.Advance(5);
        check(Same(g.DraftBalance,0) && Same(g.Mobilized+g.Reserves,claim+maturing*5),
            "A partial batch is clipped at authorization and includes troops sent directly to vacancies");
        var crisis=Simulation.Deserialize(empty.Serialize());
        crisis.Player!.VictoryLoss=.54;
        check(crisis.Personnel(crisis.Player).Intake<empty.Personnel(g).Intake,
            "Occupied districts slow the reporting rate without changing an already signed quota");
        world.Validate();empty.Validate();
    }
}
