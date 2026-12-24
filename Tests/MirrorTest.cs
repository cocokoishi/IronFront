using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class MirrorTest
{
    public static void Run(Action<bool,string> check)
    {
        CampaignRunner.Prepare();
        var ui=new Simulation(183,"GER");
        var snapshot=ui.Serialize();
        var world=ui.Fork();
        check(world.Serialize()==snapshot && !ReferenceEquals(world.R(600),ui.R(600)) &&
            !ReferenceEquals(world.Player!.Armies[0],ui.Player!.Armies[0]) &&
            !ReferenceEquals(world.Player.Production,ui.Player.Production),
            "The simulation fork has equal data and separate mutable field state");
        var formation=ui.Player!.Armies[0];var original=ui.Player;
        world.AdvanceHours(16);
        world.Direct(world.Player!,formation.Id,"move",Find("马格德堡"));
        world.AdvanceHours(36);
        world.Reassign(world.C("POL"),[Find("柏林")],false);
        check(ui.Serialize()==snapshot,"Worker edits never leak into the rendered world");
        ui.PublishFrom(world);
        check(original==ui.Player && formation==ui.Player.Armies[0] && ui.Controller(Find("柏林")).Tag=="POL" &&
            ui.Lands("POL").Contains(Find("柏林")) && ui.Serialize()==world.Serialize(),
            "A publication refreshes land indexes while preserving the controlled country and formation");
        ui.Validate();
        var prior=world.Player!.Armies[1];
        var removed=ui.Player!.Armies[0];var surviving=ui.Player.Armies[1];
        world.Player.Armies.RemoveAt(0);prior.Org=.322;
        ui.PublishFrom(world);
        check(surviving==ui.Player.Armies[0] && surviving.Org==.322 && prior!=surviving && removed.Id!=surviving.Id &&
            ui.Serialize()==world.Serialize(),"A shifted roster retains live unit identities without aliasing a detached army");
        var board=new Simulation(222,"GER");
        for(int i=1;i<=144;i++)
            board.S.BattleReports.Add(new Engagement{Id=i,Finish=1,Troops=[new(){Unit=i,Line=[new()]}],
                Retreats=[new WithdrawalLog{Unit=i}]});
        var later=board.Fork();var kept=board.S.BattleReports[130];var division=kept.Troops[0].Line[0];
        later.S.BattleReports.RemoveAt(4);
        later.S.BattleReports[129].Retreats[0].Outcome="arrived";
        later.S.BattleReports.Add(new Engagement{Id=145,Finish=2});
        board.PublishFrom(later);
        check(board.S.BattleReports[129]==kept && kept.Troops[0].Line[0]==division &&
            kept.Retreats[0].Outcome=="arrived" && kept!=later.S.BattleReports[129] &&
            board.Serialize()==later.Serialize(),"Rolling battle reports retain nested allocations while late withdrawal updates still copy");
        var display=Simulation.Practice("assault",44);var task=display.S.Exercise!;
        display.Direct(display.Player!,task.Lead,"attack",task.Goal);
        display.Direct(display.Player!,task.Support,"support",task.Goal);
        var copy=display.Fork();var runner=new CampaignRunner();
        void Wait()
        {
            if(!SpinWait.SpinUntil(()=>runner.Ready,TimeSpan.FromSeconds(60)))
                throw new TimeoutException("Campaign worker");
        }
        runner.Start(display,new(Battles:true),24*10,0);
        Wait();
        check(display.TotalHours==0 && runner.Receive(display,out var first) && first is {Hours:1,Contact:>0,Interrupted:true} &&
            display.TotalHours==1,"Fast playback stops on the hour of the player's first contact");
        copy.AdvanceHours(1);
        check(display.Serialize()==copy.Serialize(),"An automatic stop and a manual step select the same initial front");
        runner.Start(display,default,96,0);
        runner.Interrupt();
        display.S.Fog=false;
        Wait();
        check(!runner.Receive(display,out _) && display.Hour==1 && !display.S.Fog,"A cancelled batch cannot overwrite a new command");
        copy.S.Fog=false;
        for(int i=0;i<10;i++)
        {
            runner.Start(display,default,19,0);
            copy.AdvanceHours(19);Wait();
            if(!runner.Receive(display,out var result) || result.Hours!=19 || display.Serialize()!=copy.Serialize())
                throw new Exception("Independent tactical clocks diverged at "+i);
        }
        check(true,"Repeated publications across combat, supplies, commands and nightfall match a synchronous replay");
        runner.Start(display,default,1,0);Wait();
        check(!runner.Receive(ui,out _) && ui.Serialize()==world.Serialize(),"Loading a different world discards any outstanding result");
        bool unrelated=false;
        try{ui.PublishFrom(new Simulation(183,"GER"));}catch(InvalidOperationException){unrelated=true;}
        check(unrelated && ui.Serialize()==world.Serialize(),"Two new campaigns with the same seed cannot share a background result");
        runner.Start(display,default,48,0);
        runner.Stop();
        check(!runner.Busy && display.Serialize()==copy.Serialize(),"Shutdown cancels and joins the writer without publishing another hour");
        var player=new Simulation(1411,"GER");player.S.GlobalAI=false;player.Player!.NextInitiative=1;
        var policy=new ClockPolicy(Headlines:true);
        var wake=policy.Run(player,240);
        check(wake.Hours==32 && wake.Interrupted && player.Hour==8 && player.S.Choices.Count==1,
            "Five-speed batches cannot skip an unacknowledged cabinet question");
        player.S.Day=89;player.S.Hour=23;
        var day=new ClockPolicy(Autosave:true,SeenChoice:int.MaxValue);
        var boundary=day.Run(player,48);
        check(boundary.Hours==1 && boundary.Autosave && day.Run(player,8).Hours==8,
            "Autosave requests occur once at midnight, not every hour of the ninetieth day");
    }
}
