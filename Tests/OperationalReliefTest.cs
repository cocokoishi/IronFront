using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class OperationalReliefTest
{
    private static void ScreenHandover(Action<bool,string> check)
    {
        var g=new Simulation(728,"FRA");
        foreach(var c in g.Active)c.Auto=false;
        var side=g.C("GER");var enemy=g.C("POL");
        var post=side.Capital;
        int rear=Map[post].Adjacent.First(i=>g.Controller(i)==side);
        g.RemoveUnits(side,0,false);
        g.Declare(side,enemy,true);
        side.Auto=true;side.Posture="rapid";
        Army Raise(string type,int at,string duty)
        {
            if(!g.Spawn(side,type,at,3).Ok)throw new Exception("Cannot form reserve");
            var u=side.Armies[^1];
            u.Magazine=u.DailyRounds*2;
            u.Order="auto";u.Post=u.Front=post;u.Duty=duty;u.Until=9;u.Theatre=enemy.Tag;
            return u;
        }
        var tank=Raise("armor",post,"screen");
        var relief=Raise("infantry",rear,"relief");
        relief.From=rear;relief.To=post;relief.Route=[post];relief.ArriveHour=5;
        g.AdvanceHours(4);
        check(tank.Duty=="screen" && relief.At==rear,
            "A relief dispatch does not release the armoured screen before physical arrival");
        var tired=Simulation.Deserialize(g.Serialize());
        tired.C(side.Tag).Armies.Single(u=>u.Id==relief.Id).Org=.24;
        g.AdvanceHours(1);tired.AdvanceHours(1);
        check(tank.Duty=="" && relief.At==post && relief.Duty=="relief" &&
            tired.C(side.Tag).Armies.Single(u=>u.Id==tank.Id).Duty=="screen",
            "Only formed infantry arriving on the same road can relieve a mobile rear guard");
        g.Validate();tired.Validate();
    }

    internal static void Run(Action<bool,string> check)
    {
        ScreenHandover(check);
        var game=new Simulation(722,"GER");
        foreach(var c in game.Active)c.Auto=false;
        var own=game.Player!;var other=game.C("POL");
        game.S.InvasionAI=false;
        int center=own.Capital;
        int post=Map[center].Adjacent.First(i=>Map[i].Adjacent.Length>=5 && !Map[i].Port);
        int[] threats=Map[post].Adjacent.Where(i=>i!=center && !Map[center].Adjacent.Contains(i)).Take(3).ToArray();
        int rear=Map[center].Adjacent.First(i=>i!=post && !Map[post].Adjacent.Contains(i) && !Map[i].IsHub &&
            !Map[i].Adjacent.Any(threats.Contains));
        game.RemoveUnits(own,0,false);game.RemoveUnits(other,0,false);
        game.Reassign(other,[post,..threats],true);game.Declare(own,other,true);
        game.Reassign(own,[post],true);own.Auto=true;own.Posture="hold";
        Army Raise(Simulation s,int tile,int size,bool available=false)
        {
            var c=s.Player!;
            if(!s.Spawn(c,"infantry",tile,size).Ok)throw new Exception("Invalid reserve position");
            var u=c.Armies[^1];
            u.Theatre=other.Tag;
            if(available)u.Order="auto";
            return u;
        }
        var guard=Raise(game,post,1);
        var relief=Raise(game,rear,2,true);
        var clean=game.Serialize();
        game.Advance(4);
        check(relief.Duty=="relief" && relief.Post==post && relief.At==rear && relief.Route.Count==2 &&
            relief.To==relief.Route[0] && relief.Route[^1]==post && guard.At==post && guard.Order=="hold" &&
            relief.ArrivesAt>game.TotalHours && relief.ArrivesAt+game.LegHours(own,relief,relief.To,post)<=game.TotalHours+7*24,
            "A reserve uses two real road legs to support a recently occupied three-sided position");
        var replay=Simulation.Deserialize(game.Serialize());
        game.Advance(7);replay.Advance(7);
        check(relief.At==post && relief.Order=="auto" && relief.Until>=game.D && relief.To==0 &&
            game.Serialize()==replay.Serialize(),"The relief guard arrives and holds the post across save and reload");

        var counter=Simulation.Deserialize(clean);
        var attack=counter.Player!;
        counter.RemoveUnits(attack,guard.Id,false);
        counter.Reassign(counter.C(other.Tag),[post],true);
        var storm=Raise(counter,center,1);
        counter.Direct(attack,storm.Id,"attack",post);
        counter.AdvanceHours(12*24,s=>s.Controller(post)==attack);
        var follow=attack.Armies.Single(u=>u.Id==relief.Id);
        check(storm.At==post && follow.Duty=="relief" && follow.At==rear && follow.DepartedAt==counter.TotalHours &&
            follow.ArrivesAt>counter.TotalHours && follow.Route.Count==2 && follow.Route[^1]==post,
            "An exposed victory requests a real relief march before the next staff review");
        var report=counter.S.BattleReports.Single(b=>b.To==post && b.Lead==storm.Id);
        check(report.Finish==counter.D && report.FinishHour==counter.Hour && report.Troops.All(t=>t.Unit!=follow.Id),
            "The new column cannot fight retroactively in the assault it is supporting");

        var through=Simulation.Deserialize(clean);
        var convoy=Raise(through,center,1);
        int onward=Map[post].Adjacent.First(i=>i!=center && through.Friendly(through.Player!,i));
        through.Direct(through.Player!,convoy.Id,"move",post);
        through.Waypoint(through.Player!,[convoy.Id],onward);
        convoy.RestUntil=4;
        through.Advance(4);
        check(convoy.To==post && convoy.Route[^1]==onward &&
            through.Player!.Armies.Single(u=>u.Id==relief.Id).Post==post,
            "A column merely passing through does not count as the incoming guard");

        var booked=Simulation.Deserialize(clean);
        var arriving=Raise(booked,center,2);
        booked.Direct(booked.Player!,arriving.Id,"move",post);arriving.RestUntil=4;
        booked.Advance(4);
        check(arriving.To==post && booked.Player!.Armies.Single(u=>u.Id==relief.Id).Post!=post,
            "A real guard already due at the post prevents duplicate dispatch");
        var ordered=Simulation.Deserialize(clean);
        ordered.Direct(ordered.Player!,relief.Id,"hold");
        ordered.Advance(4);
        check(ordered.Player!.Armies.Single(u=>u.Id==relief.Id) is {Order:"hold",Post:0,To:0},
            "Operational relief cannot take command of a manual garrison");
        var detached=Simulation.Deserialize(clean);var rearGuard=detached.Player!.Armies.Single(u=>u.Id==relief.Id);
        rearGuard.Post=rear;rearGuard.Duty="guard";rearGuard.Until=30;
        detached.Advance(4);
        check(rearGuard.At==rear && rearGuard.To==0 && rearGuard.Duty=="guard" && rearGuard.Post==rear,
            "An existing guard assignment is not a spare column for the new position");
        var human=Simulation.Deserialize(clean);
        human.Player!.Auto=false;human.Advance(4);
        check(human.Player.Armies.Single(u=>u.Id==relief.Id) is {Post:0,To:0},
            "A player without staff delegation retains the reserve");
        var broken=Simulation.Deserialize(clean);
        broken.EditSite("rail",post,0);broken.EditSite("damage",post,100);broken.EditSite("resistance",post,100);
        broken.Advance(4);
        check(broken.Player!.Armies.Single(u=>u.Id==relief.Id).Post!=post,
            "An overloaded and damaged approach cannot accept the additional reserve");

        // The threatened post is an old field, vacated by its garrison.
        // One reserve remains to protect the other posts in the sector.
        var breach=Simulation.Deserialize(clean);
        var force=breach.Player!;
        breach.RemoveUnits(force,guard.Id,false);
        breach.R(post).LastChange=-100;
        breach.EditSite("depot",post,1);
        var shoulders=Map[post].Adjacent.Where(i=>i!=center && breach.Controller(i)==force &&
            Map[i].Adjacent.Any(threats.Contains)).ToArray();
        foreach(int shoulder in shoulders)Raise(breach,shoulder,1);
        int third=Map[threats[0]].Adjacent.First(i=>i!=post && !Map[post].Adjacent.Contains(i) &&
            breach.Controller(i)==force);
        Raise(breach,third,1);
        var last=Simulation.Deserialize(breach.Serialize());
        int second=Map[center].Adjacent.First(i=>i!=post && i!=rear &&
            !Map[post].Adjacent.Contains(i) && !Map[i].IsHub && !Map[i].Adjacent.Any(threats.Contains));
        var spare=Raise(breach,second,2,true);
        breach.Advance(4);last.Advance(4);
        var backups=force.Armies.Where(u=>u.Id==spare.Id || u.Id==relief.Id).ToArray();
        check(shoulders.Length>=2 && backups.Count(u=>u.Post==post && u.To>0 && u.Route[^1]==post)==1 &&
            backups.Count(u=>u.Post==0 && u.To==0)==1,
            "An empty post between two occupied flanks can draw one of two nearby reserves");
        check(last.Player!.Armies.Single(u=>u.Id==relief.Id) is {Post:0,To:0},
            "Routine gap filling does not spend the last local reserve covering several other posts");

        var assembly=Simulation.Deserialize(clean);var side=assembly.Player!;
        side.Posture="balanced";side.Priority=threats[0];
        var point=side.Armies.Single(u=>u.Id==guard.Id);
        point.Order="auto";
        Raise(assembly,center,10);
        var plan=assembly.Conflict(side.Tag,other.Tag)!.For(side.Tag);
        plan.Goal=side.Priority;plan.Staging=post;plan.Path=[side.Priority];
        plan.IsOrder=true;plan.Mode="ordered";plan.Started=assembly.D;plan.Preparation=1;
        plan.DistanceKm=Distance(post,side.Priority);
        assembly.Advance(4);
        var column=side.Armies.Single(u=>u.Id==relief.Id);
        int arrival=column.Route.LastOrDefault();
        check(!plan.Advancing && plan.Waiting.Contains("主攻") && point.Duty=="reserve" &&
            column.Duty=="reserve" && column.At==rear && column.To>0 &&
            (arrival==post || Map[post].Adjacent.Contains(arrival) &&
                Map[arrival].Adjacent.Any(i=>assembly.Controller(i).Tag==other.Tag)),
            "An understrength operation reserves its second echelon before competing calls for local relief");
        assembly.Advance(4);
        check(column.At==arrival && !plan.Waiting.Contains("主攻地段") &&
            (plan.Advancing || plan.Waiting!=""),
            "Only the actual arrival at the assembly field or its flank resolves the manpower shortage");
        assembly.Validate();
    }
}
