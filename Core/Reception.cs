using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // National planning also has to respect the *other end* of a crossing.
    // Each planner counts friendly units already present and units en route,
    // including orders issued earlier today. No empty-port race between AIs.
    private sealed class Reception(Simulation sim,Country side,bool assault=false)
    {
        private readonly Dictionary<int,double> _room=[],_cycle=[];
        private double _freeWork=-1;
        private int _remaining=-1;
        private int _source=-1;

        private int Home()=>_remaining>=0?_remaining:(_remaining=sim.HomeExcess(side,assault));

        // The next wave must share today's pool with field supply and
        // with all previous orders, including ships not yet at the dock.
        private double SpareWork()
        {
            if(_freeWork>=0)return _freeWork;
            double capacity=sim.ConvoyCapacity(side);
            double work=capacity*sim.MilitaryConvoys(side)/Math.Max(1,side.Convoys);
            foreach(var g in side.Armies)
            {
                if(g.Route.Count==0 || !sim.Connected(g.At,side.Capital))continue;
                int last=g.At,port=0;
                foreach(int to in g.Route)
                {
                    if(!Map[last].Adjacent.Contains(to))port=to;
                    last=to;
                }
                if(port==0 || sim.Connected(side.Capital,port))continue;
                sim.BerthDistance(side,_source,port,out double cycles);
                work+=cycles*g.Divisions*g.Demand;
            }
            return _freeWork=Math.Max(0,capacity*.9-work);
        }

        private double Free(Country owner,int coast)
        {
            if(_room.TryGetValue(coast,out double available))return available;
            if(!assault && sim.PauseDelivery(side,coast))return _room[coast]=0;
            if(_source<0)_source=sim.HomeTerminal(side);
            double total=0,booked=0,work=0;
            if(_source<=0)return _room[coast]=0;
            foreach(int pier in sim.Harbors(owner))
            {
                var quay=sim.R(pier);
                if(quay.Port==0 || !sim.Connected(pier,coast) || sim.Pinned(pier))continue;
                double link=sim.BerthDistance(side,_source,pier,out double cycles);
                if(!double.IsFinite(link))continue;
                double recovery=Limit((sim.D-quay.LastChange+14)/110.0);
                double access=Math.Min(side.SeaAccess,owner.SeaAccess);
                double bulk=quay.Port*(1.6+4.35*recovery)*(.51+.49*access)*
                    (side.Has("landing")?1.16:1)*(1-.73*quay.Damage)*(1-.004*quay.Resistance);
                double distance=1/(1+Math.Pow(link/sim.SupplyReach(side),2.08)*.77);
                double availableHere=bulk*Limit(distance*1.35,.4,1.1);
                total+=availableHere;work+=cycles*availableHere;
            }
            if(total<=0)return _room[coast]=0;
            foreach(var nation in sim.S.Countries.Values)
            {
                if(!nation.Active || !sim.Allies(nation,owner) || sim.Connected(nation.Capital,coast))continue;
                foreach(var g in nation.Armies)
                {
                    int end=g.Route.LastOrDefault(g.At);
                    if(sim.Connected(end,coast) || !g.Afloat && sim.Connected(g.At,coast))
                        booked+=g.Divisions*g.Demand;
                }
            }
            _cycle[coast]=work/total;
            return _room[coast]=Math.Max(0,total-booked);
        }

        // Preview without booking. The same calculation is used after
        // the route finder has located the actual disembarkation quay.
        public int Seats(Army u,int port)
        {
            if(u.Org<.34 || u.Strength<.44 || u.Supply<.36 || side.SeaAccess<.22)return 0;
            bool leaves=sim.Connected(u.At,side.Capital);
            int maximum=leaves?Math.Min(u.Divisions,Home()):u.Divisions;
            // A reserved assault column has already been removed from the
            // home tally. Replotting its own route must not charge it twice.
            if(leaves && assault && u.Duty=="landing")maximum=u.Divisions;
            if(maximum<=0)return 0;
            int area=sim.Landmass(port);
            double space=Free(sim.Controller(port),area);
            if(space<=0)return 0;
            space=Math.Min(space,SpareWork()/_cycle[area]);
            return Math.Min(maximum,(int)(space/(u.Demand*.91)));
        }

        public bool Approve(Army u,List<int> path)
        {
            if(path.Count==0)return false;
            int from=u.At,port=0;
            foreach(int to in path)
            {
                if(!Map[from].Adjacent.Contains(to))port=to;
                from=to;
            }
            if(port==0 || sim.Connected(port,side.Capital) || sim.Connected(u.At,port))return true;
            if(!sim.HasLift(side,u,path) || Seats(u,port)<u.Divisions)return false;
            int area=sim.Landmass(port);
            double needed=u.Divisions*u.Demand;
            _room[area]=Math.Max(0,_room[area]-needed);
            _freeWork=Math.Max(0,_freeWork-_cycle[area]*needed);
            if(sim.Connected(u.At,side.Capital))_remaining-=u.Divisions;
            return true;
        }
    }
}
