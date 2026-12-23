using System.Text.Json.Serialization;
using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Army
{
    [JsonIgnore] public int Establishment=>Design?.Men??Size(Type);
    [JsonIgnore] public DivisionSpec Needs=>Design?.Model??Simulation.Divisions[Type];
    [JsonIgnore] public string ModelName=>Design?.Name??Simulation.UnitName(Type)+"师";
    [JsonIgnore] public int Width=>Design?.Width??Simulation.Equipment[Type].Width;
    [JsonIgnore] public double Demand=>Design?.Cargo??(Type=="armor"?1.5:Type=="motor"?1.22:Type=="militia"?.7:1);
    [JsonIgnore] public double Kit
    {
        get
        {
            var model=Needs;
            double tanks=model.Tanks>0?.54:0;
            double trucks=model.Trucks>0?Type=="motor"?.40:model.Tanks>0?.16:.085:0;
            return Rifles*(1-tanks-trucks)+ArmorFleet*tanks+MotorPool*trucks;
        }
    }
    [JsonIgnore] public double Usable=>Math.Min(1,Kit/Math.Max(.12,Strength));
    [JsonIgnore] public double Mobility=>Needs.Trucks==0?1:
        Math.Min(1,MotorPool/Math.Max(.22,Strength));

    public void BlendEquipment(double weight,double guns=1,double tanks=1,double trucks=1)
    {
        Rifles=Limit(Rifles+(guns-Rifles)*weight);
        ArmorFleet=Limit(ArmorFleet+(tanks-ArmorFleet)*weight);
        MotorPool=Limit(MotorPool+(trucks-MotorPool)*weight);
    }
}

public readonly record struct GearLoss(double Guns,double Tanks,double Trucks)
{
    public static GearLoss operator +(GearLoss x,GearLoss y)=>new(x.Guns+y.Guns,x.Tanks+y.Tanks,x.Trucks+y.Trucks);
    [JsonIgnore] public string Text=>$"武器 {Guns:N0}   坦克 {Tanks:0.0}   卡车 {Trucks:0.0}";
}

public readonly record struct Shortfalls(double Men,double Weapons,double Tanks,double Trucks);

public sealed partial class Simulation
{
    public static Shortfalls Missing(IEnumerable<Army> units)
    {
        double men=0,guns=0,tanks=0,trucks=0;
        foreach(var unit in units)
        {
            var model=unit.Needs;int count=unit.Divisions;
            men+=(1-unit.Strength)*count*unit.Establishment;
            guns+=(1-unit.Rifles)*count*model.Guns;
            tanks+=(1-unit.ArmorFleet)*count*model.Tanks;
            trucks+=(1-unit.MotorPool)*count*model.Trucks;
        }
        return new(men,guns,tanks,trucks);
    }

    public Result SetReplacements(Country c,int[] ids,string priority)
    {
        var chosen=c.Armies.Where(a=>ids.Contains(a.Id)).ToList();
        if(chosen.Count==0 || chosen.Count!=ids.Distinct().Count())return Result.No("请选择本国部队");
        if(priority is not ("first" or "standard" or "hold"))return Result.No("请使用 first、standard 或 hold");
        foreach(var unit in chosen)unit.Replacement=priority;
        return Result.Yes($"{chosen.Count} 个编组的补充优先级已变更");
    }

    // The field stock is distinct from the national depot. Combat losses
    // remove equipment from the engaged share. Only actual replacement
    // deliveries are deducted from a country's production inventory.
    private static GearLoss DamageKit(Country c,Army unit,double engagedFraction,double loss)
    {
        double rifles=unit.Rifles,armor=unit.ArmorFleet,motor=unit.MotorPool;
        double fraction=engagedFraction*loss*(1.28-.26*unit.Experience);
        double maintenance=c.Has("repair")?.71:1;
        unit.Rifles=Limit(unit.Rifles-fraction*(c.Has("tooling")?.84:1));
        if(unit.Needs.Tanks>0)unit.ArmorFleet=Limit(unit.ArmorFleet-fraction*maintenance*1.28);
        if(unit.Needs.Trucks>0)unit.MotorPool=Limit(unit.MotorPool-fraction*maintenance*.91);
        int n=unit.Divisions;
        var losses=new GearLoss((rifles-unit.Rifles)*n*unit.Needs.Guns,(armor-unit.ArmorFleet)*n*unit.Needs.Tanks,
            (motor-unit.MotorPool)*n*unit.Needs.Trucks);
        if(c.Ledger.Recording)c.Ledger.Combat+=EquipmentLot.For(losses);
        return losses;
    }

    private static void Deliver(ref double stock,ref double ratio,double daily,double total)
    {
        if(total==0 || stock<=0 || ratio>=1)return;
        double used=Math.Min(stock,Math.Min(1-ratio,daily)*total);
        stock=Math.Max(0,stock-used);
        ratio=Limit(ratio+used/total);
    }

    private static void Reinforce(Country c,Army u)
    {
        if(u.Afloat || u.Retreat!=null || u.Replacement=="hold" || u.Issued<.21 || u.Distance>=39999)return;
        double depth=1/(1+Math.Pow(u.Distance/1400,1.65));
        double flow=u.Issued*depth*(u.To>0?.72:1);
        double daily=(c.AtWar?.006:.003)*flow;
        var model=u.Needs;
        int n=u.Divisions;
        double guns=c.Guns,tanks=c.Tanks,trucks=c.Trucks;
        Deliver(ref c.Guns,ref u.Rifles,daily*1.65,n*model.Guns);
        Deliver(ref c.Tanks,ref u.ArmorFleet,daily*1.12,n*model.Tanks);
        Deliver(ref c.Trucks,ref u.MotorPool,daily*1.41,n*model.Trucks);
        c.Ledger.Replacements+=new EquipmentLot(guns-c.Guns,tanks-c.Tanks,trucks-c.Trucks);
        double complement=n*u.Establishment;
        double room=(Math.Min(1,u.Rifles+.07)-u.Strength)*complement;
        if(room<=0 || c.Reserves<=0)return;
        double incoming=Math.Min(room,Math.Min(c.Reserves,complement*daily));
        c.Reserves-=incoming;c.Mobilized+=incoming;
        double veteran=u.Men;
        u.Strength=Limit(u.Strength+incoming/complement);
        u.Experience=(veteran*u.Experience+incoming*c.Training*.19)/(veteran+incoming);
    }

    private static void ReplaceLosses(Country c,int day)
    {
        // Split the scarce depot stock between equal-priority formations by
        // rotating their service order, then serve the normal allocation.
        int total=c.Armies.Count;
        for(int group=0;group<2;group++)
        for(int j=0;j<total;j++)
        {
            var u=c.Armies[(j+day)%total];
            if((group==0)!=(u.Replacement=="first") || day-u.LastCombat<=1)continue;
            if(u.Strength>=1 && u.Rifles>=1 && u.ArmorFleet>=1 && u.MotorPool>=1)continue;
            Reinforce(c,u);
        }
    }
}
