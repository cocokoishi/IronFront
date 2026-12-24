using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class FrontOrderTest
{
    public static void Run(Action<bool,string> check)
    {
        var g=new Simulation(568);
        foreach(var n in g.Active)n.Auto=false;
        var side=g.C("GER");var foe=g.C("POL");g.S.InvasionAI=false;
        g.RemoveUnits(side,0,false);g.RemoveUnits(foe,0,false);
        g.Declare(side,foe,true);
        var war=g.Conflict(side.Tag,foe.Tag)!;
        var fields=g.Lands(side.Tag).Where(i=>Map[i].Adjacent.Any(j=>g.Controller(j)==foe) &&
            g.SupplyAt(side,i)>.55).ToArray();
        side.Readiness=side.Supply=side.Training=1;
        side.Auto=true;side.NextPlan=side.NextInitiative=90;side.Posture="rapid";
        foreach(int i in fields)
        foreach(string type in new[]{"infantry","armor"})
        {
            var u=g.Raise(side,type,3,i);
            u.Org=u.Strength=1;u.Magazine=u.DailyRounds*4;
            u.Theatre=foe.Tag;u.Front=i;
        }
        g.Advance(4);
        var op=war.For(side.Tag);
        var orders=op.Fronts.SelectMany(f=>f.Orders).ToArray();
        check(op.Fronts.Count>=2 && op.Fronts.All(f=>f.Line.Contains(f.Anchor) &&
            f.Line.ToHashSet().SetEquals(g.FrontSector(side,foe,f.Anchor)) &&
            f.Orders.All(o=>f.Line.Contains(o.From) && f.Units.Contains(o.Lead) && g.Controller(o.To)==foe)) &&
            op.Fronts.SelectMany(f=>f.Line).Distinct().Count()==op.Fronts.Sum(f=>f.Line.Length),
            "The staff draws separate connected sectors, using the same frontier graph as a manual order");
        var assigned=orders.SelectMany(o=>o.Support.Prepend(o.Lead)).ToArray();
        check(orders.Length>=2 && assigned.Length>orders.Length && assigned.Distinct().Count()==assigned.Length &&
            orders.All(o=>o.State=="queued" && o.Start>g.TotalHours && o.Start<=g.TotalHours+24) &&
            op.Fronts.All(f=>f.Orders.Select(o=>o.Start).Distinct().Count()<=1),
            "Each sector gives coordinated orders without spending one support group on two axes");
        string saved=g.Serialize();
        var desk=new Desk(g);
        check(desk.Run("frontorders GER").Message.Contains("待发") && g.Serialize()==saved,
            "Observers can read actual pending axes without changing the simulation");
        var spectator=Simulation.Deserialize(saved);
        spectator.Switch("POL");var view=new Desk(spectator);
        check(!view.Run("frontorders GER").Ok && !view.Run("operations GER").Ok,
            "An opposing player cannot retrieve pending commands through other reports");
        int first=orders.Min(o=>o.Start),last=orders.Max(o=>o.Start);
        var chosen=orders.First(o=>o.Start==first);
        var overrideGame=Simulation.Deserialize(saved);
        overrideGame.Direct(overrideGame.C(side.Tag),chosen.Lead,"hold");
        var delegated=Simulation.Deserialize(saved);
        delegated.Switch(side.Tag);
        check(new Desk(delegated).Run("delegate on").Ok,"The player can retain staff control of already scheduled axes");
        var noAmmo=Simulation.Deserialize(saved);
        noAmmo.C(side.Tag).Armies.Single(a=>a.Id==chosen.Lead).Magazine=0;
        var reload=Simulation.Deserialize(saved);
        g.AdvanceHours(first-g.TotalHours-1);
        check(!g.S.Battles.Any(b=>orders.Any(o=>o.Lead==b.Lead)),
            "A plotted attack is not a battle until its common start signal");
        foreach(var sim in new[]{g,reload,overrideGame,noAmmo,delegated})sim.AdvanceHours(last-sim.TotalHours);
        check(orders.Any(o=>o.State=="active" && o.Support.Length>0) &&
            orders.Where(o=>o.State=="active").All(o=>g.S.Battles.Any(b=>b.Id==o.Battle && b.BeganAt==o.Start &&
                b.From==o.From && b.To==o.To && b.Lead==o.Lead && b.AssignedSupport!.SequenceEqual(o.Support))) &&
            g.Serialize()==reload.Serialize(),"Combat begins on the recorded axes at their ordered hours, including after reload");
        foreach(var changed in new[]{overrideGame,noAmmo})
        {
            var updated=changed.Conflict(side.Tag,foe.Tag)!.For(side.Tag).Fronts.SelectMany(f=>f.Orders);
            check(updated.Single(o=>o.Lead==chosen.Lead) is {State:"cancel",Reason.Length:>0} &&
                changed.S.Battles.All(b=>b.Lead!=chosen.Lead) && updated.Any(o=>o.State=="active"),
                "A new hold or ammunition shortage cancels its own approach without stopping a neighbour");
            changed.Validate();
        }
        check(delegated.S.Battles.Any(e=>e.Lead==chosen.Lead && e.To==chosen.To && e.BeganAt==chosen.Start),
            "An explicitly delegated army executes the same plotted order after a change of command");
        delegated.Validate();g.Validate();reload.Validate();
    }
}
