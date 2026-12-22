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
        foreach(var c in Active)
        {
            c.Blockade=0;
            if(!c.AtWar)c.SeaAccess=1;
        }
        foreach(var t in fronts)
        {
            var w=t.War;
            var a=C(w.A);var b=C(w.B);
            double x=FleetScreen(a,b),y=FleetScreen(b,a);
            if(x+y>5 && (a.Ships>3 || b.Ships>3))
            {
                Block(w,a,b,x,y); Block(w,b,a,y,x);
                if(a.Ships>3 && b.Ships>3 && Roll()<.23 && a.SeaMission!="reserve" && b.SeaMission!="reserve")
                {
                    double aa=Math.Min(a.Ships,y/(x+y)*Range(.31,2.45));
                    double bb=Math.Min(b.Ships,x/(x+y)*Range(.31,2.45));
                    a.Ships-=aa;b.Ships-=bb;a.NavalLosses+=aa;b.NavalLosses+=bb;
                    if(aa+bb>1.65 && Mark("battlefleet/"+w.Id,240))
                        Report("naval",a.Tag,b.Tag,note:$"{a.Name}损失 {aa:0.0} 舰艇当量，{b.Name}损失 {bb:0.0}。");
                }
            }
            Fly(a,b,t);Fly(b,a,t);
        }
        foreach(var c in Active.Where(c=>c.AtWar)) c.SeaAccess=Limit(1-c.Blockade,.05,1);
    }

    private void Block(War w,Country source,Country target,double strength,double defense)
    {
        if(strength<10 || source.SeaMission=="reserve" || target.Convoys<.1)return;
        double ratio=strength/(strength+defense+18);
        double escort=(target.Has("escorts")?.71:1)*(target.SeaMission=="escort"?.7:1);
        double raids=(source.SeaMission=="raid"?1.58:.65)*(source.Has("submarine")?1.3:1);
        double exposure=(target.Yards>0 || target.Def.GreatPower)?1:.25;
        double sinking=ratio*ratio*raids*escort*exposure*Range(.12,1.75)*Math.Min(3,source.Ships/48);
        target.Convoys=Math.Max(0,target.Convoys-sinking);
        target.Blockade=Limit(target.Blockade+ratio*ratio*raids*escort*.75*exposure,0,.95);
        if(sinking>=1.05 && Mark("raid/"+target.Tag,120))
            Report("raid",source.Tag,target.Tag,note:$"本期约 {sinking:0} 艘运输船损失，剩余运力 {target.Convoys:0}。");
    }
    private void Fly(Country a,Country b,Theatre t)
    {
        if(a.Aircraft<30 || a.AirMission=="reserve" || FuelReadiness(a,3)<.2)return;
        int target=a.AirTarget;
        if(target==0 || R(target).Control!=b.Tag)
        {
            var edges=t.Edges(a.Tag);
            if(edges.Count!=0)target=edges[Random(edges.Count)].To;
            else if(a.AirMission=="bomb" || a.Aircraft>1000)target=b.Capital;
            else return;
        }
        if(target==0 || !Lands(a.Tag).Any(i=>R(i).Airfield>0 && Distance(i,target)<(a.Has("bomber")?1650:950)))return;
        double af=GroundAir(a,b,target),bf=GroundAir(b,a,target);
        double aa=R(target).Flak+R(target).Radar*(b.Has("radar")?1.8:1);
        double lostA=Math.Min(a.Aircraft,(Math.Min(af,bf)*Range(.004,.017)+aa*.68)/Math.Sqrt(a.Rivals.Count));
        double lostB=Math.Min(b.Aircraft,Math.Min(af,bf)*Range(.004,.016)/(1+aa*.05));
        a.Aircraft-=lostA;b.Aircraft-=lostB;a.AirLosses+=lostA;b.AirLosses+=lostB;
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

    private void NavalFront(War w,Country a,Country b)
    {
        if(S.Battles.Any(e=>e.War==w.Id))return;
        foreach(var side in new[]{a,b})
        {
            var enemy=side==a?b:a;
            var manual=side.Armies.Find(u=>u.Order=="land" && u.Theatre==enemy.Tag && u.ReadyDay<=D);
            bool allowed=AI(side) || side.Decisions.Contains("delegate");
            if(manual==null && (!allowed || side.SeaMission=="reserve" || side.Ships<9 || side.Convoys<12 || side.Fuel<50)) continue;
            double ours=FleetScreen(side,enemy);
            double theirs=FleetScreen(enemy,side);
            double hostileFleet=side.Rivals.Max(t=>FleetPower(C(t)));
            if(manual==null && (ours<theirs*.97 || side.Divisions<5 || ours<hostileFleet*.56))continue;
            if(manual==null && side.Aim!="" && Contact(side,C(side.Aim)) && side.Doctrine!="制海")continue;
            if(side.Armies.All(u=>u.Theatre!=enemy.Tag) && manual==null)continue;
            // Transoceanic operations need a reserve of shipping. A cabinet
            // facing active invasion usually keeps this reserve at home.
            if(manual==null && (side.VictoryLoss>.12 || side.Divisions<15 && enemy.Def.GreatPower))continue;
            bool serious=enemy.Def.GreatPower;
            double logistics=(.36+Math.Min(1.06,side.Convoys/290))*side.SeaAccess*(side.Has("landing")?1.3:.56);
            double air=side.Aircraft/Math.Max(1,enemy.Aircraft+500);
            double build=Pulse*logistics*Limit(.66+air*.24,.5,1.15);
            if(side.Decisions.Contains("delegate") && side.Tag==S.Player) build*=1.15;
            if(side.SeaTarget>0 && R(side.SeaTarget).Control==enemy.Tag)build*=1.2;
            double threshold=serious?1820:118;
            // Against a developed coast, independent landings require a clear
            // advantage in air cover or partners ready to cover the beaches.
            if(serious && manual==null)
            {
                bool coalition=Active.Any(t=>t!=side && Allies(side,t) && t.Hostile(enemy.Tag) &&
                    t.Ships>40 && t.Convoys>85 && t.Aircraft>1200);
                if(!coalition && air<1.25 && enemy.VictoryLoss<.23) build*=.35;
                if(side.Fatigue>40 || side.Convoys<90)build*=.5;
                if(enemy.Ships<side.Ships*.15 && enemy.SeaAccess<.46)threshold*=.74;
            }
            if(!serious && side.Doctrine=="制海")threshold*=.65;
            if(serious && enemy.Rivals.Count<=1)threshold*=1.3;
            if(manual==null)
            {
                if(!side.Has("landing") && serious && air<1.7)continue;
                if(side.Def.GreatPower && side.AtWar && side.Rivals.Count>2 && !serious)threshold*=1.7;
                w.Siege=Math.Min(threshold*1.12,w.Siege+build);
                if(w.Siege<threshold)continue;
            }
            int port=manual?.At??0;int target=manual?.Objective??0;
            if(manual==null)
            {
                var ports=Lands(side.Tag).Where(i=>Map[i].Port && R(i).Port>0).ToArray();
                if(ports.Length==0)continue;
                double best=double.NegativeInfinity;
                foreach(int dest in Lands(enemy.Tag))
                {
                    var p=Map[dest];
                    if(!p.Port || !Ready("rest/"+side.Tag+"/"+dest,150))continue;
                    int src=ports.MinByOrDefault(i=>Distance(i,dest)+Distance(i,side.Capital)*.12);
                    double range=Distance(src,dest);
                    double projection=AmphibiousRange(side);
                    if(range>projection || (range>4500 && side.Convoys<90))continue;
                    double score=9*Math.Exp(-range/1300)+p.Value*.28-R(dest).Fort*1.25;
                    if(R(dest).Owner!=enemy.Tag && R(dest).Owner!="" && Allies(side,C(R(dest).Owner)))score+=5;
                    if(IsOverseas(enemy,dest))score-=4;
                    if(side.SeaTarget==dest)score+=20;
                    if(p.Tag==side.Tag)score+=6;
                    if(score>best){target=dest;port=src;best=score;}
                }
            }
            if(target==0 || port==0 || R(target).Control!=enemy.Tag)continue;
            var unit=manual??side.Armies.Where(u=>u.Order=="auto" && u.Theatre==enemy.Tag && u.Org>.41)
                .MaxBy(u=>UnitWeight(u)*(u.Type=="marines"?2:1));
            if(unit==null || S.Battles.Any(e=>e.Lead==unit.Id || e.To==target))continue;
            if(manual==null && unit.At!=port)
            {
                if(unit.Route.Count==0 && unit.To==0)unit.Route=Route(side,unit.At,port);
                if(unit.Route.Count>0 || unit.To!=0 || Distance(unit.At,port)>450)continue;
            }
            if(manual==null && Weather(target) is "严寒" or "季风")continue;
            side.Convoys=Math.Max(0,side.Convoys-1);
            Begin(w,side,enemy,port,target,unit,true);
            return;
        }
    }
}

