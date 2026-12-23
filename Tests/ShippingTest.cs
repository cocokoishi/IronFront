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
    private static Simulation WesternTheatre(string partner)
    {
        var s=new Simulation(227);
        foreach(var c in s.Active)c.Auto=false;
        var source=s.C("USA");var allies=s.C(partner);var enemy=s.C("GER");
        source.Auto=true;source.Fuel=78000;source.Ships=410;source.Convoys=750;
        enemy.Ships=0;
        source.Technologies.Add("landing");
        if(!s.Allies(source,allies))s.Ally(source,allies,true);
        s.Declare(enemy,allies,true);
        if(!source.Hostile(enemy.Tag))s.Declare(source,enemy,true);
        foreach(var army in source.Armies)
        {
            s.MoveNow(source,army,Find("纽约"));
            Simulation.ResetOrder(army);
        }
        return s;
    }
    private static void Staff(Action<bool,string> check)
    {
        var faced=WesternTheatre("FRA");
        var garrison=faced.C("GER");var visitors=faced.C("USA");
        garrison.Auto=true;garrison.Posture="hold";visitors.Auto=false;faced.S.InvasionAI=false;
        int gate=Origins["FRA"].First(i=>Map[i].Adjacent.Any(j=>faced.Controller(j)==garrison));
        foreach(var u in visitors.Armies)faced.MoveNow(visitors,u,gate);
        foreach(var army in garrison.Armies){army.Theatre="USA";army.Order="auto";}
        faced.Advance(12);
        int stranded=garrison.Armies.Where(u=>u.Theatre=="USA" && u.Order=="auto").Sum(u=>u.Divisions);
        check(faced.Controller(gate).Tag=="FRA" && stranded==0 && garrison.Armies.Any(u=>u.Theatre=="FRA" && u.Front>0),
            $"Visiting armies at a host border draw a screen at the host front, with {stranded} divisions chasing an inaccessible axis");
        var remnants=WesternTheatre("FRA");
        var partner=remnants.C("USA");var host=remnants.C("FRA");
        int pier=Find("布雷斯特");
        var friends=partner.Armies.Take(2).ToArray();
        foreach(var u in friends)remnants.MoveNow(partner,u,pier);
        check(remnants.Annex(remnants.C("GER"),host,"defeat").Ok && remnants.Controller(pier)==partner &&
            remnants.R(pier).Owner=="FRA" && friends.All(u=>u.At==pier && remnants.Friendly(partner,pier)) &&
            Map[pier].Adjacent.All(id=>remnants.Controller(id)!=partner),
            "Only the actual allied garrison retains its field when the host capitulates");
        remnants.Validate();
        var blockader=remnants.C("GER");var lead=blockader.Armies[0];
        remnants.S.GlobalAI=false;
        remnants.MoveNow(blockader,lead,Map[pier].Adjacent.First(n=>remnants.Controller(n)==blockader));
        check(remnants.Direct(blockader,lead.Id,"attack",pier).Ok,"A surrounded port is still a real battlefield");
        remnants.Advance(1);
        var battle=remnants.S.Battles.Single(e=>e.To==pier);
        int homePort=Find("纽约");int ships=friends.Sum(Simulation.HullsRequired);
        partner.SeaAccess=1;partner.Convoys=ships-1;
        string state=remnants.Serialize();
        check(!remnants.BreakOff(partner,pier,homePort).Ok && state==remnants.Serialize(),
            "An evacuation short one hull leaves all defenders, orders and fuel unchanged");
        partner.Convoys+=1;
        double fuel=partner.Fuel;
        var seaPlan=remnants.SeaExit(partner,pier,homePort);
        check(seaPlan.Available && seaPlan.Ships==ships && seaPlan.Days>3 && seaPlan.Fuel>0 &&
            remnants.BreakOff(partner,pier,homePort).Ok && battle.Embarked==friends.Sum(u=>u.Divisions) &&
            battle.Hulls==seaPlan.Ships && partner.Convoys<.01 && Math.Abs(fuel-partner.Fuel-seaPlan.Fuel)<.01 &&
            friends.All(u=>u.Convoy is {Evacuating:true} && u.At==pier && u.To==homePort && u.Arrive>remnants.D+2),
            "Withdrawal boards real transports, pays fuel once and leaves the receiving port empty until arrival");
        var resumed=Simulation.Deserialize(remnants.Serialize());
        remnants.Advance(3);resumed.Advance(3);
        check(remnants.Controller(pier)==blockader && friends.All(u=>u.Afloat) &&
            remnants.TroopPassages(partner).Count(t=>t.Evacuating)==friends.Length,
            "The departure port can fall with the evacuation still at sea");
        remnants.Advance(seaPlan.Days);resumed.Advance(seaPlan.Days);
        check(remnants.Serialize()==resumed.Serialize() && friends.All(u=>!u.Afloat && u.At==homePort) &&
            partner.Convoys>ships*.92,"An evacuation crosses the ocean, releases surviving ships and replays exactly");
        remnants.Validate();
        var west=WesternTheatre("FRA");var usa=west.C("USA");
        int home=usa.Divisions;
        west.Advance(12);
        var outbound=west.TroopPassages(usa).ToArray();
        check(outbound.Length>0 && outbound.All(r=>west.Controller(r.To).Tag=="FRA" && usa.Armies.Any(a=>a.Id==r.Id && a.Theatre=="GER")),
            "An autonomous overseas ally sails toward an accessible common front");
        var resume=Simulation.Deserialize(west.Serialize());
        west.Advance(84);resume.Advance(84);
        check(west.Serialize()==resume.Serialize(),"Coalition assignments, common piers and landings replay exactly");
        int abroad=usa.Armies.Where(a=>a.Afloat || Map[a.At].Tag!="USA").Sum(a=>a.Divisions);
        check(abroad>0 && abroad<=Math.Ceiling(usa.Divisions*.72) &&
            usa.Armies.Any(a=>!a.Afloat && Map[a.At].Tag=="FRA" && a.Supply>.27) &&
            usa.Armies.Where(a=>!a.Afloat && Map[a.At].Tag=="USA").Sum(a=>a.Divisions)>=home*.2,
            "The expedition both lands on the continent and leaves a home reserve");
        var crowded=WesternTheatre("FRA");var guests=crowded.C("USA");
        int metz=Find("梅斯");
        for(int n=0;n<12;n++)
        {
            var g=crowded.Raise(guests,"infantry",6,metz);
            g.Org=.09;g.Theatre="GER";g.Supply=.13;g.Stocks=.18;
        }
        crowded.Advance(48);
        var sent=guests.Armies.Where(a=>Map[a.At].Tag=="FRA").ToArray();
        check(sent.Select(a=>a.At).Distinct().Count()>=4 && sent.Where(a=>a.At==metz).Sum(a=>a.Divisions)<35 &&
            sent.Any(a=>a.At!=metz && a.Supply>.4),
            "Overloaded visitors rotate to allied sidings and spread to neighbouring front sectors");
        crowded.Validate();
        var navy=WesternTheatre("ENG");var america=navy.C("USA");var enemy=navy.C("GER");
        navy.Advance(12);
        var plan=navy.Conflict(america.Tag,enemy.Tag)!.Crossing(america.Tag);
        check(plan.To>0 && navy.Controller(plan.From)!=america && navy.Allies(america,navy.Controller(plan.From)) &&
            navy.Controller(plan.From).Hostile(enemy.Tag) &&
            navy.SailingKm(america,plan.From,plan.To)<=Simulation.AmphibiousRange(america),
            "Without a joint front an overseas ally may stage a landing from a co-belligerent port");
        west.Validate();navy.Validate();
    }

    public static void Run(Action<bool,string> check)
    {
        int ny=Find("纽约"),liverpool=Find("利物浦"),dover=Find("多佛");
        check(Ports.All(p=>Oceans.Harbor[p.Id]>=0 && Oceans.Approaches[p.Id].Length>0) &&
            Oceans.Harbor[Find("汉堡")]==Oceans.Zone("NS")!.Id && !Map[Find("巴库")].Port &&
            Oceans.Harbor[Find("马里乌波尔")]==Oceans.Zone("AZOV")!.Id,"Harbours enter navigable water instead of crossing dry land");
        var strait=Scenario();
        int azov=Oceans.Zone("AZOV")!.Id,black=Oceans.Zone("BS")!.Id;
        check(strait.SeaRoute(strait.Player!,azov,black).Length==2 &&
            strait.Declare(strait.Player!,strait.C("SOV"),true).Ok && strait.SeaRoute(strait.Player!,azov,black).Length==0,
            "The Kerch gate controls voyages between the Sea of Azov and the Black Sea");
        var s=Scenario();var usa=s.Player!;
        var first=usa.Armies[0];var next=usa.Armies[1];
        s.MoveNow(usa,first,ny);s.MoveNow(usa,next,ny);
        var inspection=s.InspectPassage(usa,first,ny,liverpool);
        int dunkirk=Find("敦刻尔克");
        int hamburg=Find("汉堡"),north=Oceans.Harbor[hamburg],channel=Oceans.Harbor[dover];
        var passage=new SeaCourse(hamburg,dover,[north,channel]);
        var homebound=new SeaCourse(dover,hamburg,[channel,north]);
        check(passage.Length is >500 and <750 && Math.Abs(passage.Length-homebound.Length)<.001 &&
            Enumerable.Range(0,101).All(k=>
            {
                var spot=passage.Position(k*.01);var back=homebound.Position(1-k*.01);
                return Math.Abs(spot.X-back.X)<.001 && Math.Abs(spot.Y-back.Y)<.001 && spot.Zone==back.Zone;
            }) && passage.Position(.5).Zone==north && passage.Position(.96).Zone==channel &&
            s.SailingKm(usa,hamburg,dover)>=passage.Length-.0001,
            "A Hamburg–Dover convoy follows the common sea boundary in both directions without passing Dover twice");
        check(Oceans.Coast(hamburg,Find("基尔"))==null &&
            Oceans.Coast(Find("马里乌波尔"),Find("塞瓦斯托波尔"))==null,
            "Short sea crossings cannot defeat the Danish or Kerch straits");
        var crossing=new SeaCourse(dunkirk,dover,[Oceans.Harbor[dover]]);
        var reverse=new SeaCourse(dover,dunkirk,[Oceans.Harbor[dover]]);
        check(crossing.Length is >35 and <105 && Math.Abs(crossing.Length-reverse.Length)<.01 &&
            Math.Abs(crossing.Position(.2).X-reverse.Position(.8).X)<.01 &&
            s.SailingKm(usa,dunkirk,dover)>=crossing.Length,
            "Nearby Channel ports follow reciprocal coastal tracks, without a detour to the sea zone centre");
        var course=new SeaCourse(ny,liverpool,inspection.Route);
        check(course.Length>4500 && course.Position(0).X==Oceans.Approaches[ny][0][0] &&
            course.Position(1).X==Oceans.Approaches[liverpool][0][0] &&
            course.Position(.5).Zone!=course.Position(0).Zone,"Strategic convoy risk and 3D positions share one continuous shipping track");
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
        Staff(check);
    }
}
