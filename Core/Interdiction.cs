using static IronFront.Core.Catalog;
using static IronFront.Core.Oceans;

namespace IronFront.Core;

public sealed record SeaApproach(int Zone,int Day,string Opponent,double Traffic,double Raiders,
    double Escort,double Blocked,double Lost);

public sealed partial class Simulation
{
    // Weighted access is measured at actual approaches to a country's ports.
    // Empty seas cannot blockade anybody. The disappearance of a target fleet
    // does not make its approaching merchantmen invisible.
    private double EscortAt(Country c,int water,Country enemy)
    {
        double screen=LocalPower(c,water)*(c.SeaMission=="escort"?1.36:1)*(c.Has("escorts")?1.32:1);
        foreach(var t in S.Countries.Values)
        {
            if(t==c || !t.Active || !Allies(c,t) || !t.Hostile(enemy.Tag) || t.SeaMission=="reserve")continue;
            screen+=LocalPower(t,water)*.48;
        }
        return screen;
    }
    private double SeaThreat(Country source,int water)
    {
        if(source.SeaMission=="reserve" || source.FleetShare.Length==0)return 0;
        double effort=source.SeaMission=="raid"?1.37:source.SeaMission=="supremacy"?.91:.66;
        return LocalPower(source,water)*effort*(source.Has("submarine")?1.22:1);
    }

    private void Interdict(Country target)
    {
        target.Approaches.Clear();
        double total=0;
        var mix=_traffic;
        Array.Clear(mix);
        foreach(int id in Harbors(target))
        {
            int zone=Harbor[id];
            if(zone<0 || R(id).Port<=0)continue;
            var r=R(id);
            bool local=Map[id].Tag==target.Tag && !IsOverseas(target,id);
            double amount=(.45+.55*r.Port)*(.8+Map[id].Value*.11)*(local?1:.18);
            mix[zone]+=amount;total+=amount;
        }
        if(total<=0){target.Blockade=0;target.SeaAccess=1;return;}
        double stopped=0;
        for(int i=0;i<mix.Length;i++)
        {
            if(mix[i]<=0)continue;
            double traffic=mix[i]/total;
            double risk=0,peak=0;
            Country? strongest=null;
            foreach(string tag in target.Rivals)
            {
                var enemy=C(tag);
                double action=SeaThreat(enemy,i);
                risk+=action;
                if(action>peak){strongest=enemy;peak=action;}
            }
            double escort=strongest==null?LocalPower(target,i):EscortAt(target,i,strongest);
            // Shore batteries and small craft still impose a cost. The
            // merchant fleet also needs available hulls to maintain its run.
            double guard=4+Math.Min(6,Math.Sqrt(mix[i]));
            double denial=risk<.2?0:Limit(risk/(risk+escort+guard),0,.98);
            double sunk=0;
            if(strongest!=null && denial>.08 && target.Convoys>.01)
            {
                double exposure=target.Yards>0 || target.Def.GreatPower?1:.32;
                double hunt=Math.Min(6,risk*.076)*Math.Pow(denial,1.44)*traffic;
                sunk=Math.Min(target.Convoys,hunt*exposure*Range(.62,1.72));
                target.Convoys-=sunk;
                target.Ledger.Combat+=new EquipmentLot(Convoys:sunk);
                if(sunk>0)S.MerchantLosses.Add(new(D,i,strongest.Tag,target.Tag,sunk));
                if(sunk>1.05 && Mark("raid/"+target.Tag,120))
                    Report("raid",strongest.Tag,target.Tag,amount:MaritimeName(i),zone:i,
                        note:$"本次损失运输船约 {sunk:0} 艘。");
            }
            target.Approaches.Add(new SeaApproach(i,D,strongest?.Tag??"",traffic,risk,escort,denial,sunk));
            stopped+=traffic*denial;
        }
        double carrying=Limit(target.Convoys/Math.Max(6,target.Def.Docks*2.3),.08,1);
        target.Blockade=Limit(stopped,0,.98);
        target.SeaAccess=Limit((1-target.Blockade)*carrying,.03,1);
    }
    private readonly double[] _traffic=new double[Waters.Length];

    // Only prolonged loss of shipping, energy and land alternatives disrupts
    // the home economy. A continental country with an open border can arrange
    // overland imports even when the ports are under fire.
    private bool LandAlternative(Country c)
    {
        foreach(var pair in _seams)
        {
            if(pair.Key.Item1!=c.Index)continue;
            foreach(var e in pair.Value)
            {
                if(!Connected(e.From,c.Capital))continue;
                var other=Controller(e.To);
                if(!c.Hostile(other.Tag) && other.Active && other.Capital>0 && Connected(e.To,other.Capital))
                    return true;
            }
        }
        return false;
    }
    private void WarImports(Country c)
    {
        if(c.AtWar)Interdict(c);
        else {c.Approaches.Clear();c.Blockade=0;c.SeaAccess=1;}
        if(c.MaritimeStress<=0 && (!c.AtWar || c.Blockade<=.4))return;
        double fuel=Limit(c.Fuel/Math.Max(100,48*c.Consumption));
        double isolation=Limit((.67-c.SeaAccess)/.47);
        double exposure=Limit((c.Blockade-.37)/.42);
        double shortage=.55*(1-fuel)+.30*(1-c.FuelFulfilled)+.15*(1-Math.Min(c.SteelSupply,c.RubberSupply));
        double stress=isolation*exposure*shortage;
        if(stress>0 && LandAlternative(c))stress*=.21;
        double before=c.MaritimeStress;
        c.MaritimeStress=Limit(before+stress*.051-(1-stress)*(c.AtWar?.021:.068));
        if(c.MaritimeStress>.1)
        {
            c.Fatigue=Limit(c.Fatigue+.63*c.MaritimeStress,0,100);
            c.Stability=Limit(c.Stability-.55*c.MaritimeStress,1,100);
        }
        if(before<.33 && c.MaritimeStress>=.33 && Mark("sea_short/"+c.Tag,240))
            Report("blockaded",c.Tag,at:c.Capital,note:$"本期海运可达率 {c.SeaAccess:P0}，可用燃料 {c.Fuel:0}。");
        if(before>=.18 && c.MaritimeStress<.18 && Mark("sea_relief/"+c.Tag,240))
            Report("sea_relief",c.Tag,at:c.Capital,note:$"受阻进口对工厂的影响降至 {c.MaritimeStress*.55:P0}。");
    }

    public bool NavalCollapse(Country c)=>c.Active && c.AtWar && c.MaritimeStress>.79 &&
        c.Blockade>.55 && c.Fuel<Math.Max(50,c.Consumption*6) && c.Fatigue>31 &&
        c.Ships<Math.Max(3,c.Def.Fleet*.23) && c.IndustryHealth<.67 && !LandAlternative(c);
}
