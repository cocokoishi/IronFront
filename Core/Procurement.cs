using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed record EquipmentRequirement(string Item,double Stock,double Missing,double Training,double Reserve,
    double LossRate,double Aid,double Target,double NeededDaily,int Share);
public sealed record ProcurementPlan(bool Automatic,int Engineering,double Construction,int[] Mix,
    EquipmentRequirement[] Needs,string Reason);

public sealed partial class Simulation
{
    // Forecast the next training intake from roles still needed. Men already
    // committed and kits reserved at enlistment must not be counted again.
    public ProcurementPlan Procurement(Country side,RecruitingPlan? recruits=null)
    {
        var force=recruits??ForcePlan(side);
        bool alert=Alarm(side) || side.Def.Expansionist;
        bool war=side.AtWar;
        double horizon=war?84:alert?136:205;
        double manpower=Math.Max(0,side.Reserves-force.ManpowerFloor)+Math.Max(0,side.DraftBalance)*.45;
        double slots=Math.Min(Math.Max(0,force.Target-force.Existing),Math.Min(manpower/12000,Math.Max(2,side.Mills*.62)));
        double open=force.Arms.Sum(row=>Math.Max(0,row.Goal-row.Active-row.InTraining));
        double rifles=0,tanks=0,trucks=0;
        foreach(var role in force.Arms)
        {
            var design=Divisions[role.Kind];
            double openings=Math.Max(0,role.Goal-role.Active-role.InTraining);
            double count=openings*slots/Math.Max(1,open);
            rifles+=design.Guns*count;tanks+=design.Tanks*count;trucks+=design.Trucks*count;
        }
        // Allow a training line to proceed when its cost rounds up to a
        // whole formation. Do not pre-buy tanks for a foot army.
        if(force.Batch>0)
        {
            var order=Divisions[force.Kind];
            rifles=Math.Max(rifles,order.Guns*force.Batch);
            tanks=Math.Max(tanks,order.Tanks*force.Batch);
            trucks=Math.Max(trucks,order.Trucks*force.Batch);
        }
        double nominal=side.Armies.Sum(u=>(double)u.Needs.Guns*u.Divisions);
        double tracks=force.Fuel.Tanks+force.Missing.Tanks;
        double wheels=force.Fuel.Trucks+force.Missing.Trucks;
        double bases=AirCapacity(side);
        double air=Math.Min(bases,side.Crews+CrewIntake(side)*horizon);
        double reserve=war?.27:alert?.22:.12;
        double motorPool=side.Mills>=3 && force.Existing>4?Math.Min(1200,120*(1+side.Mills/14)):0;
        double[] gaps=[force.Missing.Weapons,force.Missing.Tanks,force.Missing.Trucks,Math.Max(0,air-side.Aircraft)];
        double[] issue=[rifles,tanks,trucks,0];
        double[] buffer=[nominal*reserve,tracks*reserve*1.22,wheels*reserve*1.08+motorPool,air*reserve];
        double[] rate=[36,side.Has("armor")?.77:.67,1.88,.84];
        double raw=Math.Max(0,MillRate(side)*(1-side.Ordnance.Share*.01));
        // Estimate the labor actually needed per delivered article, including
        // the different steel and rubber sensitivities of each product line.
        double s=side.SteelSupply,r=side.RubberSupply;
        double[] input=[.51+.49*s,.35+.47*s+.18*r,.40+.22*s+.38*r,.41+.26*s+.33*r];
        var result=new EquipmentRequirement[4];double[] labor=new double[4];
        double need=0;
        for(int i=0;i<4;i++)
        {
            string key=Products[i];
            double stock=side.Stock(key);
            double losses=side.Ledger.LossRate.Get(key);
            double aid=0;
            foreach(var deal in S.Agreements)
                if(deal.Kind=="aid" && deal.Goods==key)
                    aid+=deal.A==side.Tag?deal.Amount:deal.B==side.Tag?-deal.Average:0;
            double safety=Math.Max(buffer[i],losses*(war?75:45));
            // Aircraft in service are included in the national count.
            double target=(i==3?air:gaps[i])+issue[i]+safety;
            double flow=Math.Max(0,losses+aid+(target-stock)/horizon);
            if(stock<gaps[i] && i!=3)flow+=(gaps[i]-stock)/(war?36:70);
            labor[i]=flow/(rate[i]*input[i]*Math.Max(.65,side.Tooling[i]));
            need+=labor[i];
            result[i]=new(key,stock,gaps[i],issue[i],safety,losses,aid,target,flow,0);
        }
        int engineering=raw<=.0001?0:Math.Clamp((int)Math.Floor(100*(1-need*1.075/raw)),0,100);
        int[] mix=[..side.Production];
        if(need>.00001)
        {
            double[] exact=labor.Select(x=>100*x/need).ToArray();
            for(int i=0;i<4;i++)mix[i]=(int)Math.Floor(exact[i]);
            foreach(int i in Enumerable.Range(0,4).OrderByDescending(i=>exact[i]-mix[i]).Take(100-mix.Sum()))mix[i]++;
        }
        for(int i=0;i<4;i++)result[i]=result[i] with {Share=mix[i]};
        string pressure=Goods(Products[Array.IndexOf(labor,labor.Max())]);
        string reason=raw<=.0001?"没有可用军工产能。":engineering==100?"库存足够支应当前的补员和征训。":
            need>raw?$"当前产能不足，{pressure}占用的工时最多。":$"优先补充{pressure}，多余工时可支援工程。";
        return new(side.AutoIndustry,engineering,EngineeringCapacity(side,engineering),mix,result,reason);
    }

    private static void SetFactoryOrder(Country side,int[] mix,int engineering)
    {
        if(side.Engineering==engineering && side.Production.SequenceEqual(mix))return;
        side.Tooling=Retool(side,mix,engineering);
        side.Production=[..mix];side.Engineering=engineering;
    }

    public Result ProcurementPolicy(Country side,string mode,int share=0)
    {
        if(!side.Active || mode is not ("auto" or "apply" or "manual" or "works") || share is <0 or >100)
            return Result.No("请选择 auto、apply、manual 或 0 至 100 之间的工程支援占比");
        if(mode is "auto" or "apply")
        {
            var plan=Procurement(side);
            SetFactoryOrder(side,plan.Mix,plan.Engineering);
        }
        else if(mode=="works")SetFactoryOrder(side,side.Production,share);
        side.AutoIndustry=mode=="auto";
        return Result.Yes((side.AutoIndustry?"持续按需调配":"已固定军工安排")+$" · 工程 {side.Engineering}% · 装备 {string.Join(" / ",side.Production)}");
    }

    private void ReviewWorkshops(Country side,RecruitingPlan? draft=null)
    {
        if(side.Mills==0)return;
        var plan=Procurement(side,draft);
        SetFactoryOrder(side,plan.Mix,plan.Engineering);
    }

    // Only an AI cabinet may sign an aid agreement on its own. An elected
    // workshop manager has no authority over the player's foreign policy.
    private void ReviewRelief(Country donor)
    {
        if(donor.Support<38 || donor.Mills<4 || donor.VictoryLoss>.07 ||
            donor.Bloc=="" && donor.Overlord=="" && !Active.Any(x=>x.Overlord==donor.Tag))return;
        foreach(var old in S.Agreements.Where(r=>r.Relief && r.A==donor.Tag).ToArray())
        {
            var target=C(old.B);
            if(!target.Active || !target.AtWar || !Allies(donor,target) ||
                donor.Stock(old.Goods)-old.Amount*25<Procurement(donor).Needs.First(n=>n.Item==old.Goods).Target ||
                target.Stock(old.Goods)>=ReliefRequest(target,old.Goods))
                Cancel(old);
        }
        if(S.Agreements.Any(r=>r.Relief && r.A==donor.Tag))return;
        var partners=Active.Where(c=>c!=donor && c.AtWar && Allies(donor,c) && !donor.Hostile(c.Tag)).ToArray();
        if(partners.Length==0)return;
        var spare=Procurement(donor).Needs;
        double best=0,rate=0;string goods="";Country? recipient=null;
        foreach(var partner in partners)
        {
            var route=Transport(donor,partner);
            if(route.Efficiency<.38)continue;
            foreach(var item in spare)
            {
                string key=item.Item;
                double available=item.Stock-1.12*item.Target;
                if(available<=0 || S.Agreements.Any(r=>r.Kind=="aid" && r.B==partner.Tag && r.Goods==key))continue;
                double required=ReliefRequest(partner,key);
                double gap=required-partner.Stock(key);
                if(gap<=0)continue;
                double amount=Math.Min(key=="guns"?480:15,Math.Min(available/90,gap/46));
                if(amount<(key=="guns"?8:.3))continue;
                double score=route.Efficiency*gap/required*(1+partner.VictoryLoss+.5*Limit(available/gap));
                if(score<=best)continue;
                best=score;goods=key;rate=amount;recipient=partner;
            }
        }
        if(recipient!=null && Lend(donor,recipient,goods,Math.Round(rate,2)).Ok)
            S.Agreements[^1].Relief=true;
    }

    private static double ReliefRequest(Country c,string item)
    {
        if(item=="planes")return .87*Math.Min(c.Crews,AirCapacity(c));
        var gaps=Missing(c.Armies);
        return item switch
        {
            "guns"=>gaps.Weapons+c.Divisions*140,
            "trucks"=>gaps.Trucks+c.Divisions*6,
            "tanks"=>gaps.Tanks+FuelUse(c).Tanks*.054,
            _=>0
        };
    }

    private void ReviewPlayerWorkshops(Country side)
    {
        if(side.AutoIndustry && !AI(side) && (Every(side,21) || side.WarDays==1))
            ReviewWorkshops(side);
    }
}

