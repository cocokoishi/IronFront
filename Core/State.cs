using System.Text.Json.Serialization;

namespace IronFront.Core;

// All mutable simulation inputs live in this object, including decision clocks
// and the random stream. A save resumes at a complete hour.
public sealed class GameState
{
    public bool LocalResources,FiniteAmmo,CoalLedger,PreparedBelts,AdriaticPorts,SurveyedTrunks;
    public int Schema = 2, Seed, Day, NextArmy = 1, NextNotice = 1, NextWar = 1;
    public int Hour;
    public ulong RandomState;
    public string Player = "";
    public bool GlobalAI=true,InstantBuild,FreeDiplomacy,IndustrialRush,Fog=true;
    public bool FastTraining,InstantResearch,ProtectGround,InvasionAI=true,DebugMap;
    public Dictionary<int,List<string>> CoreOverrides=[];
    public double Tension = 7, Polarization = 18;
    public int WorldWarDay = -1, EndDay = -1, LastMajor = -1;
    public string Ending = "";
    public Dictionary<string,Country> Countries = [];
    public Region[] Regions = [];
    public List<War> Wars = [];
    public bool HasJournal;
    public List<Notice> News = [];
    public List<Notice> Journal = [];
    public List<int> Clippings = [];
    public List<Incident> Choices = [];
    public EasternNegotiations? Eastern;
    public List<DiplomaticNote> Notes=[],PriorNotes=[];
    public List<Relation> Agreements = [];
    public List<Order> Orders = [];
    public Dictionary<string,ResistanceMovement> Resistance=[];
    public List<Month> History = [];
    public Dictionary<string,int> Timers = [];
    public Dictionary<string,double> Pressures = [];
    public List<Engagement> Battles = [];
    public int NextBattle=1,NextFieldPlan=1;
    public List<FieldPlan> FieldPlans=[];
    public FieldExercise? Exercise;
    public CampaignEntry? Entry;
    public List<Engagement> BattleReports=[];
    public List<Movement> Movements = [];
    public List<Strike> Strikes = [];
    public List<NavalContact> SeaBattles = [];
    public List<MerchantLoss> MerchantLosses=[];
    public int LastCouncil = -1;
    public long Displaced;
    public int Revision;
}

public sealed class Region
{
    public string Owner = "", Control = "";
    public int Rail, Depot, Fort, Industry, Arsenal, Port, Airfield, Refinery, Radar, Flak, LastChange = -300;
    public double Damage, Resistance, Entrenchment;
    public double MovedArms,MovedCivil;
}

public sealed class Country
{
    internal int Index;
    public string Tag = "", Bloc = "", Government = "", Doctrine = "", Overlord = "";
    public int Besieged,IsolationDay=-1;
    public WartimeColumn? Column;
    public int WartimeSeat;
    [JsonIgnore] public int GovernmentAt=>WartimeSeat>0?WartimeSeat:Column?.At??Capital;
    public int Capital, OriginalCapital, DefeatedDay = -1, WarDays, PeaceDays, Mobilization,
        Conscription = 1, Economy = 1, NextPlan, LastPolicy = -100, NextInitiative, LastTraining,
        LastDraft, LastTech, LastAttack, NextResponse, NextReport, LastAirAction;
    public int[] Jurisdiction=[];
    public bool Exists = true, Defeated, Auto = true, Occupied, Embargoed;
    public double Stability, Support, Power, Experience, Unity, Fatigue, Training, Readiness,
        Population, Reserves, IndustryBase, ArmsBase, Yards, CivBonus, ArmsBonus,
        Efficiency = .65, IndustryHealth = 1, SeaAccess = 1, RubberSupply = 1, SteelSupply = 1,
        Fuel, Steel, Rubber, Coal, Guns, Tanks, Trucks, Aircraft, Ships, Convoys,
        AidGuns, AidFuel, OilFlow, FactoryFlow, Mobilized, Losses,
        NavalLosses, AirLosses, Displaced, Consumption, Supply, Imports, Exports, TradeSlots,
        VictoryLoss, Recovered, Blockade, Bank, Criticality, WeatherTraining, Pressure;
    public int BaseOil, BaseSteel, BaseRubber, BaseCoal;
    public double CoalDelta,CoalSupply=1;
    // Previous saves serialized effective plant capacity under this name.
    [JsonPropertyName("railStock")] public double Refineries;
    [JsonIgnore] public double StoredOil=>Refineries*CoalSupply*(Has("synthetic")?6:3);
    public AmmunitionDepot Ordnance=new();
    public EquipmentBook Ledger=new();
    public int RationDays;
    public HomeService Home=new();
    public double DraftBalance,DraftBatch,Reporting;
    public double OilDelta, SteelDelta, RubberDelta, FuelFulfilled=1;
    public double Crews=-1, AirStations;
    public int NextWing=1,NextDesign=1;
    public List<DivisionDesign> Designs=[];
    public List<AirWing> Wings=[];
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SupplyFlight? Drop;
    public double SecurityNeed, SecurityFraction, OccupiedPopulation;
    public string Occupation="standard";
    public string Plan = "", PlanReason = "", Intel = "", LastAction = "", Goal = "",
        AirMission = "support", SeaMission = "escort", Posture = "balanced",
        Aim = "", AidTarget = "";
    public int AirTarget, SeaTarget, Priority, ResearchSlots = 1, Patrol=-1;
    public double[] FleetShare=[];
    public double MaritimeStress;
    public List<SeaApproach> Approaches=[];
    public double Planning, AidQuantity;
    public int Engineering;
    public bool AutoIndustry;
    public int[] Production = [45,15,20,20];
    public double[] Tooling=[1,1,1,1];
    public int MerchantShare=50;
    public Dictionary<int,Haulage> Columns=[];
    public List<string> Technologies = [], Decisions = [], Rivals = [];
    public List<Study> Studies = [];
    public List<string> ResearchTargets=[];
    // Read v0.0.2 ledgers during migration. Never emit the retired policy queue.
    [JsonPropertyName("policies"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string[]? PreviousProgrammes { get; set; }
    [JsonPropertyName("focus"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? PreviousOrder { get; set; }
    public List<Build> Building = [];
    public List<Recruit> Recruits = [];
    public List<Army> Armies = [];
    public List<PhotoReport> Reports=[];
    public List<Officer> Officers=[];
    public double CommandPower=42,Autonomy=100;
    public double[] Popularity=[];
    public List<string> Guarantees = [];
    public List<string> Notes = [];
    public Dictionary<string,double> Trust = [];
    public Dictionary<string,int> Cooldown = [];
    public int Captures, FirstWar = -1, LastFall = -1, CapitalLostDay = -1;
    [JsonIgnore] public Nation Def => Catalog.Nations[Tag];
    [JsonIgnore] public string Name => Def.Name;
    [JsonIgnore] public bool Active => Exists && !Defeated;
    [JsonIgnore] public int Divisions => Armies.Sum(a => a.Divisions);
    [JsonIgnore] public double Fielded => Armies.Sum(a => a.Men);
    [JsonIgnore] public int Factories => Math.Max(0,(int)Math.Round(IndustryBase + CivBonus));
    [JsonIgnore] public int Mills => Math.Max(0,(int)Math.Round(ArmsBase + ArmsBonus));
    [JsonIgnore] public bool AtWar => Rivals.Count>0;
    [JsonIgnore] public double DraftFraction => Simulation.DraftRates[Conscription];
    [JsonIgnore] public double TotalFactories => Factories + Mills + Yards;
    public bool Has(string key) => Technologies.Contains(key);
    public bool Hostile(string side) => Rivals.Contains(side);
    public double Opinion(string side) => Trust.GetValueOrDefault(side);
    public double Stock(string name) => name switch {
        "oil" or "fuel"=>Fuel, "steel"=>Steel, "rubber"=>Rubber, "coal"=>Coal, "guns"=>Guns, "tanks"=>Tanks,
        "trucks"=>Trucks,"planes"=>Aircraft, "ships"=>Ships, "convoys"=>Convoys, _=>0 };
    public void AddStock(string name, double amount)
    {
        switch(name)
        {
            case "oil": case "fuel": Fuel+=amount; break;
            case "steel": Steel+=amount; break;
            case "coal": Coal+=amount; break;
            case "rubber": Rubber+=amount; break;
            case "guns": Guns+=amount; break;
            case "trucks": Trucks+=amount; break;
            case "tanks": Tanks+=amount; break;
            case "ships": Ships+=amount; break;
            case "planes": Aircraft+=amount; break;
            case "convoys": Convoys+=amount; break;
            default: throw new ArgumentException("未知物资");
        }
    }
}

public sealed partial class Army
{
    public DivisionDesign? Design;
    public double Rifles=1,ArmorFleet=1,MotorPool=1;
    public string Replacement="standard";
    public int Id, Leader, At, Divisions, To, Objective, Front, Depart, Arrive, From, LastMoved, RestUntil, ReadyDay,PlanDay;
    public int DepartHour,ArriveHour;
    public int ExecuteAt;
    [JsonIgnore] public int DepartedAt=>Depart*24+DepartHour;
    [JsonIgnore] public int ArrivesAt=>Arrive*24+ArriveHour;
    public int FieldPlan,Station;
    public int LastCombat=-100,LastRetreat=-100,Post,Until;
    public string Duty="",Host="";
    public double Prepared;
    // Full-consumption days carried by each division. Issued is the
    // external flow. Supply includes what they can draw from field stocks.
    public double Stocks=4,Issued=1,Request=1;
    [JsonIgnore] public double RequestedCargo=>Request*Demand*Divisions;
    public double Strength = 1, Org = .82, Experience, Supply = 1, Dig, Distance, Cohesion;
    public string Name = "", Type = "infantry", Order = "auto", Theatre = "", Stance = "balanced";
    public bool SelectedByAI, Executing;
    public List<int> Route = [];
    internal Army Draft()
    {
        var draft=(Army)MemberwiseClone();draft.Route=[..Route];return draft;
    }
    internal void Accept(Army order)
    {
        FieldPlan=order.FieldPlan;Station=order.Station;ReturnPlan=order.ReturnPlan;
        Post=order.Post;Until=order.Until;Duty=order.Duty;Host=order.Host;
        Order=order.Order;Route=order.Route;Objective=order.Objective;Theatre=order.Theatre;
        Executing=order.Executing;Front=order.Front;ReadyDay=order.ReadyDay;PlanDay=order.PlanDay;
        To=order.To;From=order.From;Depart=order.Depart;Arrive=order.Arrive;
        DepartHour=order.DepartHour;ArriveHour=order.ArriveHour;ExecuteAt=order.ExecuteAt;
    }
    [JsonIgnore] public double Men => Divisions * Strength * Establishment;
    public static int Size(string type) => type switch { "armor"=>12000,"motor"=>13000, "militia"=>8000, "marines"=>10000, _=>14000 };
}

public sealed class Study { public string Id = ""; public double Progress; }
public sealed class Build { public string Kind = ""; public int At; public double Done; }
public sealed class Recruit { public string Kind = ""; public DivisionDesign? Design; public int Count, At, Days, Raised; }
public sealed class War
{
    public int StartHour,EndHour;
    public int Id, Start, End = -1, LastBattle, LastAdvance, LastNote, Peak, Trigger;
    public string A = "", B = "", Reason = "", Winner = "", Type = "";
    public double LossA, LossB, EffortA, EffortB, Siege, Surprise, Momentum, MobilizedA, MobilizedB;
    public bool Naval, Eastern;
    public int Occupied, HighWater, Repulses;
    public Dictionary<string,int> Milestones = [];
    public Offensive PlanA=new(), PlanB=new();
    public InvasionLanding CrossingA=new(),CrossingB=new();
    public InvasionLanding Crossing(string tag)=>tag==A?CrossingA:CrossingB;
    public Offensive For(string tag)=>tag==A?PlanA:PlanB;
    [JsonIgnore] public bool Active => End < 0;
    public bool Involves(string t) => A == t || B == t;
    public string Other(string t) => A == t ? B : A;
}
public sealed partial class Engagement
{
    public int War, From, To, Begin, Last, Lead;
    public int BeginHour,FinishHour;
    [JsonIgnore] public int BeganAt=>Begin*24+BeginHour;
    public string Attacker = "", Defender = "", Weather = "", Type = "";
    public double Progress, Attack, Defense, Supply, Terrain, LossA, LossB, Km;
    public bool Landing;
}
public sealed class Movement { public int Id, From, To, End, Start, StartHour; public string Side = "", Kind = "march"; }
public sealed class Strike
{
    public string Side="",Target="",Kind="";
    public int At,Day,From,Wing,Battle;
    public double Damage,Attack,Defense,Lost,Intercepted;
}
public sealed class Relation
{
    public string Kind = "", A = "", B = "", Goods = "";
    public int Start, Until = -1;
    public int[] Stations=[];
    public double Amount, Delivered, Shipped, Average;
    public bool Relief;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Waybill? Freight;
    public string Route="",Relay="";
    public bool Matches(string a,string b) => (A==a && B==b) || (A==b && B==a);
}
public sealed class Order { public string Side = "", Target = "", Kind = "", Reason = ""; public int Start, Due; }
public sealed class Notice
{
    public int Id, Day, Hour, Severity, Photo, At;
    public int Battle,Conflict,Captured,Zone=-1;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int ShipsLost,AircraftLost;
    public string Evidence="";
    public string Timestamp=>Catalog.Format(Day,Hour);
    public string Category = "", Topic = "", Title = "", Text = "", Actor = "", Other = "";
}
public sealed class Incident
{
    public string Tag = "", Key = "", Other = "", Requester = "", Brief = "";
    public int Id, Expire, ExpireHour, At;
    [JsonIgnore] public int ExpiresAt=>Expire*24+ExpireHour;
}
public sealed class Month
{
    public int Day, Wars;
    public double Tension;
    public Dictionary<string,Snapshot> Powers = [];
}
public sealed class Snapshot
{
    public int Industry, Divisions, Provinces;
    public double Men, Losses, Stability, Fuel;
}

