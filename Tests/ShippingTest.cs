using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class ShippingTest
{
    private static Simulation Scenario()
    {
        var s=new Simulation(1936,"USA");
        s.S.GlobalAI=false;
        var c=s.Player!;
        if(!s.Allies(c,s.C("ENG")))s.Ally(c,s.C("ENG"),true);
        foreach(var a in c.Armies){a.Order="hold";a.Strength=.97;}
        c.Fuel=42000;
        c.Convoys=400;c.Yards=0;
        return s;
    }
    public static void Run(Action<bool,string> check)
    {
        int ny=Find("纽约"),liverpool=Find("利物浦"),dover=Find("多佛");
        var s=Scenario();var usa=s.Player!;
        var first=usa.Armies[0];var next=usa.Armies[1];
        s.MoveNow(usa,first,ny);s.MoveNow(usa,next,ny);
        var inspection=s.InspectPassage(usa,first,ny,liverpool);
        int needed=Simulation.HullsRequired(first);
        check(inspection.Issue=="" && inspection.Route.Length>1 && inspection.Days>13 &&
            inspection.Fuel>0 && inspection.Ships==needed,"A transatlantic passage uses port facilities, sea lanes and tonnage");
        usa.Convoys=needed+.01;
        check(s.CommandMany(usa,[first.Id,next.Id],"move",liverpool).Ok && first.Route[0]==liverpool,
            "The allied port is a reachable station, with no transatlantic land link");
        var idle=Simulation.Deserialize(s.Serialize());
        idle.CommandMany(idle.Player!,[first.Id,next.Id],"hold");
        idle.Advance(1);s.Advance(1);
        check(first.Afloat && first.At==ny && first.To==liverpool && usa.Convoys<1 &&
            Simulation.CommittedHulls(usa)==needed && !next.Afloat && next.Route[0]==liverpool &&
            usa.Fuel<=idle.Player!.Fuel-inspection.Fuel+.1,
            $"One booking consumes the lift, another formation stays in the queue ({first.Afloat}, {next.Afloat}, {usa.Convoys:N2} free, {idle.Player!.Fuel-usa.Fuel:N1}/{inspection.Fuel} fuel)");
        var trips=s.TroopPassages(usa).ToArray();
        check(trips.Length==2 && trips[0].AtSea && trips[1].Issue.Contains("运输船") &&
            new Desk(s).Run("transports USA").Ok,"Active and waiting ships have separate reports");
        var snapshot=s.Serialize();
        check(!s.CommandMany(usa,[first.Id,next.Id],"hold").Ok && !s.Direct(usa,first.Id,"auto").Ok &&
            !s.Split(usa,first.Id).Ok && snapshot==s.Serialize(),"Embarked formations do not accept conflicting land orders");
        int eta=first.Arrive;
        var copy=Simulation.Deserialize(snapshot);
        var lost=Simulation.Deserialize(snapshot);
        s.Advance(eta-s.D);copy.Advance(eta-copy.D);
        check(s.Serialize()==copy.Serialize() && first.At==liverpool && !first.Afloat && first.To==0 &&
            first.RestUntil>s.D && first.Order=="hold","Mid-ocean checkpoints resume through debarkation with a rest period");
        check(next.Afloat || usa.Convoys<Simulation.HullsRequired(next),"Released tonnage can serve the next scheduled transport");
        s.Validate();
        var navy=lost.Player!;var diverted=navy.Armies[0];
        lost.Advance(4);
        check(lost.Reassign(lost.C("GER"),[liverpool],false).Ok,"Change the destination while the troops are underway");
        lost.Advance(1);
        check(diverted.Convoy is {Diverted:>0} && diverted.To!=liverpool && lost.Friendly(navy,diverted.To) &&
            diverted.At==ny && diverted.Arrive>lost.D,"Lost ports force a timed diversion to an available berth");
        int substitute=diverted.To;
        lost.Advance(diverted.Arrive-lost.D);
        check(diverted.At==substitute && !diverted.Afloat && diverted.Order=="hold",
            "Rerouting neither teleports troops ashore nor continues a stale march");
        lost.Validate();
        var hostile=Scenario();var force=hostile.Player!;var group=force.Armies[0];var raider=hostile.C("GER");
        hostile.MoveNow(force,group,ny);
        hostile.Direct(force,group.Id,"move",dover);
        hostile.Advance(1);
        hostile.Declare(raider,force,true);
        int water=group.Convoy!.Zone;
        raider.FleetShare=new double[Oceans.Waters.Length];raider.FleetShare[water]=1;
        raider.Ships=500;raider.SeaMission="raid";force.Ships=0;
        double previous=group.Men;
        hostile.Advance(1);
        check(group.Convoy is {Lost:>0,Casualties:>0} && group.Men<previous &&
            hostile.Conflict(raider.Tag,force.Tag)!.LossB>0,"Local raiders cause recorded hull and personnel losses at sea");
        hostile.Validate();

        var joint=Scenario();var partner=joint.C("ENG");var actor=joint.Player!;var enemy=joint.C("GER");
        var helpers=actor.Armies[0];
        joint.Declare(enemy,partner,true);
        if(!actor.Hostile(enemy.Tag))joint.Declare(actor,enemy,true);
        joint.MoveNow(actor,helpers,ny);
        check(joint.AidForces(actor,partner,enemy,[helpers.Id],liverpool).Ok &&
            helpers.Host==partner.Tag && helpers.Route.Last()==liverpool,"A coalition partner can send genuine overseas garrisons");
        joint.Advance(1);
        check(helpers.Afloat && helpers.Arrive>joint.D,"The relief mission boards real ships");
        joint.Advance(helpers.Arrive-joint.D+3);
        var dock=joint.TraceSupply(actor,liverpool);
        check(helpers.At==liverpool && helpers.Host==partner.Tag && dock.Linked && dock.Stations[0].At==0 &&
            dock.Stations.Any(r=>r.Role=="盟港接卸" && r.Demand>0) && joint.SupplyAt(actor,liverpool)>.35,
            $"A visiting formation consumes home shipping and allied unloading capacity ({dock.Delivery:P0})");
        var without=Simulation.Deserialize(joint.Serialize());
        without.Player!.Convoys=0;
        check(!without.TraceSupply(without.Player!,liverpool).Linked,
            "A foreign unit does not inherit the host nation's inland supply depot");
        check(joint.RecallAid(actor,[helpers.Id]).Ok && helpers.Host=="" && helpers.Route.Count>0,
            "The relief order can be recalled through a return passage");
        joint.Advance(90);
        check(helpers.At==actor.Capital && !helpers.Afloat && helpers.Order=="hold",
            "Recall disembarks and completes the inland segment without repatriation");
        joint.Validate();
    }
}
