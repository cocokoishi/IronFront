using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    public const double CoalPerPlant=8;
    private static double CoalStorage(Country c)=>480+32*c.BaseCoal+80*c.Refineries;
    private void RestoreCoalSurvey()
    {
        // No foreign deliveries are retroactively credited. Survey current
        // control rather than granting an occupier its starting coalfields.
        foreach(var c in S.Countries.Values)
        {
            c.BaseCoal=c.Def.Coal;
            double daily=Lands(c.Tag).Sum(i=>Accessible(i).Coal);
            c.CoalDelta=Math.Round(daily-c.Def.Coal,6);
            c.Coal=Math.Min(CoalStorage(c),daily*17);
            c.CoalSupply=c.Refineries>0?Limit((daily+c.Coal)/Demand(c,"coal")):1;
        }
        S.CoalLedger=true;
    }

    // Run once after freight has arrived, before the fuel and rubber ledger.
    // Oil and rubber are co-products of one shift. Charge its coal only once.
    private void SupplyPlants(Country c)
    {
        c.Coal+=Extraction(c,"coal");
        double previous=c.CoalSupply;
        c.CoalSupply=TakeMaterial(ref c.Coal,Demand(c,"coal"),CoalStorage(c));
        if(c.CoalSupply<.65 && previous>=.65 && (c.Tag==S.Player || c.Def.GreatPower) &&
            Mark("coal/"+c.Tag,65))
            Report("coal_gap",c.Tag,note:$"燃料厂只收到所需煤炭的 {c.CoalSupply:P0}。本日合成油仅有 {c.StoredOil:N1} 单位。");
    }

    // A plant is a long-term hedge against unreliable fuel deliveries. It
    // needs a sustained source of coal and warrants fewer builds when current
    // purchases are dependable. Price the queue against projected wartime use.
    public int FuelPlantGap(Country c)
    {
        double burn=Math.Max(c.Consumption,Burn(c));
        if(burn<=0)return 0;
        int waiting=c.Building.Count(b=>b.Kind=="refinery");
        double receipts=0,feed=Extraction(c,"coal");
        foreach(var r in S.Agreements)
        {
            if(r.Kind!="trade")continue;
            if(r.A==c.Tag)
            {
                if(r.Goods=="coal")feed+=r.Average;
                if(r.Goods=="oil")receipts+=r.Average*(r.Route=="陆运"?.85:.64);
            }
            else if(r.B==c.Tag && r.Goods=="coal")feed-=r.Amount;
        }
        int room=(int)Math.Floor((feed+.0001)/CoalPerPlant-c.Refineries)-waiting;
        if(room<=0)return 0;
        bool alarm=Alarm(c) || c.Def.Expansionist;
        var uses=FuelUse(c);
        double daily=Math.Max(burn,c.AtWar?burn:alarm?
            uses.Civil+uses.Ground*3.1+uses.Fleet*2.4+uses.Air*2.5+uses.Columns:burn);
        double days=c.Fuel/Math.Max(.1,daily);
        double source=Extraction(c,"oil")+receipts;
        double yield=(c.Has("synthetic")?6.0:3.0)*(c.Has("refining")?1.20:1);
        double deficit=daily*(alarm?.90:.68)-source-yield*waiting;
        int slots=Math.Max(1,(int)(CivilCapacity(c)/22));
        if(deficit<yield*.27 || !c.AtWar && days>(alarm?380:110) || waiting>=slots)return 0;
        return Math.Min(Math.Min(slots-waiting,room),(int)Math.Ceiling(deficit/yield));
    }
}
