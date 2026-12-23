using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    public double FleetPower(Country c) => c.Ships*(.48+.52*FuelReadiness(c,8))*(c.Has("carrier")?1.19:1)
        *(c.Has("operations")?1.1:1)*(c.Has("radar")?1.08:1)*(c.Has("sonar")?1.08:1)
        *(c.SeaMission switch {"supremacy"=>1.22,"reserve"=>.19,"raid"=>.78,_=>1});
    private double FleetScreen(Country c,Country enemy)
    {
        double allied=Active.Where(t=>t!=c && Allies(c,t) && t.Hostile(enemy.Tag)).Sum(FleetPower);
        return FleetPower(c)+Math.Min(allied*.32,Math.Max(6,c.Ships*.6));
    }
    private void AirAndSea(List<Theatre> fronts)
    {
        if(D%12!=0)return;
        DeployFleets();
        S.SeaBattles.RemoveAll(b=>D-b.Day>90);
        foreach(var c in Active)WarImports(c);
        foreach(var t in fronts)
        {
            var w=t.War;
            var a=C(w.A);var b=C(w.B);
            double x=FleetScreen(a,b),y=FleetScreen(b,a);
            if(x+y>5 && (a.Ships>3 || b.Ships>3))
            {
                int zone=ContestedZone(a,b);
                if(zone>=0)
                {
                    if(a.Ships>3 && b.Ships>3 && Roll()<.23 && a.SeaMission!="reserve" && b.SeaMission!="reserve")
                        SeaBattle(a,b,w,zone,x,y);
                }
            }
            Fly(a,b,t);Fly(b,a,t);
        }
    }

    private void Fly(Country a,Country b,Theatre t)
    {
        if(ReadyPlanes(a)<30 || a.AirMission=="reserve" || FuelReadiness(a,3)<.2)return;
        int target=a.AirTarget;
        if(target==0 || R(target).Control!=b.Tag)
        {
            var edges=t.Edges(a.Tag);
            if(edges.Count!=0)target=edges[Random(edges.Count)].To;
            else if(a.AirMission=="bomb" || ReadyPlanes(a)>1000)target=b.Capital;
            else return;
        }
        if(target==0 || !Lands(a.Tag).Any(i=>R(i).Airfield>0 && Distance(i,target)<(a.Has("bomber")?1650:950)))return;
        double af=GroundAir(a,b,target),bf=GroundAir(b,a,target);
        double aa=R(target).Flak+R(target).Radar*(b.Has("radar")?1.8:1);
        double lostA=Math.Min(ReadyPlanes(a),(Math.Min(af,bf)*Range(.004,.017)+aa*.68)/Math.Sqrt(a.Rivals.Count));
        double lostB=Math.Min(ReadyPlanes(b),Math.Min(af,bf)*Range(.004,.016)/(1+aa*.05));
        AirLoss(a,lostA,false);AirLoss(b,lostB,true);
        if(a.AirMission=="bomb" && af>bf*.62)
        {
            double damage=Limit(af/15000,0,.16)*(a.Has("bomber")?1.4:1)*(b.Has("dispersion")?.6:1)/(1+.22*aa);
            R(target).Damage=Limit(R(target).Damage+damage);
            S.Strikes.Add(new Strike {At=target,Day=D,Side=a.Tag,Target=b.Tag,Kind="bomb",Damage=damage});
            if(damage>.045 && Mark("bomb/"+b.Tag,107))Report("bomb",a.Tag,b.Tag,target,$"设施受损 {R(target).Damage:P0}。");
        }
        else if(lostA+lostB>45 && Mark("air/"+t.War.Id,168))
            Report("air",a.Tag,b.Tag,target,$"两军合计损失 {lostA+lostB:0} 架飞机。");
    }

    public static double AmphibiousRange(Country side)
    {
        double endurance=380+side.Ships*19+Math.Min(900,side.Convoys*3);
        double maximum=side.Doctrine=="制海"?3400:2200;
        if(side.Has("landing"))maximum+=520;
        if(side.Has("carrier"))maximum+=710;
        return Math.Min(endurance,maximum);
    }

}
