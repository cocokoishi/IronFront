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
    private bool FuelStandby(Country c)=>c.SeaMission=="reserve" &&
        S.Timers.ContainsKey("economise-fleet/"+c.Tag);

    private void ReviewPatrolFuel(Country c)
    {
        string key="economise-fleet/"+c.Tag;
        bool moored=FuelStandby(c);
        if(!AI(c) || c==Player || c.Patrol>=0 || c.SeaTarget>0 ||
            !moored && (c.SeaMission=="reserve" || !Ready("fleet-command/"+c.Tag,48)))return;
        // Raiding a landlocked power has no shipping objective. With
        // strained fuel supplies, keep only harbour watches. A new
        // belligerent with a coast or a projected crossing changes this.
        bool needed=!c.AtWar || c.Blockade>.05 || c.MaritimeStress>.05 ||
            c.Rivals.Any(t=>Harbors(C(t)).Count>0) ||
            c.Aim!="" && !Contact(c,C(c.Aim)) && Harbors(C(c.Aim)).Count>0 ||
            c.Armies.Any(u=>u.BeachLift>0 || u.Convoy is { Beach.Length:>0 } || u.Order=="land");
        if(moored && (needed || c.Fuel>c.Consumption*115))
        {
            c.SeaMission="escort";S.Timers.Remove(key);
        }
        else if(!moored && !needed && c.Fuel<c.Consumption*30)
        {
            c.SeaMission="reserve";S.Timers[key]=D;
        }
    }

    // Fractions of total fleet strength are distributed over reachable waters.
    // The sum per navy, including ships based overseas, never exceeds one.
    private void DeployFleets()
    {
        int n=Waters.Length;
        var ports=new Dictionary<string,double[]>();
        var charts=new Dictionary<string,double[]>();
        foreach(var c in Active)
        {
            double[] bases=ports[c.Tag]=new double[n];
            double[] survey=charts[c.Tag]=new double[n];
            if(c.FleetShare.Length!=n)c.FleetShare=new double[n];
            else Array.Clear(c.FleetShare);
            foreach(int id in Harbors(c))
            {
                int sector=Harbor[id];
                if(sector<0)continue;
                survey[sector]+=ChartedPort(id);
                var r=R(id);
                if(r.Port<=0)continue;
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
            ReviewPatrolFuel(c);
            if(AI(c) && c.AtWar && c.Patrol<0 && c.SeaTarget==0 && c.SeaMission!="reserve" &&
                Ready("admiral/"+c.Tag,48))
            {
                S.Timers["admiral/"+c.Tag]=D;
                double enemy=c.Rivals.Sum(tag=>StaffEstimate(c,C(tag)).Fleet.Estimate);
                bool expedition=c.Rivals.Any(tag=>Conflict(c.Tag,tag)?.Crossing(c.Tag).To>0);
                bool sailing=expedition && c.Rivals.Any(tag=>Conflict(c.Tag,tag)?.Crossing(c.Tag).Unit>0);
                bool imports=c.Blockade>.38 || c.SeaAccess<.56 || c.MaritimeStress>.05;
                c.SeaMission=sailing && c.SeaAccess>.25?"supremacy":imports?"escort":
                    expedition || c.Ships>enemy*.68 && c.Ships<enemy*1.65?
                    "supremacy":c.Has("submarine") || c.Ships>enemy*1.65?"raid":"escort";
            }
            double radius=c.SeaMission=="reserve"?0:AmphibiousRange(c)*1.62;
            var target=TargetSea(c);
            double sum=0;
            for(int j=0;j<n;j++)
            {
                if(reach[j]>radius)continue;
                double interest=.15+Math.Sqrt(bases[j]/maximum);
                foreach(var tag in c.Rivals)
                {
                    if(!charts.TryGetValue(tag,out var areas) || areas[j]<=0)continue;
                    var hostile=C(tag);
                    double need=Limit((StaffEstimate(c,hostile).Fleet.Estimate+Math.Min(hostile.Def.Docks*1.5,30))/95,.18,1.3);
                    if(AI(c) && c.SeaMission=="raid")need=Math.Max(.81,need);
                    interest+=Math.Min(2.3,Math.Sqrt(areas[j])*.47)*need*(c.SeaMission=="raid"?1.45:1);
                }
                double proximity=1/(1+Math.Pow(reach[j]/Math.Max(300,radius*.57),1.4));
                missions[j]=interest*proximity;
                sum+=missions[j];
            }
            if(sum<=0)continue;
            if(AI(c) && c.AtWar && c.SeaMission!="reserve" && target==null)
            {
                foreach(var lane in c.Approaches)
                {
                    if(lane.Blocked<.23 || reach[lane.Zone]>radius)continue;
                    double extra=lane.Traffic*lane.Blocked*6;
                    missions[lane.Zone]+=extra;sum+=extra;
                }
            }
            bool priority=target!=null && missions[target.Id]>0;
            double transfer=priority?.47:0;
            int[] cover=[];
            if(S.InvasionAI && AI(c) && c.AtWar && c.SeaMission!="reserve" && target==null &&
                (c.Fuel>=50 && c.Convoys>=12 && c.SeaAccess>=.21 ||
                    c.Armies.Any(u=>u.Convoy is {Beach.Length:>0} || u.BeachLift>0)))
            {
                foreach(var opponent in c.Rivals)
                {
                    if(Conflict(c.Tag,opponent)?.Crossing(c.Tag) is not {From:>0,To:>0} p ||
                        !HostileBase(c,C(opponent),p.From) || R(p.To).Control!=opponent ||
                        R(p.From).Port<=0 || R(p.To).Port<=0)continue;
                    int start=Harbor[p.From];
                    var passage=SeaRoute(c,start,Harbor[p.To]);
                    // A co-belligerent's staging harbour can support this
                    // passage. It does not extend the rest of our patrols.
                    if(passage.Length==0 || passage.Any(z=>reach[z]>radius && routes.Cost[start,z]>radius))continue;
                    transfer=LandingShare(p);cover=passage;
                    break;
                }
            }
            if(cover.Length==0 && target==null && AI(c) && c!=Player && c.SeaMission!="reserve" &&
                c.AtWar && c.Armies.Any(u=>u.Duty=="evacuating"))
            {
                var column=TroopPassages(c).Where(p=>p.Route.Length>0 && p.Route.All(z=>reach[z]<=radius) &&
                    c.Armies.Any(u=>u.Id==p.Id && u.Duty=="evacuating"))
                    .MaxBy(p=>p.Divisions*(.25+p.Danger)*(p.AtSea?2:1));
                if(column!=null)
                {
                    cover=column.Route;
                    transfer=Limit(.11+Math.Sqrt(column.Ships)*.035+column.Danger*.11,.15,.36);
                }
            }
            for(int i=0;i<n;i++)missions[i]=missions[i]/sum*(1-transfer);
            if(cover.Length>0)
            {
                double load=cover.Sum(z=>EscortNeed(c,z));
                foreach(int water in cover)missions[water]+=transfer*EscortNeed(c,water)/load;
            }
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
        S.Timers.Remove("economise-fleet/"+c.Tag);
        S.Timers["fleet-command/"+c.Tag]=D;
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
        a.Ledger.Combat+=new EquipmentLot(Ships:aa);
        b.Ledger.Combat+=new EquipmentLot(Ships:bb);
        a.NavalLosses+=aa;b.NavalLosses+=bb;
        S.SeaBattles.Add(new NavalContact{At=zone,A=a.Tag,B=b.Tag,Day=D,
            ForceA=aReady,ForceB=bReady,LossA=aa,LossB=bb});
        bool major=aa+bb>=7;
        if(aa+bb>1.65 && Mark((major?"fleetaction/":"battlefleet/")+w.Id,100))
        {
            var story=Report(major?"navalbattle":"naval",a.Tag,b.Tag,amount:MaritimeName(zone),zone:zone,
                note:$"{a.Name}损失约 {aa:0.0} 舰艇当量，{b.Name}损失约 {bb:0.0} 舰艇当量。");
            story.Conflict=w.Id;
            story.Evidence=$"海战记录    {Oceans.Waters[zone].Code}    双方投入约 {aReady:0} / {bReady:0} 舰艇当量";
        }
    }
}
