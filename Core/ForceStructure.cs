using static IronFront.Core.Catalog;

namespace IronFront.Core;

public readonly record struct ServiceFuel(double Ground,double Air,double Fleet,double Columns,double Civil,double Tanks,double Trucks)
{
    public double Total=>Ground+Air+Fleet+Columns+Civil;
}

public sealed record ArmTarget(string Kind,string Name,int Active,int InTraining,int Goal);
public sealed record RecruitingPlan(int Target,int Existing,int At,string Reason,string Kind,int Batch,
    double ManpowerFloor,Shortfalls Missing,ArmTarget[] Arms,ServiceFuel Fuel)
{
    public int Cadres { get; init; }
    public int Parallel { get; init; }
    public int ClassSize { get; init; }
    public string Training=>$"可用教官组 {Cadres}   建议同时训练 {Parallel} 批，每批至多 {ClassSize} 师";
}

public sealed partial class Simulation
{
    // Only vehicles issued to a formation consume motor fuel. Uncrewed tanks
    // and crates at the national depot can be sold or assigned without
    // changing the cost of today's patrols. Army trucks and motor companies
    // are independent fleets.
    private static double GroundUse(Country c,Army unit,out double armor,out double motor)
    {
        var needs=unit.Needs;
        armor=unit.Divisions*needs.Tanks*Math.Min(unit.ArmorFleet,unit.Strength);
        motor=unit.Divisions*needs.Trucks*Math.Min(unit.MotorPool,unit.Strength);
        if(unit.Afloat)return 0;
        double tempo=unit.To>0?1.12:unit.Executing && unit.Order is "attack" or "support"?1.22:
            c.AtWar?.38+.62*unit.Request:.225;
        if(c.Posture=="rapid" && c.AtWar)tempo*=1.11;
        return (unit.Divisions*.067*unit.Strength+armor*.0031+motor*.00085)*tempo;
    }

    public static ServiceFuel FuelUse(Country c)
    {
        double ground=0,tanks=0,trucks=0;
        foreach(var unit in c.Armies)
        {
            ground+=GroundUse(c,unit,out double armor,out double motor);
            tanks+=armor;trucks+=motor;
        }
        double ready=ReadyPlanes(c),free=ready,flying=0;
        // Prioritize the same wings as SortiePlan when damaged runways
        // leave fewer positions than there are nominal aircraft.
        foreach(var wing in c.Wings)
        {
            double assigned=Math.Min(free,wing.Size);
            if(wing.Mission!="reserve")flying+=assigned;
            free-=assigned;
        }
        if(c.AirMission!="reserve")flying+=free;
        double air=(.18*ready+.82*flying)*.0022*(c.AtWar?1.06:.27);
        double patrol=c.SeaMission switch { "reserve"=>.28,"supremacy"=>1.21,"raid"=>1.12,_=>1 };
        double fleet=c.Ships*.089*patrol*(c.AtWar?1.1:.31);
        double civilian=(c.Factories*.035+c.Population*.000000023)*c.IndustryHealth;
        if(c.RationDays>0)civilian*=.35;
        return new(ground,air,fleet,TransportFuel(c),civilian,tanks,trucks);
    }
    private static double FlightFuelRate(Country c)=>.82*.0022*(c.AtWar?1.06:.27);
    public static double Burn(Country c)=>FuelUse(c).Total;

    private bool Alarm(Country c)=>c.AtWar || S.Tension>34 && c.Def.GreatPower ||
        S.Orders.Any(o=>o.Target==c.Tag) || c.Aim!="" && c.Pressure>.54;

    // Experienced formations at home can instruct more than one incoming
    // draft at a time. The staff has to release these cadres when their
    // parent units go overseas, march, take casualties or engage the enemy.
    private int TrainingCadres(Country side)
    {
        if(side.Conscription<1 || side.Training<.6 || side.Mills<6 || side.Supply<.53 ||
            side.Besieged!=0 || side.Readiness<.44)return 0;
        double local=0;
        foreach(var u in side.Armies)
        {
            if(InTransit(u) || u.Regrouping(D) || u.Strength<.72 || u.Org<.41 || u.Supply<.43 ||
                u.At<=0 || Controller(u.At)!=side || !Connected(u.At,side.Capital) ||
                !IsCore(side.Tag,u.At) || InAction(u.Id) || Pinned(u.At) ||
                Map[u.At].Adjacent.Any(i=>side.Hostile(R(i).Control)))continue;
            local+=u.Divisions*u.Strength*Limit(.43+u.Experience*1.5);
        }
        double volunteers=side.Conscription>=2?1:.6;
        int grades=(int)Math.Round(4*volunteers*Limit((side.Training-.56)/.32)*Limit(side.Stability/60));
        return Math.Min(grades,Math.Min(side.Mills/6,(int)(local/11)));
    }

    // Staff recommendations and AI recruiting use the same order of battle,
    // including units still in the training pipeline and existing shortages.
    public RecruitingPlan ForcePlan(Country c)
    {
        var fuel=FuelUse(c);
        var gaps=Missing(c.Armies);
        int existing=c.Divisions+c.Recruits.Sum(r=>r.Count);
        bool maritime=c.Doctrine=="制海";
        bool inland=c.AtWar && c.Rivals.Any(tag=>Contact(c,C(tag)));
        bool home=c.VictoryLoss>.015 || c.AtWar && c.Rivals.Any(tag=>Border(c,C(tag))
            .Any(e=>IsCore(c.Tag,e.From) && !IsOverseas(c,e.From)));
        double share=c.AtWar?home?.051:inland?.042:maritime?.017:.032:
            c.Def.Expansionist?.032:Alarm(c)?.023:.014;
        if(maritime)
        {
            if(!c.AtWar && c.Government=="议会")
                share*=Limit(.25+c.Support*.006+S.Tension*.002,.29,.92);
            else if(inland)share*=.82;
        }
        int ceiling=Math.Max(c.Def.Divisions,c.Mills*4+c.Def.Divisions/2);
        int total=Math.Min(ceiling,(int)(share*c.Population/14000));
        double reserve=c.AtWar?Math.Max(gaps.Men*1.08,c.Fielded*(home?.027:.047)):gaps.Men*.67;
        double oil=FuelReadiness(c,70);
        double fleet=Limit((c.Trucks+fuel.Trucks)/(65*Math.Max(1,existing)));
        double ability=Limit((c.Mills+1)*4.2/Math.Max(9,existing));
        double roads=0,weight=0;
        foreach(var u in c.Armies)
        {
            var p=Map[u.At];
            double factor=u.Theatre!=""?1:.28;
            roads+=factor*Limit(1.22/p.Difficulty,.35,1);
            weight+=factor;
        }
        double terrain=weight>0?roads/weight:1;
        double drive=(.15+.85*oil)*(.38+.62*ability)*(.46+.54*fleet)*terrain;
        // The staff budgets a screen of infantry around mobile groups.
        // The targets are planning preferences, never restrictions on a
        // player's recruitment or on a captured formation.
        double armor=c.Has("armor")?drive*(c.Doctrine switch
            {"机动"=>.163,"纵深"=>.111,"筑垒"=>.066,"游击"=>.026,_=>.087}):0;
        double motor=c.Has("machine")?drive*(c.Doctrine switch
            {"机动"=>.165,"纵深"=>.092,"制海"=>.173,"游击"=>.045,_=>.096}):0;
        double marine=c.Has("landing") && c.Convoys>7 && c.Ships>4?
            Math.Min(maritime?.115:.041,(4+c.Convoys*.097)/Math.Max(1,total)):0;
        double militia=c.Doctrine=="游击"?.32:c.Training<.51 && home?.15:0;
        int[] goals=[total,(int)Math.Round(total*armor),(int)Math.Round(total*motor),
            (int)Math.Round(total*militia),(int)Math.Round(total*marine)];
        goals[0]-=goals.Skip(1).Sum();
        var counts=new ArmTarget[UnitKinds.Length];
        for(int i=0;i<counts.Length;i++)
        {
            string kind=UnitKinds[i];
            counts[i]=new(kind,UnitNames[i],c.Armies.Where(a=>a.Type==kind).Sum(a=>a.Divisions),
                c.Recruits.Where(r=>r.Kind==kind).Sum(r=>r.Count),goals[i]);
        }
        int cadres=TrainingCadres(c);
        int parallel=Math.Clamp(1+c.Mills/12+(cadres>=2?1:0),1,6);
        int size=Math.Clamp(Math.Max(1,c.Mills/9)+cadres,1,8);
        int site=c.Capital;
        RecruitingPlan Plan(string why,string kind="",int number=0)=>
            new(total,existing,site,why,kind,number,reserve,gaps,counts,fuel)
                {Cadres=cadres,Parallel=parallel,ClassSize=size};
        if(!c.Active || c.Capital<=0)return Plan("没有可用的征集地区");
        if(existing>=total)return Plan("现役与在训师已达到当前需求，优先补充现有部队");
        if(c.Recruits.Count>=parallel)return Plan("现有训练单位已占用可用教官，等待结业");
        if(Controller(site)!=c || Pinned(site) || Besieged(c,site))
        {
            site=Lands(c.Tag).Where(i=>Map[i].IsHub && IsCore(c.Tag,i) && !Pinned(i) &&
                !Map[i].Adjacent.Any(j=>c.Hostile(R(j).Control)))
                .MinByOrDefault(i=>10*R(i).Damage-Map[i].Value-R(i).Rail);
            if(site==0)return Plan("征集区受阻，找不到安全的本土驻地");
        }
        int batch=Math.Min(size,total-existing);
        double men=c.Reserves-reserve;
        double kits=c.Guns-gaps.Weapons*(c.AtWar?1:.65)-(c.AtWar?c.Divisions*61:0);
        double tracks=c.Tanks-gaps.Tanks-(c.AtWar?fuel.Tanks*.055:0);
        double wheels=c.Trucks-gaps.Trucks-(c.AtWar?fuel.Trucks*.074:0);
        int Affordable(string kind)
        {
            var gear=Divisions[kind];
            int possible=Math.Min(batch,(int)(men/Army.Size(kind)));
            possible=Math.Min(possible,(int)(kits/gear.Guns));
            if(gear.Tanks>0)possible=Math.Min(possible,(int)(tracks/gear.Tanks));
            if(gear.Trucks>0)possible=Math.Min(possible,(int)(wheels/gear.Trucks));
            return Math.Max(0,possible);
        }
        double best=0;
        int order=0;string choose="";
        foreach(var role in counts)
        {
            int shortfall=role.Goal-role.Active-role.InTraining;
            if(shortfall<=0)continue;
            int can=Affordable(role.Kind);
            if(can<=0)continue;
            double ratio=(double)role.Goal/Math.Max(1,total);
            // Buy for the next formation, not the entire future army. A
            // shortage of armor does not crowd out all basic infantry.
            double gap=ratio*(existing+batch)-role.Active-role.InTraining;
            if(gap<.49)continue;
            double priority=gap/Math.Sqrt(Math.Max(.09,ratio));
            if(role.Kind=="infantry" && home)priority*=1.24;
            if(role.Kind=="marines" && maritime && !inland && c.AtWar)priority*=1.18;
            if(priority<=best)continue;
            choose=role.Kind;
            order=Math.Min(can,Math.Min(shortfall,Math.Max(1,(int)Math.Round(gap))));
            best=priority;
        }
        if(choose=="" && Affordable("infantry")>0){choose="infantry";order=Affordable(choose);}
        if(choose=="" && home && Affordable("militia")>0){choose="militia";order=Affordable(choose);}
        if(order<=0)return Plan(men<8000?"人力短缺，预留现役补员":"装备短缺，优先补齐现役部队");
        string reason=choose switch
        {
            "armor"=>"补充突破力量，已预留现役坦克与车辆缺额",
            "motor"=>"加强机动预备队，已预留现役车队缺额",
            "marines"=>"舰队具备输送能力，增编登陆部队",
            "militia"=>"步兵装备不足，优先保障本土警备",
            _=>oil<.55?"油料吃紧，优先扩编徒步部队":home?"本土战线需要步兵补足防区":"补足步兵，掩护机动部队与后方据点"
        };
        return Plan(reason,choose,order);
    }
}
