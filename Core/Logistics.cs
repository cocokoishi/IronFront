using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    public string Weather(int i)
    {
        var p=Map[i];
        int sector=(p.X/135)*43+(p.Y/120)*19;
        int wet=(int)(((long)(D/10+sector)*48271L+S.Seed*13L)%101+101)%101;
        return Conditions(p,Date.Month,wet);
    }
    // The seasonal study uses this same climate, sampling each possible
    // moisture band rather than peeking at future weather rolls.
    private static string Conditions(Place p,int calendar,int wet)
    {
        double lat=Math.Abs(p.Latitude);
        int month=p.Latitude>=0?calendar:(calendar+5)%12+1;
        double inland=Limit((p.Longitude-5)/27);
        if(p.Longitude>105)inland=.6;
        if(p.Longitude<-65)inland=.7;
        if(lat>48-inland*7 && month is 12 or 1 or 2 && (lat>54 || wet<44+inland*55))return "严寒";
        if(lat>45 && (month is 3 or 4 or 10 or 11) && wet<25+inland*55)return "泥泞";
        if(lat>13 && lat<33 && p.Longitude>65 && month is >=6 and <=9 && wet<72)return "季风";
        if(p.Terrain=="沙漠" && month is >=5 and <=9)return "酷热";
        return wet<17?"阴雨":"晴朗";
    }
    public double WeatherFactor(Country c,int i)=>WeatherFactor(c,i,Weather(i));
    private static double WeatherFactor(Country c,int i,string weather)
    {
        double penalty=weather switch {"严寒"=>.48,"泥泞"=>.4,"季风"=>.34,"酷热"=>.25,"阴雨"=>.09,_=>0};
        if(weather=="严寒" && c.Has("winter"))penalty*=.5;
        if(Map[i].Tag==c.Tag)penalty*=.48;
        if(c.Doctrine=="游击")penalty*=.75;
        return 1-penalty;
    }

    public double SupplyReach(Country c)
    {
        double motor=Limit((c.Trucks+MotorFleet(c))/(Math.Max(1,c.Divisions)*70));
        return (565+340*motor+Math.Min(230,c.TotalFactories*1.6))*
            (1+(c.Has("logistics")?.14:0)+(c.Has("motorpool")?.16:0)+(c.Has("operations")?.06:0));
    }

    private readonly Dictionary<string,double[]> _networks=[];
    private readonly double[][] _distanceTables=new double[Nations.Count][];
    // Dijkstra with distance bands. The cheapest possible link is
    // 28 km × (1.24 − .067 × 10) = 15.96 km. No relaxation within a
    // 15 km band can reach another point in that band. Keep the full
    // floating-point costs and remove obsolete entries on extraction.
    private sealed class DistanceBands
    {
        private const double Span=15;
        private int[] _heads=new int[256],_nodes=new int[256],_links=new int[256];
        private int _size,_current,_last,_generation;
        private readonly uint[] _done=new uint[Map.Length];
        public double SettledThrough=>(_current+1)*Span;
        public void Clear(double[]? costs=null)
        {
            // Every finite distance has been enqueued. The append-only
            // node array still includes entries popped in earlier searches
            // and tentative destinations beyond the last settled band.
            // Small countries never need a 22,000-cell clear every day.
            if(costs!=null)
            {
                if(_generation==0 || _size>=costs.Length/4)Array.Fill(costs,double.PositiveInfinity);
                else for(int i=1;i<=_size;i++)costs[_nodes[i]]=double.PositiveInfinity;
            }
            if(_current<=_last)Array.Clear(_heads,_current,_last-_current+1);
            _size=_current=_last=0;
            if(++_generation==int.MaxValue){Array.Clear(_done);_generation=1;}
        }
        public void Enqueue(int tile,double cost)
        {
            int k=(int)(cost/Span);
            if(k>=_heads.Length)Array.Resize(ref _heads,Math.Max(k+1,_heads.Length*2));
            if(++_size==_nodes.Length)
            {
                Array.Resize(ref _nodes,_nodes.Length*2);Array.Resize(ref _links,_links.Length*2);
            }
            _nodes[_size]=tile;_links[_size]=_heads[k];_heads[k]=_size;
            if(k>_last)_last=k;
            if(k<_current)_current=k;
        }
        public bool TryDequeue(double[] costs,out int id,out double price)
        {
            while(_current<=_last)
            {
                int top=_heads[_current];
                if(top==0){_current++;continue;}
                _heads[_current]=_links[top];
                id=_nodes[top];price=costs[id];
                if((int)(price/Span)!=_current || _done[id]==(uint)_generation)continue;
                // Multiple routes in the same band can all have scheduled
                // this vertex. Its final cost is already known at extraction.
                _done[id]=(uint)_generation;return true;
            }
            id=0;price=0;return false;
        }
    }
    private readonly DistanceBands _railQueue=new();
    private struct Factors
    {
        public int Stamp;
        public double Damage,Track,Transition,Occupation;
    }
    private readonly Factors[] _factors=new Factors[Map.Length];
    private int _networkSerial;

    public int DepotDelay(Country c,int id)
    {
        bool convert=NeedsConversion(id,c);
        int work=convert?(c.Has("gauge")?59:106):33;
        if(R(id).Depot>0)work=(work*3+3)/4;
        int repairs=(int)Math.Ceiling(R(id).Damage*(c.Has("repair")?56:88));
        return Math.Max(0,work+repairs-(D-R(id).LastChange));
    }

    // A repaired rail junction can receive bulk shipments straight from
    // the home network. The last mile still runs over local roads. A broken
    // line or an isolated depot provides no shortcut.
    public double DepotKm(Country c,int id)
    {
        var r=R(id);
        if(r.Control!=c.Tag || r.Rail<3 || r.Damage>.48 ||
            r.Depot==0 && (Map[id].Tag==c.Tag || Map[id].Value<4) ||
            DepotDelay(c,id)>0)return double.PositiveInfinity;
        if(!Connected(c.Capital,id))
        {
            if(r.Depot==0)return double.PositiveInfinity;
            var km=Network(c);
            return ActiveRelay(_routesByNation[c.Index]!,id)?km[id]:double.PositiveInfinity;
        }
        return YardConnection(c,id)?YardDistance(c,id,r.Rail,r.Depot>0):double.PositiveInfinity;
    }
    private double YardDistance(Country c,int id,int level,bool depot)
    {
        var r=R(id);
        double trunk=Distance(c.Capital,id);
        double traction=(.38-.006*Math.Max(0,level-5))+Math.Max(0,5-level)*.033;
        double conversion=NeedsConversion(id,c)?c.Has("gauge")?42:115:0;
        double unloading=128+conversion+r.Damage*380+r.Resistance*5;
        double price=unloading+trunk*traction;
        return depot?price*.72:price;
    }

    public sealed record Railhead(int At,string Location,int Rail,bool Linked,bool DifferentGauge,int Wait,double? Cost,string Status);
    public Railhead? Junction(Country c,int id)
    {
        if(R(id).Control!=c.Tag || c.Capital==id ||
            R(id).Depot==0 && (Map[id].Tag==c.Tag || Map[id].Value<4))return null;
        var region=R(id);
        double km=DepotKm(c,id);
        bool abroad=!Connected(c.Capital,id);
        bool link=abroad?double.IsFinite(km):YardConnection(c,id);
        bool broad=NeedsConversion(id,c);
        int days=DepotDelay(c,id);
        string status=region.Rail<3?"铁路需达 3 级":region.Damage>.48?"设施待修":
            days>0?(broad?"改轨":"整修")+$" · 约 {days} 天":!link?"干线中断":
            abroad?$"港口铁路接力 · {km:0} km":$"转运中 · {km:0} km";
        return new(id,At(id),region.Rail,link,broad,days,double.IsFinite(km)?Math.Round(km):null,status);
    }

    private double SupplyCost(Country c,Link link,int serial,bool gauge)
    {
        int j=link.To;
        ref var f=ref _factors[j];
        if(f.Stamp!=serial)
        {
            var r=R(j);
            double surcharge=1;
            bool domestic=_holder[j]==c;
            int age=D-r.LastChange;
            if(domestic && r.Owner!=c.Tag)
            {
                surcharge+=Math.Max(0,1-age/180.0)*(gauge?.18:.37);
                if(NeedsConversion(j,c))
                {
                    double convert=Limit(1-age/(gauge?175.0:360.0));
                    surcharge*=1+.07+convert*(gauge?.11:.29);
                }
            }
            if(domestic && r.Owner==c.Tag && age<60)
                surcharge*=1+(.23+r.Damage)*Limit(1-age/60.0);
            f.Damage=1+r.Damage*.72+r.Resistance*.003;
            f.Track=1.24-.067*r.Rail;
            f.Transition=surcharge;f.Occupation=domestic?1:1.17;f.Stamp=serial;
        }
        return link.Base*f.Damage*f.Track*f.Transition*f.Occupation;
    }

    private readonly int[] _deliveryGoals=new int[Map.Length];
    private int _goalSet;
    // until = 0 for all destinations, -1 for the current daily manifests,
    // or a particular additional destination. A small army usually needs
    // only the first few bands of its allies' continent-wide rail graph.
    private double[] Network(Country c,int until=0)
    {
        if(_networks.TryGetValue(c.Tag,out var known))
        {
            var prior=_routesByNation[c.Index]!;
            if(!prior.Complete && (until==0 || prior.Dirty || until>0 && known[until]>=prior.Settled))
                ExpandNetwork(c,prior,known,until,++_networkSerial);
            return known;
        }
        var km=_distanceTables[c.Index]??=new double[Map.Length];
        var routes=_routesByNation[c.Index]??=new SupplyTree();
        routes.Dirty=true;routes.Depots.Clear();routes.Cycles.Clear();
        routes.Overseas.Clear();routes.Feeders.Clear();
        routes.Complete=false;routes.Settled=0;
        var q=routes.Queue;q.Clear(km);
        int serial=++_networkSerial;
        bool gauge=c.Has("gauge");
        bool repairsKnown=c.Has("repair");
        CompileAccess(c,routes.Access,routes.Partial,false);
        void Consider(int id,double score,double cycles=0)
        {
            if(score>=km[id])return;
            km[id]=score;routes.Parent[id]=cycles>0?BySea:(ushort)0;
            if(cycles>0)
            {
                routes.Depots.Remove(id);routes.Cycles[id]=cycles;
            }
            else routes.Depots[id]=score;
            q.Enqueue(id,score);
        }
        int terminal=c.Convoys>=2 && c.SeaAccess>.12?HomeTerminal(c):0;
        void Harbour(int pier)
        {
            double distance=BerthDistance(c,terminal,pier,out var cycles);
            Consider(pier,distance,cycles);
        }
        foreach(int id in _areas[c.Tag])
        {
            var p=Map[id];var r=R(id);
            bool source=p.Tag==c.Tag && (p.Value>=4 || r.Rail>=5) && !IsOverseas(c,id)
                && YardConnection(c,id);
            if(id==c.Capital || source)
            {
                double repairs=id==c.Capital?0:Math.Max(0,88-(D-r.LastChange))*(repairsKnown?7:12);
                Consider(id,r.Damage*180+repairs);
            }
            if(!source && id!=c.Capital && (p.Value>=4 || r.Depot>0) && r.Rail>=3)
            {
                if(Connected(c.Capital,id))Consider(id,DepotKm(c,id));
                else if(r.Depot>0 && r.Damage<=.48 && DepotDelay(c,id)==0)routes.Overseas.Add(id);
            }
            if(!source && id!=c.Capital && p.Port && r.Port>0 && terminal!=0 && !Connected(id,c.Capital))
                Harbour(id);
        }
        if(terminal!=0)
            foreach(int pier in PartnerHarbours(c))Harbour(pier);
        ConnectOverseasYards(c,routes,km,serial,gauge);
        _networks[c.Tag]=km;
        ExpandNetwork(c,routes,km,until,serial);
        return km;
    }

    private void ExpandNetwork(Country c,SupplyTree routes,double[] km,int until,int serial)
    {
        var q=routes.Queue;
        int mark=++_goalSet,needed=0;
        if(until!=0)
        {
            foreach(var unit in c.Armies)
            {
                int at=unit.At;
                if(unit.Afloat || unit.Retreat!=null || km[at]<routes.Settled || _deliveryGoals[at]==mark)continue;
                _deliveryGoals[at]=mark;needed++;
            }
            if(until>0 && km[until]>=routes.Settled && _deliveryGoals[until]!=mark)
            {
                _deliveryGoals[until]=mark;needed++;
            }
            if(needed==0)return;
        }
        bool gauge=c.Has("gauge");
        bool feeders=routes.Feeders.Count>0;
        while(q.TryDequeue(km,out int id,out double price))
        {
            foreach(var link in Roads[id])
            {
                int j=link.To;
                if(km[j]<=price+(feeders || link.Trunk?15:link.Base*.56) || !MayPass(c,j,routes.Access,routes.Partial))continue;
                // All incoming arcs share the same rail, damage and gauge
                // adjustment. Build it once on first visit in this search.
                double arc=SupplyCost(c,link,serial,gauge);
                if(feeders && routes.Feeders.GetValueOrDefault(j)==id)arc=RailFreight(arc,R(j).Rail);
                else if(link.Trunk)arc=RailArc(c,id,link,arc);
                double total=price+arc;
                if(total>=km[j])continue;
                km[j]=total;routes.Parent[j]=(ushort)id;q.Enqueue(j,total);
            }
            if(until!=0 && _deliveryGoals[id]==mark && --needed==0)
            {
                // All costs inside this band are final. Keep the exact
                // pending queue so an inspection farther afield can resume.
                routes.Settled=q.SettledThrough;
                return;
            }
        }
        routes.Complete=true;routes.Settled=double.PositiveInfinity;
    }

    private static bool NeedsConversion(int id,Country c)
    {
        static bool Broad(string tag) => tag is "SOV" or "FIN" or "EST" or "LIT" or "LAT" or "SPR" or "POR";
        return Broad(Map[id].Tag)!=Broad(c.Tag);
    }

    // Transport limits for a bridgehead with no land link to the national
    // command area. Only connected ports can supply newly arrived formations.
    private double BeachCapacity(Country c,List<Edge> edges)
    {
        if(edges.Count==0 || edges.Any(e=>Connected(c.Capital,e.From) ||
            R(e.From).Control!=c.Tag || Map[e.From].Tag==c.Tag))return double.PositiveInfinity;
        double ports=0;
        foreach(int i in Harbors(c))
        {
            var r=R(i);
            if(r.Port<=0 || !edges.Any(e=>Connected(e.From,i)))continue;
            var repair=Limit((D-r.LastChange+8)/120.0);
            ports+=r.Port*(.86+4.6*repair)*(1-.72*r.Damage);
        }
        double lift=Math.Min(ports,Math.Max(1,c.Convoys*.54));
        return 1.2+lift*c.SeaAccess*(c.Has("landing")?1.3:1)*(c.Has("logistics")?1.14:1);
    }

    private bool BlockadedCapital(Country c)
    {
        int seat=c.Capital;
        if(!c.AtWar || seat<=0 || Controller(seat)!=c)return false;
        int linked=0;bool blocked=false;
        foreach(int i in Lands(c.Tag))
        {
            if(!Connected(seat,i))continue;
            if(++linked>5 || Distance(i,seat)>145)return false;
            if(R(i).Port>0 && c.Convoys>=3 && c.SeaAccess>.18 && Map[i].Port)return false;
            foreach(int n in Map[i].Adjacent)
            {
                var outside=Controller(n);
                if(outside==c)continue;
                if(c.Hostile(outside.Tag))blocked=true;
                else if(Allies(c,outside) || Agreement(c.Tag,outside.Tag,"access"))return false;
            }
        }
        return blocked;
    }
    private void SiegeDay(Country c)
    {
        if(!c.AtWar && c.Besieged==0)return;
        if(!BlockadedCapital(c))
        {
            if(c.Besieged==c.Capital && c.IsolationDay>=0 && D-c.IsolationDay>=7 && c.Active &&
                c.AtWar && Controller(c.Capital)==c && (c.Def.GreatPower || Map[c.Capital].Value>=8) &&
                SupplyAt(c,c.Capital)>.22 && Mark("relieved/"+c.Tag+"/"+c.Capital,120))
                Report("breakout",c.Tag,at:c.Capital,note:$"指挥中心曾连续 {D-c.IsolationDay} 天与外界隔绝。");
            c.Besieged=0;c.IsolationDay=-1;return;
        }
        if(c.Besieged==c.Capital)return;
        c.Besieged=c.Capital;c.IsolationDay=D;
        if(Mark("ring/"+c.Tag,120))
        {
            bool major=c.Def.GreatPower || Map[c.Capital].Value>=8;
            Report(major?"isolated":"supply",c.Tag,at:c.Capital,
                note:major?"外部运输线已被切断，驻军目前依靠当地储备维持补给。":
                    $"{At(c.Capital)}周边已无可用的外部运输通道，驻军的补给取决于本地储备。",severity:major?3:2);
        }
    }
    public bool Besieged(Country c,int id)=>c.Besieged!=0 && c.IsolationDay>=0 && Connected(id,c.Besieged);
    public double LocalStores(Country c,int id)
    {
        if(!Besieged(c,id))return 1;
        double limit=18+R(c.Besieged).Fort*4+R(c.Besieged).Rail*2;
        return Limit(1-(D-c.IsolationDay)/limit,.135,1);
    }
    public double SupplyAt(Country c,int i)
    {
        if(!Friendly(c,i))return 0;
        var network=Network(c,i);
        double km=network[i];
        if(!double.IsFinite(km))return .12;
        var tree=LoadLines(c,network);
        if(tree.Detours.TryGetValue(i,out var alternate))km=alternate.Km;
        return DeliveredFraction(c,i,km,AvailableFraction(c,i,tree));
    }
    private double DeliveredFraction(Country c,int i,double km,double share)
    {
        var r=R(i);
        double local=.8+r.Rail*.036-r.Damage*.28-r.Resistance*.001;
        double route=1/(1+Math.Pow(km/SupplyReach(c),2.08)*.77);
        double stock=c.Guns<Math.Max(40,c.Divisions*18)?.83:1;
        double fuel=FuelReadiness(c,12);
        return Limit(LocalStores(c,i)*share*local*route*stock*(1-.34*c.MaritimeStress)*(.76+.24*fuel)*(.61+.39*WeatherFactor(c,i)),.12,1);
    }
    public double UnitSupply(Country c,Army unit)=>FormationDelivery(unit,SupplyAt(c,unit.At));
    private static double FormationDelivery(Army unit,double ratio)
    {
        if(unit.Design==null || ratio<=.12)return ratio;
        return Limit(ratio/(ratio+(1-ratio)*unit.Demand),.12,1);
    }
    // Connectivity queries do not need freight quantities. A domestic
    // path to the capital is always a valid (possibly very slow) route.
    private bool CanSupply(Country c,int i)=>i>0 && (_holder[i]==c && Connected(c.Capital,i) ||
        Friendly(c,i) && double.IsFinite(Network(c,i)[i]));

    public double TransitKm(Country c,int i)
    {
        if(!Friendly(c,i))return double.PositiveInfinity;
        var km=Network(c,i);
        if(double.IsFinite(km[i]) && LoadLines(c,km).Detours.TryGetValue(i,out var alt))return alt.Km;
        return km[i];
    }

    public static double StorageLimit(Country c,Army u)
    {
        double pack=u.Type switch {"armor"=>4,"motor"=>5,"marines"=>6,"militia"=>4,_=>5};
        if(u.Design?.Includes(DivisionDesign.Supply)==true)pack+=2;
        if(c.Has("logistics"))pack+=1;
        if(c.Has("motorpool"))pack+=1;
        return pack;
    }
    private const double MarchRation=.79, RestRation=.55;
    private double ConsumptionRate(Country c,Army a)=>
        D-a.LastCombat<=1?1:a.To!=0 || a.LastMoved>0 && D-a.LastMoved<=2?MarchRation:c.AtWar?RestRation:.41;

    private static double RationOrder(double need,double space)=>Math.Min(1,need+Limit(space,0,.28));

    // Book today's trains before issuing any cargo, so formation ordering
    // cannot decide which unit uses the last space on the line.
    private void ScheduleDeliveries()
    {
        foreach(var c in S.Countries.Values)
        {
            if(!c.Active)continue;
            foreach(var a in c.Armies)
            {
                a.Request=RationOrder(ConsumptionRate(c,a),StorageLimit(c,a)-a.Stocks);
            }
        }
    }
    private double Issue(Country c,Army a)=>FormationIssue(c,a,SupplyAt(c,a.At));
    private static double FormationIssue(Country c,Army a,double ratio)
    {
        double delivered=FormationDelivery(a,ratio);
        return Commander(c,a)?.Trait=="supply" && delivered>.12?delivered+(1-delivered)*.20:delivered;
    }
    // Full delivery plus a stocked carriage is sufficient for combat even
    // when a resting unit ordered less than one assault ration. Falling back
    // on a carriage is less effective as its external line breaks down.
    private static double ReadyRations(Army a,double delivered)=>ReadyRations(a.Stocks,a.Request,delivered);
    private static double ReadyRations(double stocks,double request,double delivered)
    {
        double fresh=delivered*request;
        return fresh+Math.Min(1-fresh,stocks)*(.89+.11*delivered);
    }
    // Preparations can be inspected repeatedly. Only daily upkeep debits
    // a formation's carriage, never a combat preview or a second opponent.
    public double ReadySupply(Country c,Army a)=>ReadyRations(a,a.Retreat!=null?0:Issue(c,a));
    private void DrawRations(Country c,Army a)
    {
        bool active=c.AtWar || a.Order!="auto" || a.To!=0 || D-a.LastMoved<4;
        if(active || D%28==Shift(c.Tag)%28)
        {
            a.Issued=Issue(c,a);
            a.Distance=Math.Min(40000,TransitKm(c,a.At));
        }
        double arrived=a.Issued*a.Request;
        a.Stocks=Limit(a.Stocks+arrived-ConsumptionRate(c,a),0,StorageLimit(c,a));
        a.Supply=ReadyRations(a,a.Issued);
    }
    private void SupplyArmies(Country c)
    {
        foreach(var a in c.Armies)
        {
            if(a.Afloat || a.Retreat!=null || !c.AtWar || a.Supply>.5)continue;
            var before=IssuedEquipment(a);
            double lack=.5-a.Supply;
            double wear=lack*(c.Has("repair")?.65:1);
            if(a.Needs.Trucks>0)a.MotorPool=Limit(a.MotorPool-wear*.012);
            if(a.Needs.Tanks>0)a.ArmorFleet=Limit(a.ArmorFleet-wear*.007);
            a.Rifles=Limit(a.Rifles-wear*.002);
            c.Ledger.Wear+=before-IssuedEquipment(a);
            if(a.Supply<.26 && a.Distance>=39999 && a.Strength>.36)
            {
                double casualties=Math.Min(a.Men*.0015,a.Men*(.26-a.Supply)*.008);
                a.Strength=Limit(a.Strength-casualties/(a.Divisions*a.Establishment));
                c.Losses+=casualties;
            }
            if(a.Supply<.29)a.Org=Limit(a.Org-.05,.05,1);
        }
    }
}

