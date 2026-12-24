namespace IronFront.Core;

public readonly record struct EquipmentLot(double Guns=0,double Tanks=0,double Trucks=0,
    double Planes=0,double Ships=0,double Convoys=0)
{
    public static EquipmentLot AtDepot(Country c)=>new(c.Guns,c.Tanks,c.Trucks,c.Aircraft,c.Ships,c.Convoys);
    public static EquipmentLot For(string item,double quantity)=>item switch {
        "guns"=>new(Guns:quantity),"tanks"=>new(Tanks:quantity),"trucks"=>new(Trucks:quantity),
        "planes"=>new(Planes:quantity),"ships"=>new(Ships:quantity),"convoys"=>new(Convoys:quantity),_=>default};
    public static EquipmentLot For(GearLoss kit)=>new(kit.Guns,kit.Tanks,kit.Trucks);
    public double Get(string item)=>item switch {
        "guns"=>Guns,"tanks"=>Tanks,"trucks"=>Trucks,"planes"=>Planes,"ships"=>Ships,"convoys"=>Convoys,
        _=>throw new ArgumentException("未知装备 "+item)};
    public static EquipmentLot operator +(EquipmentLot a,EquipmentLot b)=>
        new(a.Guns+b.Guns,a.Tanks+b.Tanks,a.Trucks+b.Trucks,a.Planes+b.Planes,a.Ships+b.Ships,a.Convoys+b.Convoys);
    public static EquipmentLot operator -(EquipmentLot a,EquipmentLot b)=>
        new(a.Guns-b.Guns,a.Tanks-b.Tanks,a.Trucks-b.Trucks,a.Planes-b.Planes,a.Ships-b.Ships,a.Convoys-b.Convoys);
    public static EquipmentLot operator *(EquipmentLot a,double fraction)=>
        new(a.Guns*fraction,a.Tanks*fraction,a.Trucks*fraction,a.Planes*fraction,a.Ships*fraction,a.Convoys*fraction);
    internal bool Valid()=>Guns is >=-.001 and <=1e15 && Tanks is >=-.001 and <=1e15 &&
        Trucks is >=-.001 and <=1e15 && Planes is >=-.001 and <=1e15 && Ships is >=-.001 and <=1e15 &&
        Convoys is >=-.001 and <=1e15;
}

// One closed day, plus two running averages. No per-army history and no
// reference to a mutable agreement, which may be cancelled before nightfall.
public sealed class EquipmentBook
{
    public int Day=-1,Samples;
    public double AfloatLoss;
    public EquipmentLot Opening,Closing,Made,Inward,Outward,Replacements,Recruits,Combat,Wear;
    public EquipmentLot LossRate,IssueRate;
    public bool Recording;
    public double FlightWear;

    internal void Begin(Country c)
    {
        Recording=true;FlightWear=AfloatLoss=0;
        Opening=EquipmentLot.AtDepot(c);
        Made=Inward=Outward=Replacements=Recruits=Combat=Wear=default;
    }

    internal void Close(Country c,int day)
    {
        Recording=false;
        Closing=EquipmentLot.AtDepot(c);
        Day=day;
        // Warm up with a true average and retain a 30-day smoothing factor
        // thereafter. An early major battle does not become permanent demand.
        Samples=Math.Min(30,Samples+1);
        double k=1d/Samples;
        LossRate+=(Combat+Wear-LossRate)*k;
        IssueRate+=(Replacements+Recruits+Outward-IssueRate)*k;
    }

    internal bool Valid(int day)=>FlightWear is >=0 and <=1e15 && Day>=-1 && Day<=day && Samples is >=0 and <=30 && AfloatLoss>=0 && AfloatLoss<=Combat.Convoys+1e-7 &&
        Opening.Valid() && Closing.Valid() && Made.Valid() && Inward.Valid() && Outward.Valid() &&
        Replacements.Valid() && Recruits.Valid() && Combat.Valid() && Wear.Valid() && LossRate.Valid() && IssueRate.Valid();
}

public sealed record EquipmentStatement(string Item,int Day,double Opening,double Made,double Inward,double Outward,
    double Replacements,double Recruits,double Combat,double Wear,double Other,double Closing,double SinceClose,
    double Current,double Missing,double AverageLoss,double AverageIssued,double AfloatLoss=0)
{
    // Rifles and vehicles are on a unit's books until the unit loses them.
    // Aircraft, warships and hulls remain on the national register in service.
    public bool InField=>Item is "guns" or "tanks" or "trucks";
    public double RegisterLoss=>InField?0:Combat+Wear-AfloatLoss;
    public double Net=>Closing-Opening;
}

public sealed partial class Simulation
{
    private static EquipmentLot IssuedEquipment(Army unit)
    {
        var model=unit.Needs;
        return new(unit.Divisions*model.Guns*unit.Rifles,unit.Divisions*model.Tanks*unit.ArmorFleet,
            unit.Divisions*model.Trucks*unit.MotorPool);
    }
    public static readonly string[] EquipmentItems=["guns","tanks","trucks","planes","ships","convoys"];
    public static EquipmentStatement[] Statements(Country c)
    {
        var book=c.Ledger;
        var gaps=Missing(c.Armies);
        EquipmentLot missing=new(gaps.Weapons,gaps.Tanks,gaps.Trucks,Math.Max(0,Math.Min(AirCapacity(c),c.Crews)-c.Aircraft));
        var rows=new EquipmentStatement[EquipmentItems.Length];
        for(int i=0;i<rows.Length;i++)
        {
            string key=EquipmentItems[i];
            double now=c.Stock(key);
            double open=book.Day<0?now:book.Opening.Get(key),close=book.Day<0?now:book.Closing.Get(key);
            double made=book.Made.Get(key),into=book.Inward.Get(key),sent=book.Outward.Get(key);
            double issue=book.Replacements.Get(key),train=book.Recruits.Get(key);
            double battle=book.Combat.Get(key),wear=book.Wear.Get(key);
            double afloat=key=="convoys"?book.AfloatLoss:0;
            double other=close-open-made-into+sent+issue+train+(i>=3?battle+wear-afloat:0);
            if(Math.Abs(other)<1e-8)other=0;
            rows[i]=new(key,book.Day,open,made,into,sent,issue,train,battle,wear,other,close,now-close,
                now,missing.Get(key),book.LossRate.Get(key),book.IssueRate.Get(key),afloat);
        }
        return rows;
    }
}
