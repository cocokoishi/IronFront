using static IronFront.Core.Catalog;
using static IronFront.Core.Oceans;

namespace IronFront.Core;

public sealed class NavalContact
{
    public int At,Day;
    public string A="",B="";
    public double ForceA,ForceB,LossA,LossB;
}

public sealed partial class Simulation
{
    // Fractions of total fleet strength are distributed over reachable waters.
    // The sum per navy, including ships based overseas, never exceeds one.
    private void DeployFleets()
    {
        int n=Waters.Length;
        var ports=new Dictionary<string,double[]>();
        foreach(var c in Active)
        {
            double[] bases=ports[c.Tag]=new double[n];
            if(c.FleetShare.Length!=n)c.FleetShare=new double[n];
            else Array.Clear(c.FleetShare);
            if(c.Ships<.2)continue;
            foreach(int id in Lands(c.Tag))
            {
                int sector=Harbor[id];
                if(sector<0 || R(id).Port<=0)continue;
                var r=R(id);
                double facilities=r.Port*(1-.75*r.Damage);
                if(r.Owner!=c.Tag)facilities*=Limit(.18+(D-r.LastChange)/115.0);
                bases[sector]+=facilities;
            }
        }
        foreach(var c in Active)
        {
            if(c.Ships<.2)continue;
            var bases=ports[c.Tag];
            double maximum=bases.Max();
            if(maximum<=0)continue;
            var routes=Shipping(ClosedLanes(c));
            var reach=new double[n];
            Array.Fill(reach,double.PositiveInfinity);
            for(int p=0;p<n;p++)
            {
                if(bases[p]==0)continue;
                for(int j=0;j<n;j++)reach[j]=Math.Min(reach[j],routes.Cost[p,j]);
            }
            var missions=c.FleetShare;
            double radius=c.SeaMission=="reserve"?0:AmphibiousRange(c)*1.62;
            var target=TargetSea(c);
            double sum=0;
            for(int j=0;j<n;j++)
            {
                if(reach[j]>radius)continue;
                double interest=.15+Math.Sqrt(bases[j]/maximum);
                foreach(var tag in c.Rivals)
                {
                    if(!ports.TryGetValue(tag,out var areas) || areas[j]<=0)continue;
                    double need=Limit(C(tag).Ships/95,.18,1.3);
                    interest+=Math.Min(2.3,Math.Sqrt(areas[j])*.47)*need*(c.SeaMission=="raid"?1.45:1);
                }
                double proximity=1/(1+Math.Pow(reach[j]/Math.Max(300,radius*.57),1.4));
                missions[j]=interest*proximity;
                sum+=missions[j];
            }
            if(sum<=0)continue;
            bool priority=target!=null && missions[target.Id]>0;
            for(int i=0;i<n;i++)missions[i]=missions[i]/sum*(priority?.53:1);
            if(priority)missions[target!.Id]+=.47;
        }
    }

    public double LocalPower(Country c,int at)=>at>=0 && at<c.FleetShare.Length?
        FleetPower(c)*c.FleetShare[at]:0;
    public IEnumerable<Country> AtSea(int at)=>Active.Where(c=>LocalPower(c,at)>.05)
        .OrderByDescending(c=>LocalPower(c,at));

    public int ContestedZone(Country a,Country b)
    {
        double contact=.001;
        int location=-1;
        for(int i=0;i<Math.Min(a.FleetShare.Length,b.FleetShare.Length);i++)
        {
            double overlap=a.FleetShare[i]*b.FleetShare[i];
            if(overlap>contact){contact=overlap;location=i;}
        }
        return location;
    }

    public Result SetNavalTask(Country c,string mission,int harbor,int zone=-1)
    {
        if(mission is not ("raid" or "escort" or "supremacy" or "reserve"))return Result.No("无效的海军任务");
        if(zone>=0)
        {
            if(zone>=Waters.Length || c.Ships<.2)return Result.No("没有可用舰队或海区无效");
            var costs=Shipping(ClosedLanes(c)).Cost;
            if(!Lands(c.Tag).Any(i=>Harbor[i]>=0 && R(i).Port>0 &&
                costs[Harbor[i],zone]<=AmphibiousRange(c)*1.62))
                return Result.No("该海区超出当前港口的支援范围");
        }
        c.SeaMission=mission;c.SeaTarget=harbor;c.Patrol=zone;
        DeployFleets();
        return Result.Yes("海军任务已更新 · "+(TargetSea(c)?.Name??"自动调遣"));
    }

    private void SeaBattle(Country a,Country b,War w,int zone,double x,double y)
    {
        // Sortie rates are bounded by both the local station and reserves
        // arriving from neighboring stations. Losses scale with the forces
        // that can engage, so a fleet action differs from a patrol skirmish.
        double aReady=a.Ships*Limit(.18+2.8*a.FleetShare[zone]);
        double bReady=b.Ships*Limit(.18+2.8*b.FleetShare[zone]);
        double mix=Math.Min(aReady,bReady);
        double weightA=x*(.38+Math.Sqrt(a.FleetShare[zone]));
        double weightB=y*(.38+Math.Sqrt(b.FleetShare[zone]));
        double aa=Math.Min(aReady,weightB/(weightA+weightB)*Range(.35,2.35)*(1+mix*.123));
        double bb=Math.Min(bReady,weightA/(weightA+weightB)*Range(.35,2.35)*(1+mix*.123));
        a.Ships-=aa;b.Ships-=bb;
        a.NavalLosses+=aa;b.NavalLosses+=bb;
        S.SeaBattles.Add(new NavalContact{At=zone,A=a.Tag,B=b.Tag,Day=D,
            ForceA=aReady,ForceB=bReady,LossA=aa,LossB=bb});
        if(aa+bb>1.65 && Mark("battlefleet/"+w.Id,100))
            Report("naval",a.Tag,b.Tag,note:$"交战区域为{MaritimeName(zone)}。{a.Name}损失 {aa:0.0} 舰艇当量，{b.Name}损失 {bb:0.0}。");
    }
}
