using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    private static readonly string[] LaterGovernments=["CRO","SLO","VIC"];

    // No new actors or random draws in 1936. Administrative boundaries,
    // population and equipment are derived from the actual handover.
    private static Country Unformed(Nation n)
    {
        var c=new Country{Tag=n.Tag,Exists=false,Government=n.Government,Doctrine=n.Doctrine,
            Stability=45,Unity=.45,Training=.55,Readiness=.45,Support=35,Supply=1,Crews=0};
        Politics(c);Staff(c);
        return c;
    }
    private void Constitute(Country local,Country predecessor,Country authority,int seat,
        int[] territory,double share,bool occupation,string patron)
    {
        if(local.Exists || !territory.Contains(seat) || territory.Any(i=>Controller(i)!=authority))
            throw new InvalidOperationException("接管地区不在主管部门控制内");
        local.Exists=true;local.OriginalCapital=local.Capital=seat;
        local.Jurisdiction=territory;
        local.Overlord=patron;local.Bloc=patron==""?"":C(patron).Bloc;
        local.Autonomy=patron==""?100:38;local.Power=48;
        local.FleetShare=new double[Oceans.Waters.Length];
        local.NextPlan=D+7;local.NextInitiative=D+18;local.NextReport=D+90;
        local.Technologies=[..predecessor.Technologies];
        local.Population=predecessor.Population*share;predecessor.Population-=local.Population;
        local.Reserves=predecessor.Reserves*share;predecessor.Reserves-=local.Reserves;
        local.Training=predecessor.Training*.9;local.Readiness=predecessor.Readiness*.8;
        local.Bank=predecessor.Bank*share;predecessor.Bank-=local.Bank;
        local.Ordnance.Stock=predecessor.Ordnance.Stock*share;
        predecessor.Ordnance.Stock-=local.Ordnance.Stock;
        foreach(string good in new[]{"guns","trucks","tanks","fuel","steel","coal","rubber"})
        {
            double amount=predecessor.Stock(good)*share;
            local.AddStock(good,amount);predecessor.AddStock(good,-amount);
        }
        foreach(int i in territory)
        {
            Transfer(i,local.Tag,!occupation);
            if(occupation)
            {
                R(i).Resistance=Math.Max(R(i).Resistance,23);
                continue;
            }
            var cores=Cores(i).ToList();
            if(!cores.Contains(local.Tag))cores.Add(local.Tag);
            S.CoreOverrides[i]=cores;
        }
        ReturnForces(authority);UpdateIndustry(authority);UpdateIndustry(local);
        local.FactoryFlow=MillRate(local);local.Consumption=Burn(local);
        local.OilFlow=Extraction(local,"oil")-local.Consumption;
        S.Revision++;
    }

    private void OccupationSector(Country from,Country to,int[] ids)
    {
        if(ids.Length==0 || !from.Active || !to.Active || from==to || ids.Any(i=>Controller(i)!=from))return;
        if(!Reassign(to,ids,false).Ok)return;
        foreach(int i in ids)R(i).Resistance=Math.Max(19,R(i).Resistance);
        UpdateIndustry(to);
        Report("sector",to.Tag,from.Tag,ids.FirstOrDefault(i=>Map[i].IsHub,ids[0]),
            "换防后原有主权记录保留。",ids.Length.ToString());
    }

    private void BalkanOccupation()
    {
        var ger=C("GER");var yug=C("YUG");var cro=C("CRO");
        int[] HeldByGermany(params int[] hubs)=>Origins["YUG"].Where(i=>Controller(i)==ger &&
            R(i).Owner=="YUG" && hubs.Contains(Map[i].Hub)).ToArray();
        bool italy=C("ITA").Active && Allies(ger,C("ITA")) &&
            S.Wars.Any(w=>w.Involves("ITA") && w.Involves("YUG"));
        var lands=HeldByGermany(990,991,994).Where(i=>!italy || !ItalianAdriaticDistrict(Map[i])).ToArray();
        Constitute(cro,yug,ger,990,lands,.35,true,"GER");
        if(Signed("budapest") && !Declined("backa") && HungarianPledge()==null && Allies(ger,C("HUN")) && HasStation(ger,C("HUN")))
            OccupationSector(ger,C("HUN"),HeldByGermany(997));
        if(Signed("sofia") && LaunchRight(ger,C("BUL"),yug))
            OccupationSector(ger,C("BUL"),HeldByGermany(993));
        if(italy)OccupationSector(ger,C("ITA"),HeldByGermany(992,994,996)
            .Where(i=>ItalianAdriaticDistrict(Map[i])).ToArray());
        Report("zagreb",cro.Tag,ger.Tag,990,"贝尔格莱德周边仍按战场控制线管理。",lands.Length.ToString());
    }
}
