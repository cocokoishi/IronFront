using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed record ProductionLine(string Item,int Share,double Mills,double Tooling,double Current,
    double Daily,double Month,double Stock,double Missing,int TrainingDays);
public sealed record MaterialFlow(string Item,double Stock,double Domestic,double Trade,double Demand,
    double Fulfilled,double AfterMonth,int FirstShortage);
public sealed record ProductionPreview(ProductionLine[] Lines,int MerchantShare,double Ships,double Convoys,
    double MonthShips,double MonthConvoys,MaterialFlow Steel,MaterialFlow Rubber,double BaseEfficiency,MaterialFlow Coal);

public sealed partial class Simulation
{
    public static readonly string[] Products=["guns","tanks","trucks","planes"];

    private static double LineStart(Country c)=>.51+(c.Has("assembly")?.21:0)+(c.Has("tooling")?.09:0);
    private static double LineRecovery(Country c)=>.0036+(c.Has("assembly")?.0015:0)+(c.Has("tooling")?.0011:0);

    public static bool ValidMix(int[] mix)=>mix.Length==4 && mix.All(p=>p is >=0 and <=100) && mix.Sum()==100;

    // Retain the trained staff on the existing share. Only the newly assigned
    // capacity has to learn the layout, fixtures and inspection procedures.
    private static double[] Retool(Country c,int[] mix,int? engineering=null)
    {
        var adjusted=(double[])c.Tooling.Clone();
        double start=LineStart(c);
        for(int i=0;i<4;i++)
        {
            int newLine=mix[i]*(100-(engineering??c.Engineering));
            int moved=newLine-c.Production[i]*(100-c.Engineering);
            if(moved>0)adjusted[i]+=(start-adjusted[i])*moved/newLine;
        }
        return adjusted;
    }
    public Result Allocate(Country c,int[] mix,int? merchant=null)
    {
        if(!ValidMix(mix))return Result.No("步兵、装甲、运输、飞机四条生产线之和必须为 100");
        if(merchant is <0 or >100)return Result.No("运输船占比应在 0 至 100 之间");
        if(merchant.HasValue && merchant!=c.MerchantShare && c.Yards<=0)return Result.No("本国没有可用船坞");
        if(!mix.SequenceEqual(c.Production))c.AutoIndustry=false;
        c.Tooling=Retool(c,mix);
        c.Production=[..mix];
        c.MerchantShare=merchant??c.MerchantShare;
        return Result.Yes($"军工 {string.Join(" / ",mix)}  ·  转产后熟练度 {string.Join(" / ",c.Tooling.Select(x=>x.ToString("P0")))}"+
            (c.Yards>0?$"  ·  运输船 {c.MerchantShare}%":""));
    }
    private static void TrainShifts(int[] mix,double[] tooling,double growth)
    {
        for(int i=0;i<4;i++)
            if(mix[i]>0)tooling[i]=Math.Min(1,tooling[i]+growth);
    }
    // Shell shops get their budget first. A workshop lent to engineering
    // still needs steel while a construction or repair queue is active.
    private static double SteelNeed(Country c,double rate,int[] mix,int shells)
    {
        double available=rate*(1-shells*.01);
        double equipment=(.82*mix[0]+1.34*mix[1]+.93*mix[2]+1.04*mix[3])*.01;
        double engineering=c.Building.Count>0?.31:0;
        return available*(equipment*(1-c.Engineering*.01)+engineering*c.Engineering*.01)+
            c.Yards*.29+rate*shells*.0126;
    }
    private static double RubberNeed(Country c,double rate,int[] mix,int shells)=>
        rate*(1-shells*.01)*(1-c.Engineering*.01)*(mix[2]+mix[3]+mix[1]*.42)*.003;
    private static double SteelStorage(Country c)=>1200+c.Mills*60+c.BaseSteel*35;
    private static double RubberStorage(Country c)=>600+c.Mills*20+c.BaseRubber*40;
    private static double TakeMaterial(ref double stock,double demand,double capacity)
    {
        double fraction=demand>0?Limit(stock/demand):1;
        stock=Limit(stock-demand,0,capacity);
        return fraction;
    }

    private readonly record struct Batch(double Flow,double Guns,double Tanks,double Trucks,double Planes,
        double Ships,double Convoys)
    {
        internal double[] Equipment()=>[Guns,Tanks,Trucks,Planes];
    }
    // Materials are abstract import-sensitive inputs. Local substitutes
    // and existing parts allow reduced output even when an input is scarce.
    private static Batch RunShifts(Country c,double rate,int[] mix,double[] tooling,int merchant,double steel,double rubber)
    {
        double work=rate*.01*(1-c.Ordnance.Share*.01)*(1-c.Engineering*.01);
        double infantry=work*mix[0]*tooling[0]*(.51+.49*steel);
        double armor=work*mix[1]*tooling[1]*(.35+.47*steel+.18*rubber);
        double motor=work*mix[2]*tooling[2]*(.40+.22*steel+.38*rubber);
        double air=work*mix[3]*tooling[3]*(.41+.26*steel+.33*rubber);
        double shipWork=c.Yards*c.IndustryHealth*(c.Has("shipyard")?1.28:1)*(.56+.44*steel);
        double transport=shipWork*(merchant*.01);
        return new(infantry+armor+motor+air,infantry*36,armor*(c.Has("armor")?.77:.67),motor*1.88,air*.84,
            (shipWork-transport)*.0068,transport*.012);
    }
    private static Batch CurrentBatch(Country c)=>RunShifts(c,MillRate(c),c.Production,c.Tooling,c.MerchantShare,c.SteelSupply,c.RubberSupply);
    public static double[] Output(Country c)=>CurrentBatch(c).Equipment();

    private static void Manufacture(Country c)
    {
        if(c.Engineering<100)TrainShifts(c.Production,c.Tooling,LineRecovery(c));
        double rate=MillRate(c);
        c.Steel+=Extraction(c,"steel");
        c.Rubber+=Extraction(c,"rubber");
        c.SteelSupply=TakeMaterial(ref c.Steel,SteelNeed(c,rate,c.Production,c.Ordnance.Share),SteelStorage(c));
        c.RubberSupply=TakeMaterial(ref c.Rubber,RubberNeed(c,rate,c.Production,c.Ordnance.Share),RubberStorage(c));
        Batch batch=RunShifts(c,rate,c.Production,c.Tooling,c.MerchantShare,c.SteelSupply,c.RubberSupply);
        var depot=c.Ordnance;
        depot.Produced=ShellRate(c,rate,depot.Share,c.SteelSupply);
        depot.Stock+=depot.Produced;
        c.FactoryFlow=batch.Flow+rate*depot.Share*.01;
        c.Guns+=batch.Guns;c.Tanks+=batch.Tanks;c.Trucks+=batch.Trucks;c.Aircraft+=batch.Planes;
        c.Ships+=batch.Ships;c.Convoys+=batch.Convoys;
        c.Ledger.Made=new(batch.Guns,batch.Tanks,batch.Trucks,batch.Planes,batch.Ships,batch.Convoys);
    }

    public double ContractBalance(Country c,string item)
    {
        double balance=0;
        foreach(var contract in S.Agreements)
        {
            if(contract.Goods!=item || contract.Kind is not ("trade" or "aid"))continue;
            string buyer=contract.Kind=="trade"?contract.A:contract.B;
            if(buyer==c.Tag)balance+=contract.Delivered;
            else if(contract.A==c.Tag || contract.B==c.Tag)balance-=contract.Shipped;
        }
        return balance;
    }

    // Freeze the economic environment, iterate the same material debits and
    // learning curve as the daily tick. Forecasts never mutate a save or RNG.
    public ProductionPreview PreviewIndustry(Country c,int[]? draft=null,int? merchant=null)
    {
        int[] mix=draft??c.Production;
        if(!ValidMix(mix) || merchant is <0 or >100)throw new ArgumentException("产能分配超出范围");
        int share=merchant??c.MerchantShare;
        double[] start=Retool(c,mix),trained=[..start],current=Output(c),month=new double[4];
        double growth=LineRecovery(c);
        double steel=c.Steel,rubber=c.Rubber,coal=c.Coal;
        double coalSource=Extraction(c,"coal"),foreignCoal=ContractBalance(c,"coal");
        double needCoal=Demand(c,"coal"),maxCoal=CoalStorage(c),firstCoal=1;
        var rubberFields=SourceOutput(c,"rubber").Fields;
        double latex=c.Has("synthetic")?c.Refineries:0;
        double steelSource=Extraction(c,"steel"),rubberSource=Extraction(c,"rubber");
        double foreignSteel=ContractBalance(c,"steel"),foreignRubber=ContractBalance(c,"rubber");
        double rate=MillRate(c);
        double needSteel=SteelNeed(c,rate,mix,c.Ordnance.Share),needRubber=RubberNeed(c,rate,mix,c.Ordnance.Share);
        double maxSteel=SteelStorage(c),maxRubber=RubberStorage(c);
        double firstSteel=1,firstRubber=1,ships=0,convoys=0;
        int lowSteel=0,lowRubber=0,lowCoal=0;
        Batch first=default;
        for(int day=1;day<=30;day++)
        {
            if(c.Engineering<100)TrainShifts(mix,trained,growth);
            steel=Math.Max(0,steel+foreignSteel)+steelSource;
            coal=Math.Max(0,coal+foreignCoal)+coalSource;
            double supply=TakeMaterial(ref coal,needCoal,maxCoal);
            if(day==1){firstCoal=supply;rubberSource=rubberFields+latex*supply;}
            if(supply<1 && lowCoal==0)lowCoal=day;
            rubber=Math.Max(0,rubber+foreignRubber)+rubberFields+latex*supply;
            double s=TakeMaterial(ref steel,needSteel,maxSteel),r=TakeMaterial(ref rubber,needRubber,maxRubber);
            var batch=RunShifts(c,rate,mix,trained,share,s,r);
            if(day==1){first=batch;firstSteel=s;firstRubber=r;}
            if(s<1 && lowSteel==0)lowSteel=day;
            if(r<1 && lowRubber==0)lowRubber=day;
            month[0]+=batch.Guns;month[1]+=batch.Tanks;month[2]+=batch.Trucks;month[3]+=batch.Planes;
            ships+=batch.Ships;convoys+=batch.Convoys;
        }
        var gaps=Missing(c.Armies);
        double[] missing=[gaps.Weapons,gaps.Tanks,gaps.Trucks,Math.Max(0,Math.Min(AirCapacity(c),c.Crews)-c.Aircraft)];
        var rows=new ProductionLine[4];
        var daily=first.Equipment();
        for(int i=0;i<4;i++)rows[i]=new(Products[i],mix[i],c.Mills*mix[i]*.01*(1-c.Ordnance.Share*.01)*(1-c.Engineering*.01),start[i],
            current[i],daily[i],month[i],c.Stock(Products[i]),missing[i],mix[i]>0 && c.Engineering<100?(int)Math.Ceiling((1-start[i])/growth):0);
        return new(rows,share,first.Ships,first.Convoys,ships,convoys,
            new("steel",c.Steel,steelSource,foreignSteel,needSteel,firstSteel,steel,lowSteel),
            new("rubber",c.Rubber,rubberSource,foreignRubber,needRubber,firstRubber,rubber,lowRubber),c.Efficiency,
            new("coal",c.Coal,coalSource,foreignCoal,needCoal,firstCoal,coal,lowCoal));
    }
}
