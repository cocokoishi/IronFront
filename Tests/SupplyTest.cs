using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class SupplyTest
{
    private static void ScheduledCargo(Action<bool,string> check)
    {
        var game=new Simulation(39,"JAP");
        var owner=game.Player!;
        game.S.GlobalAI=false;
        int hub=Find("横滨"),island=Find("塞班");
        game.RemoveUnits(owner,0,false);owner.Convoys=240;owner.Fuel=38000;
        game.Spawn(owner,"infantry",hub,4);
        var troop=owner.Armies[0];
        check(game.Direct(owner,troop.Id,"move",island).Ok && game.MilitaryConvoys(owner)==0 &&
            game.BusyStations(owner,true).Any(s=>s.At==0 && s.Demand>4) &&
            game.MilitaryConvoys(owner)==0,"A forecast includes the island's round trip but a march order does not reserve daily cargo yet");
        game.Advance(1);
        check(troop.Afloat && Simulation.CommittedHulls(owner)>0 && game.MilitaryConvoys(owner)==0,
            "A formation aboard a troop convoy cannot also draw rations through the destination quay");
        game.Advance(troop.Arrive-game.D+1);
        string before=game.Serialize();
        double used=game.MilitaryConvoys(owner);
        check(troop.At==island && !troop.Afloat && used>0 && used<owner.Convoys &&
            Simulation.CommittedHulls(owner)==0 && game.MilitaryConvoys(owner)==used && game.Serialize()==before,
            "After arrival only the recurring freight claim remains and reporting it has no side effects");
        game.Spawn(owner,"infantry",island,18);
        game.EditSite("port",island,1);
        var limited=game.TraceSupply(owner,island);
        var quay=limited.Stations[^1];
        var ships=limited.Stations[0];
        double routine=game.MilitaryConvoys(owner);
        check(quay.At==island && quay.Share<1 && ships.Share==1 &&
            Math.Abs(routine-owner.Convoys*ships.Demand*quay.Share/ships.Capacity)<1e-7,
            "A small port does not tie up hulls for a cargo it cannot accept");
        game.RemoveUnits(owner,0,false);
        check(game.MilitaryConvoys(owner)==0,"Removing a garrison releases its committed supply tonnage immediately");
    }

    public static void Run(Action<bool,string> check)
    {
        ScheduledCargo(check);
        var game=new Simulation(14,"GER");var side=game.Player!;
        game.S.GlobalAI=false;
        game.RemoveUnits(side,0,false);
        var candidates=Map[side.Capital].Adjacent.Where(i=>Map[i].Tag==side.Tag && !Map[i].IsHub).ToArray();
        int near=candidates[0],other=candidates[1];
        game.EditSite("rail",near,1);game.EditSite("rail",other,1);
        game.Spawn(side,"infantry",near,7);
        var basic=game.TraceSupply(side,near);
        check(basic.Source==side.Capital && basic.Stations.Length==2 && basic.Stations.All(s=>s.Demand==7) &&
            basic.Bottleneck==null,"Every delivery uses the depot and the actual track once");
        game.Spawn(side,"armor",near,15);
        var concentrated=game.TraceSupply(side,near);
        check(concentrated.Bottleneck?.At==near && concentrated.Stations.All(s=>s.Demand==29.5) &&
            concentrated.Delivery<basic.Delivery*.56,"Armored divisions overload a shared branch in proportion to their cargo");
        game.EditSite("damage",near,54);
        var hit=game.TraceSupply(side,near);
        check(hit.Share<concentrated.Share && hit.Delivery<concentrated.Delivery,
            "Damage reduces throughput and delivery, even when the route still exists");
        game.EditSite("damage",near,0);
        game.MoveNow(side,side.Armies.Last(),other);
        var split=game.TraceSupply(side,near);
        check(split.Delivery==basic.Delivery && split.Stations[0].Demand==29.5 && split.Stations[1].Demand==7 &&
            game.TraceSupply(side,other).Stations[^1].Demand==22.5,
            "Moving a column relieves only the old branch while the shared hub still serves both");
        var desk=new Desk(game);
        check(desk.Run($"supplyline {other}").Message.Contains("线路通过率") &&
            desk.Run("bottlenecks").Message.Contains("超载"),"Route and congestion commands expose the same live loads");
        game.EditSite("rail",other,4);
        check(game.TraceSupply(side,other).Bottleneck==null,"Expanding the local line clears congestion");
        game.EditSite("rail",other,1);
        game.Spawn(side,"armor",other,24);
        game.Spawn(side,"armor",other,24);
        var heavy=game.TraceSupply(side,other);
        check(heavy.Stations.All(s=>s.Share<1) && heavy.Share==heavy.Stations.Min(s=>s.Share),
            "A consignment is rationed at its tightest constraint only");
        game.RemoveUnits(side,side.Armies.Last().Id,false);
        check(game.TraceSupply(side,other).Share>heavy.Share,
            "Removing divisions releases reservations immediately");

        var booking=new Simulation(53,"GER");
        booking.S.GlobalAI=false;
        var sender=booking.Player!;
        booking.RemoveUnits(sender,0,false);
        booking.Spawn(sender,"infantry",sender.Capital,8);
        var receivers=sender.Armies.Single();
        receivers.Stocks=Simulation.StorageLimit(sender,receivers);
        booking.Advance(1);
        var quiet=booking.TraceSupply(sender,sender.Capital).Stations[^1].Demand;
        check(Math.Abs(quiet-.41*8)<1e-7,
            "A stocked peacetime garrison occupies only its daily consumption on the railway");
        var unchanged=booking.Serialize();
        var full=booking.BusyStations(sender,true);
        check(full.Single().Demand==8 && booking.BusyStations(sender).Single().Demand==quiet &&
            new Desk(booking).Run("bottlenecks GER peak").Message.Contains("满负荷预计") && booking.Serialize()==unchanged,
            "Peak estimates use the full combat load but never overwrite today's cargo reservations");
        int destination=Map[sender.Capital].Adjacent.First(i=>booking.Controller(i)==sender && !Map[i].IsHub);
        booking.Direct(sender,receivers.Id,"move",destination);
        check(booking.BusyStations(sender,true).Any(s=>s.At==destination && s.Demand==8) &&
            booking.BusyStations(sender).All(s=>s.At!=destination),
            "The projected station serves an ordered destination, while the daily load stays at the origin");
        booking.Direct(sender,receivers.Id,"hold");
        booking.Declare(sender,booking.C("POL"),true);
        receivers.Stocks=0;
        booking.Advance(1);
        double accumulating=booking.TraceSupply(sender,sender.Capital).Stations[^1].Demand;
        check(Math.Abs(accumulating-.83*8)<1e-7 && receivers.Stocks<=.2800001,
            "A rested wartime unit replenishes from spare throughput without requesting a full assault load");
        receivers.LastCombat=booking.D;
        booking.Advance(1);
        check(receivers.Request==1 && booking.TraceSupply(sender,sender.Capital).Stations[^1].Demand==8,
            "An engaged unit reserves a full combat load");
        double manifest=receivers.RequestedCargo;
        booking.Split(sender,receivers.Id);
        check(Math.Abs(sender.Armies.Sum(u=>u.RequestedCargo)-manifest)<1e-7,
            "The booked tonnage splits with the field formation");
        var second=sender.Armies.Last();
        second.Request=.55;second.Issued=.32;receivers.Issued=.8;
        double booked=sender.Armies.Sum(u=>u.RequestedCargo);
        double delivered=sender.Armies.Sum(u=>u.RequestedCargo*u.Issued);
        check(booking.Merge(sender,receivers.Id,second.Id).Ok && Math.Abs(receivers.RequestedCargo-booked)<1e-7 &&
            Math.Abs(receivers.RequestedCargo*receivers.Issued-delivered)<1e-7,
            "Merging columns with different orders conserves both ordered cargo and actual delivery");
        var parallel=new Simulation(35,"GER");
        var country=parallel.Player!;
        parallel.RemoveUnits(country,0,false);
        var freights=Origins[country.Tag].Where(i=>!Map[i].IsHub)
            .Select(i=>parallel.TraceSupply(country,i)).Where(l=>l.Stations.Length>=3 && l.Stations[0].At>0)
            .GroupBy(l=>l.Stations[1].At).OrderByDescending(g=>g.Count()).First().Take(7).ToArray();
        foreach(var line in freights)
            parallel.Spawn(country,"infantry",line.Destination,7);
        var loaded=freights.Select(l=>parallel.TraceSupply(country,l.Destination)).ToArray();
        var common=freights[0].Stations[1];
        double singleTrack=common.Capacity/(7*freights.Length);
        check(loaded.All(line=>line.Share>singleTrack),
            "Parallel routing delivers a larger fraction than concentrating every consignment on the original track");
        check(loaded.Any(l=>l.ExtraKm>.01) && loaded.All(l=>l.Linked && l.Stations[^1].At==l.Destination),
            "Idle rails can take a longer route to bypass a saturated junction");
        var claims=new Dictionary<int,double>();
        foreach(var line in loaded)
        {
            var track=line.Stations.Select(x=>x.At).ToArray();
            check(track.Distinct().Count()==track.Length &&
                track.Zip(track.Skip(1)).All(pair=>Map[pair.First].Adjacent.Contains(pair.Second)),
                "A diverted supply run uses connected track with no repeated stop");
            foreach(int stop in track)claims[stop]=claims.GetValueOrDefault(stop)+7;
        }
        var active=parallel.BusyStations(country);
        check(active.Length==claims.Count && active.All(s=>s.Demand==claims[s.At]),
            "Summing the route manifests reproduces all station reservations after diversions");
        var copyLines=Simulation.Deserialize(parallel.Serialize());
        check(loaded.All(line=>copyLines.TraceSupply(copyLines.Player!,line.Destination).Distance==line.Distance),
            "Diversion choices survive a save boundary without storing the forecast");
        var sea=new Simulation(14,"JAP");var japan=sea.Player!;
        sea.S.GlobalAI=false;
        sea.RemoveUnits(japan,0,false);japan.Convoys=100;
        int saipan=Find("塞班"),truk=Find("特鲁克");
        sea.Spawn(japan,"infantry",saipan,7);
        var island=sea.TraceSupply(japan,saipan);
        double shortHaul=sea.MilitaryConvoys(japan);
        var single=Simulation.Deserialize(sea.Serialize());
        single.MoveNow(single.Player!,single.Player!.Armies[0],truk);
        double longHaul=single.MilitaryConvoys(single.Player!);
        check(shortHaul>0 && longHaul>shortHaul && single.TraceSupply(single.Player!,truk).Stations[^1].Demand==7,
            "The longer voyage takes more ship-days to sustain equal daily unloading");
        sea.Spawn(japan,"infantry",truk,7);
        double combined=sea.MilitaryConvoys(japan);
        check(Math.Abs(shortHaul+longHaul-combined)<1e-7,
            "Independent overseas garrisons reserve the sum of both round trips");
        japan.Convoys=longHaul+shortHaul*.25;
        var scarce=sea.TraceSupply(japan,saipan);
        check(island.Source==saipan && island.Share==1 && scarce.Bottleneck is {At:0} &&
            Math.Abs(sea.MilitaryConvoys(japan)-japan.Convoys)<1e-7 &&
            scarce.Delivery<island.Delivery && sea.TraceSupply(japan,truk).Share==scarce.Share,
            "Two island ports cannot each claim all of the same country's convoys");
        sea.EditSite("port",saipan,0);
        var isolated=sea.TraceSupply(japan,saipan);
        check(!isolated.Linked && isolated.Stations.Length==0 && isolated.Delivery<=.12 &&
            sea.TraceSupply(japan,truk).Share==1 && Math.Abs(sea.MilitaryConvoys(japan)-longHaul)<1e-7,
            "A closed harbor cuts off the outpost and frees the remaining shipping");
        var garrison=japan.Armies.First(u=>u.At==saipan);
        var remaining=garrison.Stocks;
        var forecast=sea.ReadySupply(japan,garrison);
        check(forecast>.85 && sea.ReadySupply(japan,garrison)==forecast && garrison.Stocks==remaining,
            "A freshly cut off garrison can draw on its carriage and previews never debit it");
        sea.Advance(1);
        check(garrison.Stocks<remaining && garrison.Stocks>remaining-1 && garrison.Issued<=.12 && garrison.Supply>.85,
            "The daily ration consumes stocks once despite a route outage");
        sea.Advance(22);
        check(garrison.Stocks==0 && garrison.Supply<.2,
            "An isolated formation loses its sustainment advantage after exhausting its carried stocks");
        sea.EditSite("port",saipan,3);
        japan.Convoys=95;
        sea.Advance(9);
        check(garrison.Stocks>0 && garrison.Issued>.6 && garrison.Supply>.9,
            "Restored shipping gradually replenishes the garrison");
        var extra=garrison.Stocks*garrison.Divisions;
        check(sea.Split(japan,garrison.Id).Ok,"Supply test column can detach");
        var detachment=japan.Armies.Last();
        check(Math.Abs(extra-garrison.Stocks*garrison.Divisions-detachment.Stocks*detachment.Divisions)<1e-8,
            "Detaching preserves the total days of provisions in the formation");
        detachment.Stocks=0;
        extra=garrison.Stocks*garrison.Divisions;
        check(sea.Merge(japan,garrison.Id,detachment.Id).Ok && Math.Abs(extra-garrison.Stocks*garrison.Divisions)<1e-8,
            "Merging an exhausted detachment does not regenerate its stocks");
        sea.Advance(4);
        var saved=sea.Serialize();
        var copy=Simulation.Deserialize(saved);
        check(copy.TraceSupply(copy.Player!,saipan).Share==sea.TraceSupply(japan,saipan).Share &&
            copy.Serialize()==saved,"A save reconstructs live train loads without serializing the route cache");
        sea.Advance(28);copy.Advance(28);
        check(sea.Serialize()==copy.Serialize(),"Inspection neither advances the random stream nor alters future routing");
    }
}
