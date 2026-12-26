using IronFront.Core;
using static IronFront.Core.Catalog;
using static System.Console;

if(args.FirstOrDefault()=="rebuild-openings")
{
    if(args.Length<2)throw new ArgumentException("Specify an output directory");
    OpeningBookTest.Rebuild(args[1],args.Length>2?int.Parse(args[2]):1936);return;
}
if(args.FirstOrDefault()=="east-trial"){EasternObservation.Run(args.ElementAtOrDefault(1)??"current");return;}
if(args.FirstOrDefault()=="trial"){OpeningTrial.Run(args);return;}
if(args.FirstOrDefault()=="openings"){OpeningBookTest.Run(Check);return;}
if(args.FirstOrDefault()=="mirror"){MirrorTest.Run(Check);return;}
if(args.FirstOrDefault()=="hourly"){HourlyTest.Run(Check);return;}
if(args.FirstOrDefault()=="rivers"){RiverTest.Run(Check);return;}
if(args.FirstOrDefault()=="newspaper"){NewsTest.Run(Check);return;}
if(args.FirstOrDefault()=="ammo"){OrdnanceTest.Run(Check);return;}
if(args.FirstOrDefault()=="plans"){Plans.Run(Check);return;}
if(args.FirstOrDefault()=="procure"){ProcurementTest.Run(Check);return;}
if(args.FirstOrDefault()=="wear"){FieldMaintenanceTest.Run(Check);return;}
if(args.FirstOrDefault()=="freight"){FreightTest.Run(Check);return;}
if(args.FirstOrDefault()=="inventory"){InventoryTest.Run(Check);return;}
if(args.FirstOrDefault()=="extraction"){ExtractionTest.Run(Check);return;}
if(args.FirstOrDefault()=="cas"){CloseSupportTest.Run(Check);return;}
if(args.FirstOrDefault()=="trunks"){TrunkRailwaysTest.Run(Check);return;}
if(args.FirstOrDefault()=="indochina"){IndochinaTest.Run(Check);return;}
if(args.FirstOrDefault()=="mobile"){MobileInitiativeTest.Run(Check);return;}
if(args.FirstOrDefault()=="continental"){ContinentalTest.Run(Check);return;}
if(args.FirstOrDefault()=="nile"){NileTest.Run(Check);return;}
if(args.FirstOrDefault()=="china"){SinoJapaneseTest.Run(Check);return;}
if(args.FirstOrDefault()=="northsea"){NorthSeaTest.Run(Check);return;}
if(args.FirstOrDefault()=="baltic"){BalticTest.Run(Check);return;}
if(args.FirstOrDefault()=="central"){CentralEuropeTest.Run(Check);return;}
if(args.FirstOrDefault()=="france"){FrenchSettlementTest.Run(Check);return;}
if(args.FirstOrDefault()=="underground"){ResistanceTest.Run(Check);return;}
if(args.FirstOrDefault()=="balkans"){BalkanTest.Run(Check);return;}
if(args.FirstOrDefault()=="belts"){FortificationsTest.Run(Check);return;}
if(args.FirstOrDefault()=="eastern"){EasternPolandTest.Run(Check);return;}
if(args.FirstOrDefault()=="strategy"){StrategyTest.Run(Check);return;}
if(args.FirstOrDefault()=="domestic"){PoliticalChoicesTest.Run(Check);return;}
if(args.FirstOrDefault()=="hospitals"){HospitalsTest.Run(Check);return;}
if(args.FirstOrDefault()=="muster"){MusterTest.Run(Check);return;}
if(args.FirstOrDefault()=="visibility"){AtlasVisibilityTest.Run(Check);return;}
if(args.FirstOrDefault()=="intel"){IntelligenceTest.Run(Check);return;}
if(args.FirstOrDefault()=="readiness"){ReadinessTest.Run(Check);return;}
if(args.FirstOrDefault()=="consolidate"){ConsolidationTest.Run(Check);return;}
if(args.FirstOrDefault()=="forces"){ForceTest.Run(Check);return;}
if(args.FirstOrDefault()=="rotation"){RotationTest.Run(Check);return;}
if(args.FirstOrDefault()=="methods"){MethodTest.Run(Check);return;}
if(args.FirstOrDefault()=="staff"){StaffTest.Run(Check);return;}
if(args.FirstOrDefault()=="works"){WorksTest.Run(Check);return;}
if(args.FirstOrDefault()=="operations"){OperationTest.Run(Check);return;}
if(args.FirstOrDefault()=="pockets"){PocketTest.Run(Check);return;}
if(args.FirstOrDefault()=="transport"){TransportTest.Run(Check);return;}
if(args.FirstOrDefault()=="production"){ProductionTest.Run(Check);return;}
if(args.FirstOrDefault()=="supply"){SupplyTest.Run(Check);return;}
if(args.FirstOrDefault()=="templates"){Templates.Run(Check);return;}
if(args.FirstOrDefault()=="replacements"){ReplacementTest.Run(Check);return;}
if(args.FirstOrDefault()=="aviation"){Aviation.Run(Check);return;}
if(args.FirstOrDefault()=="shipping"){ShippingTest.Run(Check);return;}
if(args.FirstOrDefault()=="maritime"){Maritime.Run(Check);return;}
if(args.FirstOrDefault()=="programs"){ProgramsTest.Run(Check);return;}
if(args.FirstOrDefault()=="evacuate"){CivilDefenceTest.Run(Check);return;}
if(args.FirstOrDefault()=="coalitions"){Coalitions.Run(Check);return;}
if(args.FirstOrDefault()=="exercise"){ExerciseTest.Report(args);return;}
if(args.FirstOrDefault() is "trace" or "time"){DailyTrace.Run(args);return;}
if(args.FirstOrDefault()=="contest"){Environment.ExitCode=Contest.Run(args);return;}
if(args.FirstOrDefault()=="frontier"){Environment.ExitCode=Frontier.Run(args);return;}
if(args.FirstOrDefault()=="commands"){Environment.ExitCode=Vocabulary.Run(args);return;}
if(args.FirstOrDefault()=="replay"){ Replay.DamagedSaves();Replay.CampaignReplay(args.Length>1?int.Parse(args[1]):1936);return; }
if(args.FirstOrDefault()=="watch"){ Environment.ExitCode=Watch.Run(args); return; }
if(args.FirstOrDefault()=="campaign"){ Environment.ExitCode=Campaign.Run(args); return; }
static void Check(bool ok, string reason)
{
    if(!ok) throw new Exception(reason);
    WriteLine("PASS  "+reason);
}
MirrorTest.Run(Check);
HourlyTest.Run(Check);
RiverTest.Run(Check);
OrdnanceTest.Run(Check);
ExtractionTest.Run(Check);
InventoryTest.Run(Check);
FreightTest.Run(Check);
ProcurementTest.Run(Check);
FieldMaintenanceTest.Run(Check);
CloseSupportTest.Run(Check);
MusterTest.Run(Check);
HospitalsTest.Run(Check);
PoliticalChoicesTest.Run(Check);
StrategyTest.Run(Check);
EasternPolandTest.Run(Check);
FortificationsTest.Run(Check);
NewsTest.Run(Check);
BalkanTest.Run(Check);
ResistanceTest.Run(Check);
FrenchSettlementTest.Run(Check);
CentralEuropeTest.Run(Check);
IndochinaTest.Run(Check);
ContinentalTest.Run(Check);
MobileInitiativeTest.Run(Check);
NorthSeaTest.Run(Check);
NileTest.Run(Check);
SinoJapaneseTest.Run(Check);
BalticTest.Run(Check);
TrunkRailwaysTest.Run(Check);
IntelligenceTest.Run(Check);
AtlasVisibilityTest.Run(Check);
ReadinessTest.Run(Check);
ConsolidationTest.Run(Check);
ForceTest.Run(Check);
RotationTest.Run(Check);
MethodTest.Run(Check);
StaffTest.Run(Check);
SupplyTest.Run(Check);
ProductionTest.Run(Check);
TransportTest.Run(Check);
PocketTest.Run(Check);
OperationTest.Run(Check);
WorksTest.Run(Check);
Templates.Run(Check);
ReplacementTest.Run(Check);
Aviation.Run(Check);
ShippingTest.Run(Check);
Maritime.Run(Check);
ProgramsTest.Run(Check);
CivilDefenceTest.Run(Check);
Coalitions.Run(Check);
ExerciseTest.Verify(Check);
Plans.Run(Check);
OpeningBookTest.Run(Check);
Tactics.Run(Check);
if(args.FirstOrDefault()=="tactics")return;
var baseline = new Simulation();
baseline.Validate();
Check(Map.Length>21000 && Hubs.Length>1500 && baseline.Active.Count()==86, "1936 roster and atlas");
Check(Map.Skip(1).All(p=>Map[p.Hub].IsHub && Map[p.Hub].Tag==p.Tag &&
    p.Adjacent.All(i=>Map[i].Adjacent.Contains(p.Id))),"Tactical cells have a regional hub and symmetric neighbors");
Check(Map.Count(p=>p.Province!="")>3300 && Map[Find("成都")].Province=="四川" &&
    Map[Find("海口")].Province=="广东","China theater uses province-aware terrain cells");
Check(baseline.ControlOf("通县")=="EHB" && baseline.ControlOf("天津")=="CHI" &&
    baseline.ControlOf("唐山")=="EHB" && baseline.ControlOf("北平")=="CHI" &&
    baseline.ControlOf("大连")=="JAP" && baseline.ControlOf("承德")=="MAN","East Hebei and Liaodong political control");
Check(baseline.C("PRC").Capital==Find("瓦窑堡") && baseline.ControlOf("延安")=="CHI" &&
    baseline.ControlOf("广州")=="YUE" && baseline.ControlOf("南宁")=="GXC","Northern Shaanxi and southern provincial commands");
var nearBerlin=Map[Find("柏林")].Adjacent.First(i=>!Map[i].IsHub);
var sector=new Simulation(18,"GER");
Check(sector.SetArea(sector.C("POL"),nearBerlin,false).Ok && sector.ControlOf("柏林")=="GER",
    "Taking a single field does not transfer the rest of the region");
Check(baseline.Route(baseline.C("CHI"),Find("上海"),Find("南京"),false,false).Count>=6,
    "The Nanking–Shanghai line runs through multiple independent fields");
var road=new Simulation(1936,"GER");
var vanguard=road.Player!.Armies[0];
Check(road.Direct(road.Player,vanguard.Id,"move",Find("马格德堡")).Ok && vanguard.Route.Count>2,
    "Berlin column receives an order to march through intermediate fields");
road.AdvanceHours(1);
Check(vanguard.At==Find("柏林") && vanguard.From==vanguard.At && vanguard.To==vanguard.Route[0] &&
    vanguard.DepartedAt==road.TotalHours && vanguard.ArrivesAt>vanguard.DepartedAt,"Travel starts at a real departure hour and does not skip a cell");
var columnCopy=Simulation.Deserialize(road.Serialize());
var traveller=columnCopy.Player!.Armies[0];
int destination=traveller.To;
columnCopy.AdvanceHours(traveller.ArrivesAt-columnCopy.TotalHours);
Check(traveller.At==destination && traveller.DepartedAt==columnCopy.TotalHours && traveller.To!=destination,
    "The first leg and the next departure remain in sync across a mid-march save");
var crossing=new Simulation(1936,"JAP");
var tokyo=crossing.Player!;
var hebei=crossing.C("EHB");
var republic=crossing.C("CHI");
var bridge=Origins["EHB"].First(i=>Map[i].Adjacent.Any(j=>Map[j].Tag=="CHI"));
var gate=Map[bridge].Adjacent.First(i=>Map[i].Tag=="CHI");
hebei.Autonomy=91;
Check(crossing.Declare(tokyo,republic,true).Ok && !hebei.Hostile("CHI") &&
    crossing.Route(tokyo,bridge,gate,true,false).Count==0,
    "Military passage through a neutral subject does not open an attack route");
var coalition=new Simulation(1936,"JAP");
Check(coalition.Declare(coalition.Player!,coalition.C("CHI"),true).Ok &&
    coalition.C("EHB").Hostile("CHI") && coalition.Route(coalition.Player!,bridge,gate,true,false).SequenceEqual([gate]),
    "A mobilized border subject makes an actual contiguous front");
var staffGame=new Simulation(1936,"GER");
var staff=new Desk(staffGame);
var hq=staffGame.Player!;
Check(staffGame.Active.All(c=>c.Officers.Count==12 && c.Officers.Select(o=>o.Name).Distinct().Count()==12 &&
    c.Officers.Select(o=>o.Portrait).Distinct().Count()==12 &&
    c.Armies.All(a=>Simulation.Commander(c,a)!=null)),"Every deployed army has a named staff officer");
Check(staff.Run("assign 1,2 1").Ok && !staff.Run("assign 3,4,5 1").Ok && Simulation.Assigned(hq,1)==12,
    "Officer capacity applies before changing assignments");
Check(staff.Run("leaders").Ok && staff.Run("group 1 move 马格德堡").Ok &&
    hq.Armies.Where(a=>a.Leader==1).All(a=>a.Objective==Find("马格德堡")),"Group movement covers the whole command");
var beforeRejected=staffGame.Serialize();
Check(!staff.Run("order 1,2 move 巴黎").Ok && !staff.Run("assign 2,99999 3").Ok &&
    !staff.Run("order 1,99999 hold").Ok && staffGame.Serialize()==beforeRejected,
    "Failed formations leave all assignments and movement orders untouched");
double basePace=staffGame.Pace(hq,hq.Armies[0],Find("马格德堡"));
Check(staff.Run("ability 1 march").Ok && Math.Abs(hq.CommandPower-27)<.001 &&
    staffGame.Pace(hq,hq.Armies[0],Find("马格德堡"))>basePace*1.4 &&
    !staff.Run("ability 1 stand").Ok && !staff.Run("unassign 2").Ok,"Command costs, march speed and cooldown");
Check(staff.Run("line 3,4 布雷斯劳 德累斯顿").Ok && hq.Armies[2].Front!=hq.Armies[3].Front &&
    staff.Run("stance 3,4 cautious").Ok,"Frontline orders distribute units across connected territory");
var resumedStaff=Simulation.Deserialize(staffGame.Serialize());
resumedStaff.Advance(12);
Check(resumedStaff.Player!.Officers[0].Until==resumedStaff.D && !resumedStaff.Player.Officers[0].Using("march",resumedStaff.D)
    && !resumedStaff.Invoke(resumedStaff.Player,1,"march").Ok,"Temporary orders expire at the same boundary after reload");
hq.Officers[2].Merit=hq.Officers[2].Required;
Check(staff.Run("promote 3").Ok && hq.Officers[2].Rank==3 && hq.CommandPower==7 && !staff.Run("promote 3").Ok,
    "Promotions consume both campaign merit and command points");
var safety=new Desk(new Simulation(1936,"GER"));
var clean=safety.Game.Serialize();
Check(new[]{"doctrine 纵深","embargo JAP","set_state_controller CHI 河北","set_state_owner CHI 河北"}.All(s=>!safety.Run(s).Ok)
    && safety.Game.Serialize()==clean,"Invalid laws, embargoes and whole-district deletions are atomic");
Check(safety.Run("preview step 2").Ok && safety.Run("preview move 1 汉堡").Ok &&
    !safety.Run("preview preview tag CHI").Ok && !safety.Run("preview savegame test").Ok &&
    safety.Game.Serialize()==clean,"Command previews cannot write saves or change the live world");
Check(safety.Complete("tag CH").ToHashSet().SetEquals(["tag CHI","tag CHL"]) &&
    safety.Run("help tp").Message.Contains("teleport") && safety.Run("search 补给").Message.Contains("supply"),
    "Name aliases, Chinese purpose search and argument suggestions");
Check(safety.Run("rununtil decision 100").Ok && safety.Game.S.Choices.Count>0 &&
    safety.Game.D<100,"Agent waits stop at an unresolved choice");
Check(safety.Run("puppet GER AUS").Ok && !safety.Run("puppet AUS GER").Ok && safety.Run("free AUS").Ok &&
    safety.Game.C("AUS").Overlord=="","Subject status cannot form a control cycle");
Check(safety.Run("add_popularity democratic 100").Ok && safety.Run("add_popularity f 23").Ok &&
    Math.Abs(safety.Game.Player!.Popularity.Sum()-100)<.0001,"Political support remains normalized through a zero-share minority");
Check(!safety.Run("focus heavy").Ok && !safety.Run("complete_focus works").Ok &&
    safety.Run("roic on").Ok && safety.Run("research tooling").Ok &&
    safety.Game.Player!.Technologies.Contains("tooling") && safety.Run("godmode off").Ok && !safety.Game.S.InstantResearch,
    "Retired national orders cannot grant assets and immediate research can still be reset");
var localMap=new Desk(baseline);
Check(new[]{"district 河北","tiles 江苏","neighbors 卢沟桥","border CHI EHB","distance 南京 上海","tile 通县"}
    .All(c=>localMap.Run(c).Ok),"Political and tactical queries share the map");
Check(Map.Skip(1).Where(p=>p.Tag=="CHI" && !p.Coastal).All(p=>p.Adjacent.Any(j=>Map[j].Tag=="CHI")),
    "No isolated inland national-government fields between other commands");
Check(!Origins["GER"].Any(i=>Map[i].Adjacent.Any(j=>Map[j].Tag=="SOV")), "No Soviet–German land border in 1936");
Check(Map.Skip(1).All(p=>p.Adjacent.Length>0 || p.Port), "Islands have a transport endpoint");
Check(baseline.C("ITA").Hostile("ETH"), "Italy and Ethiopia start at war");
Check(baseline.C("SOV").Divisions==124, "Starting order of battle");
var restored=Simulation.Deserialize(baseline.Serialize());
Check(restored.Serialize()==baseline.Serialize(),"Stable save / load");
Check(baseline.Roll()==restored.Roll(), "Random stream restored");
{
    var library=Simulation.Techs;
    Check(library.Values.All(x=>x.Needs.All(library.ContainsKey)), "Valid prerequisites "+library.Count);
    HashSet<string> unlocked=[];
    while(true)
    {
        int before=unlocked.Count;
        foreach(var p in library.Values.Where(p=>p.Needs.All(unlocked.Contains)))unlocked.Add(p.Id);
        if(before==unlocked.Count)break;
    }
    Check(unlocked.Count==library.Count,"Acyclic research dependencies");
}
baseline.ValidateNewsroom();
Check(Simulation.Wire.Count>=160 && Simulation.Wire.Values.All(t=>t[0]!="press" && t.Length==6) &&
    new[]{"stronghold","bridgehead","convoyloss","airbattle","maritimecollapse","stand","sudeten","eastentry","capital"}.All(Simulation.Wire.ContainsKey),
    "Every active news template has a concrete event key, headline, body and illustration");
var german=baseline.C("GER");
Check(!baseline.Research(german,"jets").Ok && baseline.Research(german,"fighter").Ok,"Prerequisites and research slot");
var story=baseline.Report("fuel","GER");
var text=story.Text;
german.Fuel=1;
Check(text==story.Text && !story.Text.Contains('{'),"News is a publication-day snapshot");
var home=new Simulation(25,"GER");
var g=home.Player!;
var bank=(g.Reserves,g.Guns,g.Trucks);
Check(home.Enlist(g,"infantry",1).Ok && home.CancelRecruit(g,0).Ok &&
    bank==(g.Reserves,g.Guns,g.Trucks),"Training escrow release");
Check(!home.Allocate(g,[1,2,3,4]).Ok && home.Allocate(g,[40,20,20,20]).Ok,"Factory allocations balance");
Check(!home.Construct(g,"arms",Find("巴黎")).Ok && home.Construct(g,"arms",g.Capital).Ok, "Construction requires control");
Check(home.Buy(g,home.C("ROM"),"oil",2).Ok && !home.Buy(g,home.C("ROM"),"oil",2).Ok, "Trade no duplicates");
home.Advance(1);
Check(g.Imports>0,"Trading posts delivered equipment");
home.Advance(119);
home.Validate();
Check(home.R(g.Capital).Arsenal==1,"Construction changes capacity");
var save=Simulation.Deserialize(home.Serialize());
home.Advance(40);
save.Advance(40);
Check(home.Serialize()==save.Serialize(),"Deterministic daily update after restore");
var geo=new Simulation(1,"GER");
german=geo.C("GER");
Check(geo.Route(german,Find("柏林"),Find("慕尼黑")).Count>1,"Routes use adjacent maneuver cells");
Check(geo.Route(german,Find("柏林"),Find("巴黎")).Count==0,"Cannot cross a neutral border");
var army=german.Armies[0];
var men=german.Fielded;
geo.Split(german,army.Id);
geo.Merge(german,army.Id,german.Armies.Last().Id);
Check(Math.Abs(men-german.Fielded)<.001,"Split/merge conserves soldiers");
Check(geo.Pact(german,geo.C("POL"),true).Ok && !geo.Declare(german,geo.C("POL"),true).Ok,"Pact blocks war");
Check(geo.Annex(german,geo.C("AUS")).Ok && geo.Lands("AUS").Count==0 && geo.Release(german,geo.C("AUS")).Ok,"Annex and release");
geo.Validate();

var raw=new Simulation();
foreach(string item in Simulation.Raw)
{
    Check(raw.Active.All(c=>Math.Abs(Origins[c.Tag].Sum(i=>Deposits[i].Get(item))-Simulation.Extraction(c,item))<.0001),
        "Deposits reconcile to starting output for "+item);
}
int baku=Find("巴库");
var soviet=raw.C("SOV");
var opponent=raw.C("GER");
double nationalOil=Simulation.Extraction(soviet,"oil");
double foreignOil=Simulation.Extraction(opponent,"oil");
Check(raw.SetArea(opponent,baku,false).Ok && Simulation.Extraction(soviet,"oil")<nationalOil*.5,
    "Capturing a major oilfield disrupts the former operator");
double captured=Simulation.Extraction(opponent,"oil");
Check(captured>foreignOil && captured+Simulation.Extraction(soviet,"oil")<nationalOil+foreignOil,
    "Occupied wells work at reduced capacity");
var exploited=raw.Accessible(baku);
raw.R(baku).Damage=.72;
Check(raw.Accessible(baku).Oil<exploited.Oil*.5, "Bombing hurts local extraction");
raw.R(baku).Damage=0;
Check(raw.SetArea(soviet,baku,false).Ok && Math.Abs(Simulation.Extraction(soviet,"oil")-nationalOil)<.001,
    "Recovered source returns to original supplier");
raw.Validate();

var lanes=new Simulation(19,"GER");
var buyer=lanes.Player!;
var overland=lanes.C("ROM");
var overseas=lanes.C("USA");
Check(lanes.Transport(overland,buyer).Route=="陆运" && lanes.Transport(overseas,buyer).Route=="海运",
    "Freight distinguishes connected territory from overseas sources");
buyer.SeaAccess=.2;
Check(lanes.Buy(buyer,overland,"oil",2).Ok && lanes.Buy(buyer,overseas,"oil",2).Ok,"Concurrent import contracts");
lanes.Advance(1);
var shipments=lanes.S.Agreements.Where(r=>r.Kind=="trade" && r.A==buyer.Tag).ToList();
Check(shipments.Single(r=>r.B=="ROM").Delivered>1.9 && shipments.Single(r=>r.B=="USA").Delivered<.5,
    "Blockade reduces sea receipts, preserving rail deliveries");
Check(shipments.All(r=>r.Average==r.Delivered && r.Shipped>=r.Delivered),"Track actual cargo separately from requested rate");
buyer.Consumption=100;buyer.Fuel=0;buyer.FuelFulfilled=.8;
double onDeliveries=Simulation.FuelReadiness(buyer);
buyer.FuelFulfilled=.05;
Check(onDeliveries>Simulation.FuelReadiness(buyer) && onDeliveries<1,"Fuel use accounts for current deliveries and reserve");

var rally=new Simulation(27,"GER");
var center=Find("柏林");
var outpost=Find("慕尼黑");
var ramp=rally.C("GER");
var interior=rally.C("AUS");
foreach(var border in Map[outpost].Adjacent)
    if(rally.R(border).Control=="GER")rally.SetArea(interior,border,false);
Check(double.IsPositiveInfinity(rally.TransitKm(ramp,outpost)) && rally.SupplyAt(ramp,outpost)<.2,
    "An encircled inland hub cannot replenish itself");
Check(rally.SupplyAt(ramp,center)>.8,"The connected capital remains provisioned");
var railGame=new Simulation(44,"GER");
railGame.S.GlobalAI=false;
var railArmy=railGame.Player!;
int relay=Find("华沙");
int approach=Origins["POL"].Where(i=>Map[i].Adjacent.Any(n=>Map[n].Tag=="GER" &&
    railGame.Route(railArmy,railArmy.Capital,n,false,false).Count>0)).MinBy(i=>Distance(i,relay));
var corridor=railGame.Route(railGame.C("POL"),approach,relay,false,false).Prepend(approach).ToArray();
Check(corridor.Length>2 && railGame.Reassign(railArmy,corridor,false).Ok && railGame.Junction(railArmy,relay) is
    { Linked:true, Cost:null, Wait:>0 },"Captured junctions need time for repair even on a contiguous railway");
railGame.Advance(60);
Check(railGame.Junction(railArmy,relay) is { Cost:>0, Wait:0 } &&
    new Desk(railGame).Run("depots").Message.Contains("华沙"),"Restored railheads appear on the logistics desk");
int[] cut=Map[relay].Adjacent.Where(i=>railGame.Controller(i)==railArmy).ToArray();
Check(railGame.Reassign(railGame.C("POL"),cut,false).Ok &&
    railGame.Junction(railArmy,relay) is { Linked:false, Cost:null } && railGame.SupplyAt(railArmy,relay)<.2,
    "Cutting the line disables even a fully repaired forward railhead");
var field=new Simulation(2,"ETH");
field.S.GlobalAI=false;
field.Player!.Posture="hold";
field.Advance(20);
Check(field.Lands("ETH").Any(i=>field.R(i).Entrenchment>.25),
    "Defensive posture builds field fortifications in contact");
Check(Distance(Find("横须贺"),Find("鹿特丹"))>Simulation.AmphibiousRange(field.C("JAP")),
    "Amphibious reach requires intermediate bases");

var arteries=new Simulation();
var volga=Corridors.Single(path=>path.Source==baku && path.Hubs.Contains(Find("斯大林格勒")));
double initial=arteries.Accessible(baku).Oil;
Check(arteries.Throughput(volga)==1 && Math.Abs(initial-Deposits[baku].Oil)<.00001,"Corridors carry their starting volumes");
foreach(int i in volga.Hubs.Take(2))
{
    arteries.SetArea(arteries.C("GER"),i,false);
    Check(arteries.Throughput(volga)==0 && Math.Abs(arteries.Accessible(baku).Oil-(initial-volga.Gross))<.00001,
        "A second cut of the same line cannot remove the same oil twice");
}
foreach(int i in volga.Hubs.Take(2))arteries.SetArea(arteries.C("SOV"),i,false);
Check(Math.Abs(arteries.Accessible(baku).Oil-initial)<.00001,"Reopening junctions restores access to the source");

var duties=new Simulation(172,"GER");
duties.SetArea(duties.Player!,Find("里尔"),false);
duties.S.GlobalAI=false;
duties.Advance(60);
double standing=duties.Player!.SecurityFraction;
double fielded=duties.Player.Fielded;
var strict=Simulation.Deserialize(duties.Serialize());
duties.AssignGuards(duties.Player,"local");
strict.AssignGuards(strict.Player!,"guard");
Check(standing>0 && duties.Player.SecurityFraction<standing && strict.Player!.SecurityFraction>standing &&
    Math.Abs(duties.Player.Fielded-fielded)<1,"Guard assignments tie down troops without creating or deleting personnel");
duties.Advance(42);strict.Advance(42);
Check(duties.R(Find("里尔")).Resistance>strict.R(Find("里尔")).Resistance,"Lighter security raises resistance");
var counter=new Simulation(17,"GER");
var comparison=Simulation.Deserialize(counter.Serialize());
comparison.S.GlobalAI=false;
comparison.Advance(90);
Check(comparison.S.Orders.Count==0 && comparison.S.Wars.Count==1,"Disabled AI does not create a scripted crisis");

Replay.DamagedSaves();

var airTest=new Simulation(987,"USA");
var airForce=airTest.Player!;
airForce.Aircraft=120000;airForce.Crews=1000;
Check(Simulation.ReadyPlanes(airForce)==1000,"Airframes require trained crews");
airForce.Crews=120000;
Check(Simulation.ReadyPlanes(airForce)==Simulation.AirCapacity(airForce) &&
    Simulation.ReadyPlanes(airForce)<airForce.Aircraft,"Airfields and decks constrain deployment");
var demand=Simulation.Burn(airForce);
airForce.Aircraft*=2;
Check(Simulation.Burn(airForce)==demand,"Stored aircraft do not burn sortie fuel");
airForce.AirMission="reserve";
Check(Simulation.Burn(airForce)<demand,"Grounded aircraft save fuel");

var seas=new Simulation(118,"GER");
var navy=seas.Player!;
Check(Oceans.Waters.All(z=>seas.SeaRoute(navy,0,z.Id).Length>0 && !Nations.ContainsKey(z.Code)),
    "Every sea area is connected and has an unambiguous code");
int baltic=Oceans.Zone("BAL")!.Id,north=Oceans.Zone("北海")!.Id;
int med=Oceans.Zone("AEG")!.Id,red=Oceans.Zone("RED")!.Id;
Check(seas.SeaRoute(navy,baltic,north).Length==2 && seas.SeaRoute(navy,med,red).Length==2,
    "Peaceful strait and canal transit");
Check(seas.SetNavalTask(navy,"supremacy",0,baltic).Ok && navy.FleetShare[baltic]>=.47 &&
    Math.Abs(navy.FleetShare.Sum()-1)<.00001,"Focusing a fleet reallocates existing strength");
Check(!seas.SetNavalTask(navy,"raid",0,Oceans.Zone("COR")!.Id).Ok,"Remote fleet orders require a forward base");
Check(seas.Declare(navy,seas.C("DEN"),true).Ok && seas.SeaRoute(navy,baltic,north).Length==0,"Hostile Danish straits close Baltic passage");
// Isolate a single canal closure first. Declaring on Egypt also calls
// its guarantor, which controls both Gibraltar and the route via Aden.
Check(seas.SetArea(seas.C("DEN"),Find("苏伊士"),false).Ok && seas.SeaRoute(navy,med,red).Length>5,
    "Closing only Suez forces the long route around Africa");
Check(seas.Declare(navy,seas.C("EGY"),true).Ok && navy.Hostile("ENG") &&
    seas.SeaRoute(navy,med,red).Length==0,"Defense commitments can close the remaining straits");
seas.Advance(24);
Check(seas.Active.All(c=>c.FleetShare.Sum()<=1.0001 && c.FleetShare.All(x=>x>=0)),"No fleet duplicated across seas");
Check(Simulation.Deserialize(seas.Serialize()).Serialize()==seas.Serialize(),"Patrol orders survive file round trip");

var newspaper=new Simulation();
var desk=new Desk(newspaper);
var fuelStory=newspaper.Report("fuel","GER",at:Find("柏林"));
var pinnedIssue=fuelStory.Id;
Check(desk.Run($"clip #{pinnedIssue}").Ok && desk.Run($"clip {pinnedIssue}").Ok &&
    !desk.Run("clip 55555").Ok && newspaper.S.Clippings.SequenceEqual([pinnedIssue]),
    "Bookmark commands are idempotent and refuse unknown editions");
Check(newspaper.Archive("#"+pinnedIssue+" 1936 @柏 GER").Single()==fuelStory &&
    !newspaper.Archive("#"+pinnedIssue+" 1938").Any(),"Archive intersects date, issue, dateline and country");
for(int i=0;i<3800;i++) newspaper.Report("fuel","GER");
var shelf=Simulation.Deserialize(newspaper.Serialize());
Check(shelf.Archive("柏林",4).Single().Id==pinnedIssue && shelf.S.News.Count<3601,
    "Retain clippings through archive pruning and a save cycle");
Check(new Desk(shelf).Run($"unclip {pinnedIssue}").Ok && !shelf.Archive("",4).Any(),
    "Removing a clipping keeps it out of the saved-article tab");
