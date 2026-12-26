using System.Text.Json.Serialization;
using static IronFront.Core.Catalog;

namespace IronFront.Core;

// These are numeric inputs to the field simulation. Counts are per division,
// with width in abstract frontage units. Civilian industry and national army
// totals never enter the number of troops in a local engagement.
public sealed record EquipmentProfile(int Width,double Soft,double Hard,double Guard,double Breakthrough,
    double Hardness,double Armor,double Piercing);

public sealed partial class Contingent
{
    public GearLoss Materiel;
    public double RequestedRounds,Loaded,Expended;
    public int Unit,At,Leader,Divisions,Committed,Width,Joined,JoinedHour,Left=-1;
    public bool Fought;
    public string Tag="",Name="",Type="",Role="",Officer="",Template="";
    public double Kit=1,CrossingFactor=1;
    public string Crossing="";
    public double Strength,Org,Supply,Experience,DugIn,Prepared,Fire,Cover,Armor,Pierce,Loss,OrgLost;
    [JsonIgnore] public int Reserve=>Divisions-Committed;
}

public sealed class BattleWing
{
    public int Width,Divisions,Reserve;
    public double Supply,Strength,Org,Armor,Pierce,Soft,Hard,Hardness,Fire,Cover,ArmorFactor=1,
        Kit,Command=1,Planning=1,Weather=1,Position=1,Air=1,AirPower,Encirclement=1,Coordination=1,Pressure;
    public GearLoss Materiel;
    public AirAction Aviation=new();
    public double RequestedRounds,AvailableRounds,Expended;
    [JsonIgnore] public double Ammo=>RequestedRounds<=0?1:Math.Min(1,AvailableRounds/RequestedRounds);
    public bool CutOff,Countered;
    public string Tactic="";
    public double TacticalFire=1,Tempo=1,Risk=1;
}

// Closed at midnight or at the hour a battle ends. Strength, frontage
// and organization come from the latest assessment in the period.
public sealed record EngagementDay(int Day,double Advance,double Attack,double Defense,double AttackerOrg,double DefenderOrg,
    double AttackerStock,double DefenderStock,int CommittedA,int CommittedB,double LostA,double LostB,int Prisoners,
    string Weather,string AttackOrder,string DefenseOrder)
{
    public int Hour {get; init;}
    public int Hours {get; init;}
    public GearLoss GearA {get; init;}
    public GearLoss GearB {get; init;}
    public double FireA {get; init;}
    public double FireB {get; init;}
    public double NeedA {get; init;}
    public double NeedB {get; init;}
    public AirSummary? AirA {get; init;}
    public AirSummary? AirB {get; init;}
    [JsonIgnore] public double Share=>Attack/(Attack+Defense+.01);
}

public sealed partial class Engagement
{
    public List<EngagementDay> DailyLog=[];
    public double Works;
    public int Id,Width,Directions,Finish=-1,Prisoners,Withdrawal,Fort,Embarked,Hulls;
    public bool River,Urban;
    public string Outcome="",Reason="",Ground="";
    public double LastChange,Forecast,AdvanceKm;
    public BattleWing Assault=new(),Garrison=new();
    public List<Contingent> Troops=[];
    [JsonIgnore] public bool Active=>Finish<0;
    // Reserve an actual fire-balance reading for a contested approach.
    // Once defenders have fought, withdrawal cannot erase that history.
    [JsonIgnore] public bool Unopposed=>!Landing && Garrison.Divisions==0 && Rearguard==0 &&
        RoadColumns==0 && LossA+LossB==0 && Withdrawal==0 && Prisoners==0 &&
        !Troops.Exists(t=>t.Role=="defend" && (t.Fought || t.Committed>0));
    public bool Involves(string tag)=>Attacker==tag || Defender==tag || Troops.Any(p=>p.Tag==tag);
    public bool TakingPart(int id)=>Lead==id || Troops.Any(p=>p.Unit==id && p.Left<0);
    public bool Attacking(int id)=>Lead==id || Troops.Any(p=>p.Unit==id && p.Left<0 && p.Role!="defend");
}

public sealed partial class Simulation
{
    public static readonly IReadOnlyDictionary<string,EquipmentProfile> Equipment=new Dictionary<string,EquipmentProfile> {
        ["militia"]=new(14,9,1,14,4,0,0,4),
        ["infantry"]=new(18,17,3,23,9,.04,1,9),
        ["marines"]=new(18,18,4,21,12,.06,1,11),
        ["motor"]=new(20,20,5,20,17,.19,6,14),
        ["armor"]=new(23,24,18,17,32,.66,38,34)
    };
    public static int BaseWidth(int tile)
    {
        var p=Map[tile];
        return p.Terrain switch
        {
            "山地"=>48, "丛林"=>52, "森林"=>62, "丘陵"=>68, "沙漠"=>84,
            _=>p.Value>=7?60:90
        };
    }
    public EquipmentProfile Characteristics(Country c,string type,DivisionDesign? design=null)
    {
        var eq=design?.Profile??Equipment[type];
        double infantry=c.Has("infantry")?1.10:1;
        double auto=c.Has("automatic")?1.11:1;
        double artillery=c.Has("artillery")?1.11:1;
        bool armor=type=="armor",motor=type=="motor";
        bool medium=c.Has("medium") && armor;
        bool at=c.Has("antitank");
        double combined=c.Has("combined") && (armor || motor)?1.14:1;
        return eq with
        {
            Soft=eq.Soft*infantry*auto*artillery*combined,
            Hard=(eq.Hard+(at?7:0))*artillery*(medium?1.16:1),
            Guard=eq.Guard,
            Breakthrough=eq.Breakthrough*(medium?1.16:1)*combined,
            Armor=eq.Armor+(medium?15:0),
            Piercing=eq.Piercing+(at?32:0)+(medium?14:0)
        };
    }
    public Engagement? Encounter(int unit)=>S.Battles.Find(b=>b.TakingPart(unit));
    private bool InAction(int unit)
    {
        foreach(var battle in S.Battles)
        {
            if(battle.Lead==unit)return true;
            foreach(var t in battle.Troops)if(t.Unit==unit && t.Left<0)return true;
        }
        return false;
    }
    private bool Pinned(int at)
    {
        foreach(var battle in S.Battles)if(battle.To==at)return true;
        return false;
    }

    private readonly record struct FieldUnit(Country Side,Army Army,string Role);
    private readonly List<FieldUnit> _assault=[],_defenders=[];
    private readonly HashSet<int> _axes=[];
    private static bool CanPush(Army u,int day)=>u.RestUntil<=day && u.To==0 && u.Org>.14 && u.Strength>.08;
    private bool MayLead(Country c,Army army,Country enemy,int tile)
    {
        if(army.Theatre!=enemy.Tag || !Map[army.At].Adjacent.Contains(tile) ||
           !HostileBase(c,enemy,army.At) || Pinned(army.At))return false;
        return army.Order switch
        {
            "attack"=>army.Executing && army.Objective==tile && (army.Route.Count==0 || army.Route[0]==tile),
            "plan" or "front"=>army.Executing && army.Route.Count==0 && (army.FieldPlan==0 ||
                InAction(army.Id) || CanAdvance(c,army,enemy,tile)),
            "auto"=>army.Route.Count==0 && (AI(c) || c.Decisions.Contains("delegate")),
            _=>false
        };
    }

    private void Assemble(Engagement e,Country a,Country b,Army leader,int[]? preview,bool arrival=false)
    {
        var offensive=_assault;var defensive=_defenders;
        offensive.Clear();defensive.Clear();_axes.Clear();
        offensive.Add(new(a,leader,"lead"));_axes.Add(leader.At);
        if(!e.Landing)
        {
            foreach(var u in a.Armies)
            {
                if(u==leader || !Map[e.To].Adjacent.Contains(u.At) || !CanPush(u,D))continue;
                if(arrival && !e.Attacking(u.Id))continue;
                bool ordered=u.Order=="attack" && u.Executing && u.Objective==e.To && (u.Route.Count==0 || u.Route[0]==e.To);
                bool supporting=u.Order=="support" && u.Executing && u.Objective==e.To;
                bool automatic=leader.FieldPlan==0 && (e.AssignedSupport==null || e.AssignedSupport.Contains(u.Id)) &&
                    u.Order=="auto" && !Posted(u,D) && u.Theatre==b.Tag && u.Route.Count==0 &&
                    (AI(a) || a.Decisions.Contains("delegate")) && u.Org>.37 && u.Stance!="cautious";
                if(preview!=null)
                {
                    if(!preview.Contains(u.Id))continue;
                    supporting=automatic=false;
                }
                else if(!ordered && !supporting && !automatic)
                {
                    if(!SharedAdvance(leader,u))continue;
                    var pause=CheckAdvance(a,u);
                    if(pause is Delay.Screen or Delay.Guard)supporting=true;
                    else if(pause!=Delay.None)continue;
                }
                if(preview==null && u.LastCombat==D && !e.TakingPart(u.Id))continue;
                if(Pinned(u.At) || !HostileBase(a,b,u.At) || InAction(u.Id) && !e.Attacking(u.Id))continue;
                if(automatic && u.At!=e.From && Map[u.At].Value>=6 && R(u.At).Owner==a.Tag &&
                    !e.Attacking(u.Id))continue;
                // Only the assault column occupies the field. A neighbouring
                // formation offering automatic fire support must not abandon
                // its own guard position, even when it shares the origin.
                offensive.Add(new(a,u,supporting || automatic?"support":"attack"));
                _axes.Add(u.At);
            }
        }
        if(preview==null && !e.Landing)
        {
            KeepFlanks(a,e,leader);
            if(FormationPlan(leader) is {Kind:"thrust"} plan)StaggerAdvance(plan,leader,e);
        }
        double screen=0,traffic=0;int rearguard=0,columns=0;
        AddGarrison(b);
        foreach(var tag in a.Rivals)
        {
            var ally=C(tag);
            if(ally!=b && SharesDefence(ally,b,a,e.To))AddGarrison(ally);
        }
        void AddGarrison(Country c)
        {
            foreach(var u in c.Armies)
            {
                if(!arrival && !e.Landing && u.Retreat is {} column && u.At==e.From && u.To==e.To &&
                    column.ArrivesAt>TotalHours && column.Enemy==e.Attacker)
                {
                    columns+=u.Divisions;
                    traffic+=u.Divisions*u.Strength*(.055+.26*column.Cover+.43*u.Org*u.Usable);
                    if(column.ArrivesAt<=TotalHours+96 && (e.NextAssembly==0 || column.ArrivesAt<e.NextAssembly))
                        e.NextAssembly=column.ArrivesAt;
                }
                if(u.At!=e.To || u.Afloat || u.Retreat!=null || u.Strength<=.015 || u.Org<=.06 ||
                    u.LastRetreat>=D || u.LastPursuit>=D)continue;
                if(!u.Regrouping(D)){defensive.Add(new(c,u,"defend"));continue;}
                // Reassembled stragglers can block a road after a night on
                // site. They cannot join the firing line until fully ready.
                if(u.LastMoved>=D || u.Org<.17 || u.Strength<.24 || u.Supply<.21 || u.Usable<.35)continue;
                rearguard+=u.Divisions;
                screen+=u.Divisions*u.Strength*u.Usable*u.Org*(.5+.5*u.Supply);
            }
        }
        // The hourly occupation check may find fewer columns than the
        // most recent fire report (a supporting army can have retired).
        // Use the fresh roster for the move. Preserve that report's width,
        // approaches and terrain together with the troops who fought.
        if(arrival)return;
        e.RoadColumns=columns;
        e.RoadDelay=0;
        if(traffic>0)
        {
            double pressure=0;
            foreach(var item in offensive)
                if(item.Role!="support" && item.Army.At==e.From)
                    pressure+=FieldWeight(a,item.Army)*(Mobile(item.Army)?1.3:1);
            e.RoadDelay=Math.Min(.55,traffic/(1+traffic+pressure*.61));
        }
        e.Rearguard=rearguard;
        e.RearDelay=defensive.Count>0?0:Math.Min(.55,screen/(screen+1+leader.Divisions*leader.Strength*.5));
        e.Directions=_axes.Count;
        int basic=BaseWidth(e.To);
        e.Width=e.Landing?Math.Min(54,basic):basic+Math.Min(3,e.Directions-1)*basic/3;
        e.Ground=Map[e.To].Terrain;e.Urban=Map[e.To].Value>=7;e.River=!e.Landing && _assault.Exists(x=>Rivers.Crosses(x.Army.At,e.To));e.Fort=R(e.To).Fort;e.Works=EngagedWorks(e);
        e.Weather=Weather(e.To);
    }

    private Contingent Join(Engagement e,FieldUnit unit)
    {
        var a=unit.Army;
        var found=e.Troops.Find(t=>t.Unit==a.Id && t.Left<0);
        if(found==null)
        {
            found=new(){Unit=a.Id,Tag=unit.Side.Tag,At=a.At,Name=a.Name,Type=a.Type,Leader=a.Leader,
                Officer=Commander(unit.Side,a)?.Name??"未任命",Divisions=a.Divisions,Joined=D,JoinedHour=Hour};
            e.Troops.Add(found);
        }
        found.Template=a.ModelName;found.Role=unit.Role;
        found.DugIn=a.Dig;found.Prepared=a.Prepared;found.Experience=a.Experience;
        return found;
    }

    private static double Capacity(double supply)=>.34+.66*supply;
    private BattleWing MeasureWing(Engagement e,List<FieldUnit> stack,bool attack)
    {
        var wing=new BattleWing();
        DeployFront(e,stack,attack);
        double maxArmor=0,maxPierce=0;
        for(int j=0;j<stack.Count;j++)
        {
            var unit=stack[j];
            var a=unit.Army;var c=unit.Side;
            var t=_deployed[j];
            var kit=Characteristics(c,a.Type,a.Design);
            t.Kit=a.Kit;
            var crossing=attack && !e.Landing?Rivers.Crossing(a.At,e.To):null;
            t.Crossing=crossing?.Name??"";
            double obstacle=crossing?.Obstacle(c.Has("engineer"))??1;
            if(crossing!=null && a.Design?.Includes(DivisionDesign.Engineers)==true)
                obstacle=1+(obstacle-1)*.55;
            t.CrossingFactor=1/obstacle;
            double guns=Limit(a.Rifles/Math.Max(.15,a.Strength));
            double mechanized=Limit(a.ArmorFleet/Math.Max(.18,a.Strength));
            if(a.Needs.Tanks>0 && mechanized<1)
                kit=kit with {Armor=kit.Armor*mechanized,Hardness=kit.Hardness*mechanized,
                    Hard=kit.Hard*(.15+.85*mechanized),Piercing=kit.Piercing*(.35+.65*mechanized)};
            if(guns<1)kit=kit with {Piercing=kit.Piercing*(.32+.68*guns)};
            int deployed=t.Committed;
            t.Width=deployed*kit.Width;t.Fire=t.Cover=t.Loaded=t.RequestedRounds=0;
            t.Armor=kit.Armor;t.Pierce=kit.Piercing;
            // The quartermaster issued today's train before contact. A
            // capture on another front cannot undo that delivery. Forecasts
            // outside combat still quote the currently available line.
            t.Supply=attack && e.Landing?Limit(.74*c.SeaAccess+.15):
                e.Id==0?ReadySupply(c,a):ReadyRations(a,a.Issued);
            wing.Reserve+=a.Divisions-deployed;
            if(deployed==0)continue;
            wing.Kit+=a.Kit*deployed;
            wing.Width+=t.Width;wing.Divisions+=deployed;
            double skill=(.55+.62*c.Training)*(.79+.26*c.Readiness)*(.87+.002*c.Support);
            double fighting=0;
            foreach(var division in t.Line)
            {
                if(!division.OnLine)continue;
                fighting+=division.Strength*(.55+.45*division.Org);
                wing.Strength+=division.Strength;
                wing.Org+=division.Org;
            }
            double combat=fighting*(.19+.81*a.Usable)*(.87+.34*a.Experience)*skill*Capacity(t.Supply);
            double fuel=FuelReadiness(c,7);
            if(a.Type is "motor" or "armor")combat*=.55+.45*fuel;
            double leader=attack?AttackCommand(c,a,e,Map[e.To]):DefenseCommand(c,a);
            double plan=attack?1+.25*a.Prepared:1;
            double weather=attack?WeatherFactor(c,e.To):.90+.10*WeatherFactor(c,e.To);
            double position=attack?t.CrossingFactor:1+.28*a.Dig;
            if(attack && e.Landing)position*=(a.Type=="marines"?1.07:.72)*(c.Has("landing")?1:.72);
            if(attack && a.Type=="armor" && e.Ground is "山地" or "丛林")position*=.75;
            if(a.Design is {} template)
            {
                if(template.Includes(DivisionDesign.Engineers) && attack && e.Fort>0)position*=1.14;
                if(template.Includes(DivisionDesign.Signals) && attack)plan*=1.055;
            }
            if(attack && a.Stance=="rapid")position*=1.09;
            if(attack && a.Stance=="cautious")position*=.94;
            double strength=combat*leader*plan*weather*position;
            double rounds=Volley(e,a,t,attack,wing);
            double directed=strength*(.19+.81*rounds);
            t.Fire=directed*kit.Soft;
            t.Cover=strength*(attack?kit.Breakthrough:kit.Guard)*(.81+.19*rounds);
            wing.Soft+=t.Fire;wing.Hard+=directed*kit.Hard;wing.Cover+=t.Cover;
            wing.Supply+=t.Supply*deployed;
            wing.Hardness+=kit.Hardness*deployed;wing.Pierce+=kit.Piercing*deployed;wing.Armor+=kit.Armor*deployed;
            maxArmor=Math.Max(maxArmor,kit.Armor);maxPierce=Math.Max(maxPierce,kit.Piercing);
            wing.Command+=(leader-1)*deployed;wing.Planning+=(plan-1)*deployed;
            wing.Weather+=(weather-1)*deployed;wing.Position+=(position-1)*deployed;
        }
        int div=Math.Max(1,wing.Divisions);
        wing.Kit/=div;
        wing.Supply/=div;wing.Strength/=div;wing.Org/=div;wing.Hardness/=div;
        wing.Pierce=.55*maxPierce+.45*wing.Pierce/div;wing.Armor=.42*maxArmor+.58*wing.Armor/div;
        wing.Command=1+(wing.Command-1)/div;wing.Planning=1+(wing.Planning-1)/div;
        wing.Weather=1+(wing.Weather-1)/div;wing.Position=1+(wing.Position-1)/div;
        return wing;
    }

    // Cross-fire and protection are evaluated against the actual enemy mix.
    // A small armor detachment helps, but it cannot protect a whole army.
    private static void Exchange(BattleWing own,BattleWing enemy,double multiplier)
    {
        own.ArmorFactor=1+.34*Limit((own.Armor-enemy.Pierce)/Math.Max(1,own.Armor));
        own.Fire=(own.Soft*(1-enemy.Hardness)+own.Hard*enemy.Hardness)*own.Air*
            own.Coordination*own.Encirclement*own.ArmorFactor*multiplier;
        own.Cover*=own.ArmorFactor*own.Encirclement*multiplier;
    }

    private void EvaluateBattle(War w,Engagement e,Army lead,int[]? preview=null)
    {
        var a=C(e.Attacker);var b=C(e.Defender);
        e.Reassemble=false;e.NextAssembly=0;
        Assemble(e,a,b,lead,preview);
        foreach(var prior in e.Troops)
        {
            if(prior.Left>=0)continue;
            var here=prior.Role=="defend"?_defenders:_assault;
            bool present=false;
            foreach(var x in here)if(x.Army.Id==prior.Unit){present=true;break;}
            if(!present)prior.Left=D;
        }
        var xWing=e.Assault=MeasureWing(e,_assault,true);
        var yWing=e.Garrison=MeasureWing(e,_defenders,false);
        var p=Map[e.To];
        AirSupport(e,a,b);
        int elapsed=D-w.Start;
        double surprise=w.A==a.Tag?w.Surprise*Limit(1-elapsed/100.0):0;
        double doctrine=a.Doctrine switch {"机动"=>1.12,"纵深"=>.99,"筑垒"=>.92,"游击"=>.95,_=>1};
        double stance=a.Posture switch {"rapid"=>1.08,"cautious"=>.95,_=>1};
        double initiative=(a.Has("radio")?1.07:1)*(1+.06*Math.Min(3,e.Directions-1))*(1+surprise);
        xWing.Coordination=initiative*doctrine*stance*(.94+.12*a.Planning);
        var offensive=w.For(a.Tag);
        if(!e.Landing && offensive.Advancing)
            xWing.Coordination*=.94+.22*Sector(offensive,e.To)*FuelReadiness(a);
        if(a.Priority==e.To)xWing.Coordination*=1.06;
        if(b.Priority==e.To)yWing.Coordination*=1.07;
        if(b.Doctrine=="筑垒")yWing.Coordination*=1.07;
        if(b.Doctrine=="游击" && p.Tag==b.Tag)yWing.Coordination*=1.14;
        if(b.Posture=="hold")yWing.Coordination*=1.06;
        if(e.Id==0)
        {
            xWing.CutOff=!e.Landing && (Besieged(a,lead.At) || !CanSupply(a,lead.At));
            yWing.CutOff=Besieged(b,e.To) || !CanSupply(b,e.To);
        }
        else
        {
            xWing.CutOff=!e.Landing && (Besieged(a,lead.At) || lead.Distance>=39999);
            yWing.CutOff=Besieged(b,e.To) || _defenders.Count!=0 && !_defenders.Exists(t=>t.Army.Distance<39999);
        }
        if(xWing.CutOff)xWing.Encirclement=.66;
        if(yWing.CutOff)yWing.Encirclement=.61;
        e.Supply=xWing.Supply;
        e.Terrain=Obstacle(a,b,e.To,e.Works)*(1+R(e.To).Entrenchment*.25);
        Maneuvers(e);
        Exchange(xWing,yWing,1);
        Exchange(yWing,xWing,Math.Sqrt(e.Terrain));
        // Covered fire still wears down organization. Uncovered fire is
        // much more dangerous to equipment and personnel.
        static double Pressure(BattleWing side,BattleWing other)
        {
            double guarded=Math.Min(side.Fire,other.Cover);
            return .52*guarded+Math.Max(0,side.Fire-guarded);
        }
        xWing.Pressure=Pressure(xWing,yWing);yWing.Pressure=Pressure(yWing,xWing);
        e.Attack=xWing.Pressure;e.Defense=yWing.Pressure*Math.Sqrt(e.Terrain);
        e.Forecast=Limit(e.Attack/(e.Attack+e.Defense+.01));
    }

    public Result Estimate(Country c,int[] ids,int tile,out Engagement? preview)
    {
        preview=null;
        if(tile<=0 || tile>=Map.Length)return Result.No("请选择有效的陆地目标");
        var b=Controller(tile);
        var war=Conflict(c.Tag,b.Tag);
        if(war==null)return Result.No("未与控制该地块的政权交战");
        var chosen=c.Armies.Where(u=>ids.Contains(u.Id)).ToArray();
        if(chosen.Length==0 || chosen.Length!=ids.Distinct().Count())return Result.No("请先选择本国部队");
        foreach(var u in chosen)
        {
            if(!Map[tile].Adjacent.Contains(u.At) || !HostileBase(c,b,u.At))return Result.No($"{u.Name} 尚未抵达可进攻的相邻地块");
            if(!CanPush(u,D))return Result.No($"{u.Name} 正在行军、整补或组织度不足");
            if(Pinned(u.At) || InAction(u.Id))return Result.No($"{u.Name} 已在交战");
        }
        var lead=chosen[0];
        preview=new Engagement{Attacker=c.Tag,Defender=b.Tag,From=lead.At,To=tile,Lead=lead.Id,
            Km=Distance(lead.At,tile),War=war.Id,Begin=D,BeginHour=Hour,Last=D,Type="陆战"};
        EvaluateBattle(war,preview,lead,ids);
        return Result.Yes($"{At(tile)} · 有效火力占比 {preview.Forecast:P0} · 展开 {preview.Assault.Divisions} 师，对方 {preview.Garrison.Divisions} 师");
    }
}

