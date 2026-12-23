using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    private void Cabinet(Country c)
    {
        if(!AI(c) || D<c.NextPlan)return;
        c.NextPlan=D+21+Random(8);
        if(Lands(c.Tag).Count==0)return;
        PlanPrograms(c);
        bool threatened=c.AtWar || (S.Tension>34 && c.Def.GreatPower) || S.Orders.Any(o=>o.Target==c.Tag);
        int economy=c.AtWar && c.Fatigue<57 ? (c.Def.GreatPower && c.WarDays>135?4:3) :
            threatened || c.Def.Expansionist || c.Tag=="SOV"?2:c.Tag=="USA" && S.Tension<25?0:1;
        if(c.Economy!=economy && c.Power>88 && D-c.LastPolicy>96)
        {
            if(ChangeLaw(c,false,c.Economy+Math.Sign(economy-c.Economy)).Ok)c.LastPolicy=D;
        }
        if(c.Power>=86 && D-c.LastDraft>120 && c.Reserves<Math.Max(c.Population*.003,20000) &&
            (c.AtWar || threatened || c.Def.Expansionist) && c.Conscription<(c.AtWar?4:2))
            ChangeLaw(c,true,c.Conscription+1);
        if(c.Power>118 && c.Stability<46 && (c.Tag!="SPR" || c.AtWar || c.Power>200)){c.Power-=52;c.Stability+=4;}
        if(c.PeaceDays>220 && c.Conscription>=3 && c.Power>100 && !c.Def.Expansionist)
            ChangeLaw(c,true,c.Conscription-1);
        if(c.AtWar)
        {
            double gunNeed=c.Fielded*.035+7000;
            int[] mix= c.Guns<gunNeed*.25?[66,6,17,11]:
                c.Trucks<c.Divisions*20?[35,10,42,13]:
                c.Doctrine=="制海"?[29,12,17,42]:
                c.Doctrine=="机动"?[36,28,18,18]:
                c.Doctrine=="纵深"?[45,20,18,17]:[49,14,20,17];
            AdaptAirOutput(c,mix);
            if(!mix.SequenceEqual(c.Production))Allocate(c,mix);
        }
        else if(c.Aircraft>Math.Max(500,2*AirCapacity(c)) && c.Production[3]>9)
        {
            int[] mix=[..c.Production];
            AdaptAirOutput(c,mix);
            Allocate(c,mix);
        }
        BuildPriorities(c);
        TrainArmy(c,threatened);
        if(c.AtWar && c.Supply<.52 && c.Posture!="hold") c.Posture="hold";
        else if(c.AtWar && c.Posture=="hold" && c.Readiness>.78 && c.Doctrine!="筑垒")
        {
            var deployed=c.Armies.Where(a=>a.Theatre!="").ToList();
            double conditions=deployed.Count>0?deployed.Average(a=>WeatherFactor(c,a.At)):1;
            bool advantage=c.Rivals.Any(tag=>Conflict(c.Tag,tag) is {} w &&
                (w.A==c.Tag?w.EffortA:w.EffortB)>2*(w.A==c.Tag?w.EffortB:w.EffortA));
            // Limited attacks can resume on stocked sectors without waiting
            // for the least accessible formations to recover.
            if(c.Supply>.73 || c.Supply>.57 && conditions>.86 ||
                advantage && c.Supply>.53 && deployed.Any(a=>a.Supply>.65 && a.Org>.57))
                c.Posture=c.Def.Expansionist?"rapid":"balanced";
        }
        if(!c.AtWar && c.Support>72 && c.Def.Expansionist)c.Posture="rapid";
        c.LastAction=c.Building.Count>0 ? $"建设{Buildings[c.Building[0].Kind].Name} · {At(c.Building[0].At)}" : "维持库存";
    }

    private void AdaptAirOutput(Country c,int[] mix)
    {
        double ready=Math.Max(180,ReadyPlanes(c));
        if(c.Aircraft<ready*1.55)return;
        int desired=c.Aircraft>ready*2.2?5:9;
        int excess=Math.Max(0,mix[3]-desired);
        mix[3]-=excess;
        mix[2]+=excess/2;
        mix[c.Has("armor")?1:0]+=excess-excess/2;
        if(c.Aircraft<ready*1.8 || c.Support<38)return;
        foreach(var partner in Active.Where(x=>x!=c && Allies(c,x) && !x.Hostile(c.Tag) && x.AtWar &&
            x.Aircraft<Math.Min(AirCapacity(x),x.Crews)*.68).OrderByDescending(x=>x.VictoryLoss))
        {
            if(S.Agreements.Any(x=>x.Kind=="aid" && x.A==c.Tag && x.Goods=="planes"))break;
            if(Transport(c,partner).Efficiency<.38)continue;
            Lend(c,partner,"planes",Math.Clamp(Output(c)[3]*.2,1,11));break;
        }
    }

    private void BuildPriorities(Country c)
    {
        int parallel=Math.Clamp(1+(int)(CivilCapacity(c)/12),1,10);
        if(c.Building.Count>=parallel)return;
        PlanWarehouse(c,parallel);
        ClearBottlenecks(c,parallel);
        int total=c.Factories+c.Mills;
        // Fixed-cost state programs should not turn tiny economies into great
        // powers. Reinvestment eventually runs out of labor and suitable land.
        int cap=(int)(c.Def.Civil+c.Def.Arms+14+Math.Sqrt(c.Population/1e6)*17);
        while(c.Building.Count<parallel)
        {
            string kind=total>=cap?"rail": c.Supply<.62 && c.AtWar?"rail":
                (Extraction(c,"oil")<c.Consumption*.65 && c.Fuel<1200)?"refinery":
                (!c.AtWar && c.Factories<Math.Max(3,c.Mills*.82) && !c.Def.Expansionist) ||
                (!c.AtWar && D<730 && RollingShare(c,.42))?"civil":"arms";
            if(c.Doctrine=="筑垒" && !c.AtWar && RollingShare(c,.27))kind="fort";
            if(c.AtWar && kind=="arms" && c.Aircraft>AirCapacity(c)*1.5 && c.Crews>=AirCapacity(c)*.9 &&
                RollingShare(c,.24))kind="airfield";
            var place=Lands(c.Tag).Where(i=>Map[i].Tag==c.Tag || R(i).Owner==c.Tag)
                .Where(i=>Level(R(i),kind)+c.Building.Count(b=>b.At==i && b.Kind==kind)<Buildings[kind].Max)
                .OrderByDescending(i=>Map[i].Value*(1-R(i).Damage)+R(i).Rail*.5-Level(R(i),kind)*1.1+
                    (kind=="fort" && Map[i].Adjacent.Any(j=>R(j).Control!=c.Tag)?12:0) +
                    (kind=="rail" && c.Armies.Any(a=>a.At==i)?9:0))
                .FirstOrDefault();
            if(place==0 || !Construct(c,kind,place).Ok)break;
        }
    }
    private bool RollingShare(Country c,double rate) => ((D+Shift(c.Tag)+c.Building.Count*37)%100)<rate*100;

    private void TrainArmy(Country c,bool threatened)
    {
        int existing=c.Divisions+c.Recruits.Sum(r=>r.Count);
        double armyShare=c.AtWar?.054:c.Def.Expansionist?.032:threatened?.023:.014;
        if(c.Tag=="USA" && !c.AtWar)armyShare*=.38;
        if(c.Def.Doctrine=="制海") armyShare*=.8;
        int target=(int)(armyShare*c.Population/14000);
        target=Math.Min(target,Math.Max(c.Def.Divisions,c.Mills*4+c.Def.Divisions/2));
        int missing=target-existing;
        if(missing<=0 || c.Recruits.Count>=Math.Clamp(1+c.Mills/12,1,6))return;
        string kind=c.Tanks>460+c.Divisions*11 && c.Has("armor") && c.Trucks>620?"armor":
            c.Has("landing") && c.Doctrine=="制海" && !c.Armies.Any(a=>a.Type=="marines") ? "marines":
            c.Has("machine") && c.Trucks>1300+c.Divisions*68?"motor":
            c.Guns<4000 && c.AtWar && c.Reserves>24000 ? "militia":"infantry";
        var div=Divisions[kind];
        int n=Math.Min(Math.Min(missing,(int)(c.Reserves/Army.Size(kind))),Math.Max(1,c.Mills/9));
        if(c.AtWar)n=Math.Min(n,(int)Math.Max(0,(c.Guns-c.Divisions*62)/div.Guns));
        n=Math.Min(n,Math.Min((int)(c.Guns/div.Guns),8));
        if(div.Tanks!=0)n=Math.Min(n,(int)(c.Tanks/div.Tanks));
        if(div.Trucks!=0)n=Math.Min(n,(int)(c.Trucks/div.Trucks));
        if(n>0) Enlist(c,kind,n);
    }
}

