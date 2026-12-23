using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class Coalitions
{
    public static void Run(Action<bool,string> check)
    {
        var s=new Simulation(1936,"CHI");
        var host=s.Player!;var enemy=s.C("JAP");
        s.Declare(enemy,host,true);
        var invite=s.S.Choices.Single(q=>q.Key=="joint");
        double cost=host.Power;
        check(host.Bloc=="" && s.Decide(invite.Id,"a").Ok && host.Power==cost-25 &&
            host.Bloc==Simulation.CommonFront,"The player chooses whether to form a joint council");
        var partners=Simulation.RegionalCommands.Select(s.C).Where(c=>s.Allies(host,c)).ToList();
        check(partners.Count>=3 && partners.All(c=>c.Hostile(enemy.Tag)) &&
            partners.SelectMany(c=>c.Armies).Any(u=>u.Host==host.Tag && u.Route.Count>0 && u.At!=u.Front) &&
            partners.All(c=>c.Armies.Where(u=>u.Host!="").Sum(u=>u.Divisions)<c.Divisions),
            "Regional commands mobilize real columns and retain troops at home");
        var fixedForce=partners.SelectMany(c=>c.Armies).First(u=>u.Host==host.Tag && u.Route.Count>0);
        s.Advance(1);
        check(fixedForce.To>0 && Map[fixedForce.At].Adjacent.Contains(fixedForce.To),
            "Allied reinforcement starts by crossing a real land border");
        var donor=s.C("SIC");int total=donor.Divisions;
        int goal=Find("武汉");
        double power=host.Power;
        check(s.AskForces(host,donor,enemy,goal).Ok && host.Power==power-12 &&
            donor.Armies.Any(u=>u.Host==host.Tag && u.Front==goal) && donor.Divisions==total &&
            !s.AskForces(host,donor,enemy,goal).Ok && host.Power==power-12,
            "A targeted request may redirect an existing column, spending power only on acceptance");
        s.Peace(host,enemy,true);
        check(partners.SelectMany(c=>c.Armies).All(u=>u.Host=="") && partners.Any(c=>c.Hostile(enemy.Tag)),
            "A separate truce ends all expeditions to that host without ending allied wars");
        s.Validate();

        var local=new Simulation(55,"SIC");
        var home=local.Player!;var nation=local.C("CHI");var opponent=local.C("JAP");
        local.Declare(opponent,nation,true);
        var question=local.S.Choices.Single(q=>q.Key=="joinfront");
        var rejected=Simulation.Deserialize(local.Serialize());
        rejected.Decide(question.Id,"b");rejected.Advance(24);
        check(!home.AtWar && !rejected.Player!.AtWar && !rejected.S.Choices.Any(q=>q.Key=="joinfront"),
            "The player can decline a regional call and is not invited again during the same war");
        check(local.Decide(question.Id,"a").Ok && home.Hostile(opponent.Tag) && home.Armies.All(u=>u.Host==""),
            "Joining another faction does not give the AI command of player troops");
        local.S.GlobalAI=false;
        var march=home.Armies[0];
        int[] selected=[march.Id];
        int hub=Find("武汉");
        string before=local.Serialize();
        check(!local.AidForces(home,nation,opponent,selected,opponent.Capital).Ok &&
            local.Serialize()==before && local.AidForces(home,nation,opponent,selected,hub).Ok &&
            march.Front==hub && march.Route.Count>1,"An unreachable relief order is atomic, while inland routes are traversed");
        var start=march.At;
        var broken=Map[hub].Adjacent.Where(i=>local.Friendly(home,i)).ToArray();
        local.Reassign(opponent,broken,false);
        local.Advance(8);
        check(march.Host=="CHI" && march.At!=hub && march.Route.Count==0 &&
            !local.S.Movements.Any(m=>m.Id==march.Id && m.Kind=="return"),
            "A severed command route waits for relief and cannot bypass an encirclement");
        local.Reassign(nation,broken,false);
        local.Advance(8);
        check(march.Front==hub && march.Route.Count>0 && march.To>0,
            "An opened road restores the original destination at the next council");
        var fork=Simulation.Deserialize(local.Serialize());
        local.Advance(120);fork.Advance(120);
        check(local.Serialize()==fork.Serialize() && march.At==hub && march.At!=start,
            "A mid-march save arrives at the same place on the same schedule");
        check(new Desk(local).Run("recall all").Ok && march.At==hub && march.Order=="move" &&
            march.Host=="" && march.Objective==home.Capital,"Recall all affects only the deployed expedition");
        local.Validate();

        var demo=new Simulation(1936,"SIC");
        demo.S.GlobalAI=false;
        var command=demo.Player!;var ally=demo.C("CHI");var invader=demo.C("EHB");
        demo.Ally(command,ally,true);demo.Declare(invader,ally,true);demo.Declare(command,invader,true);
        int tile=Find("北平"),near=Find("南苑"),baseTile=Find("通县");
        var relief=command.Armies[0];var lead=invader.Armies[0];
        foreach(var u in ally.Armies)demo.MoveNow(ally,u,ally.Capital);
        demo.MoveNow(command,relief,near);demo.MoveNow(invader,lead,baseTile);
        demo.AidForces(command,ally,invader,[relief.Id],tile);
        demo.Estimate(invader,[lead.Id],tile,out var early);
        demo.Advance(15);
        demo.Estimate(invader,[lead.Id],tile,out var now);
        check(early!=null && now!=null && early.Garrison.Divisions==0 && now.Garrison.Divisions>0 &&
            relief.At==tile && now.Garrison.Divisions+now.Garrison.Reserve==relief.Divisions,
            "No phantom defenders appear until the expedition has physically arrived");
        demo.Direct(invader,lead.Id,"attack",tile);demo.Advance(1);
        check(command.Losses>0 && ally.Losses==0 && demo.S.Battles.Concat(demo.S.BattleReports)
            .Any(e=>e.To==tile && e.Troops.Any(p=>p.Tag=="SIC" && p.Unit==relief.Id && p.Loss>0)),
            "Allied soldiers fighting under their own flag are charged to their home roster");
        demo.Validate();
    }
}
