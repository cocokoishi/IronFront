using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // National planning also has to respect the *other end* of a crossing.
    // Each planner counts friendly units already present and units en route,
    // including orders issued earlier today. No empty-port race between AIs.
    private sealed class Reception(Simulation sim,Country side)
    {
        private readonly Dictionary<int,double> _room=[];
        private int _remaining=-1;
        private int _source=-1;

        private int Home()
        {
            if(_remaining>=0)return _remaining;
            int field=0;
            foreach(var a in side.Armies)
                if(sim.Connected(side.Capital,a.Route.LastOrDefault(a.At)))field+=a.Divisions;
            return _remaining=Math.Max(0,field-Math.Max(2,(int)Math.Ceiling(side.Divisions*(side.VictoryLoss>.02?.52:.29))));
        }

        private double Free(Country owner,int coast)
        {
            if(_room.TryGetValue(coast,out double available))return available;
            if(_source<0)_source=sim.HomeTerminal(side);
            double total=0,booked=0;
            if(_source<=0)return _room[coast]=0;
            foreach(int pier in sim.Harbors(owner))
            {
                var quay=sim.R(pier);
                if(quay.Port==0 || !sim.Connected(pier,coast) || sim.Pinned(pier))continue;
                double link=sim.BerthDistance(side,_source,pier);
                if(!double.IsFinite(link))continue;
                double recovery=Limit((sim.D-quay.LastChange+14)/110.0);
                double access=Math.Min(side.SeaAccess,owner.SeaAccess);
                double bulk=quay.Port*(1.6+4.35*recovery)*(.51+.49*access)*
                    (side.Has("landing")?1.16:1)*(1-.73*quay.Damage)*(1-.004*quay.Resistance);
                double distance=1/(1+Math.Pow(link/sim.SupplyReach(side),2.08)*.77);
                total+=bulk*Limit(distance*1.35,.4,1.15);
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
            return _room[coast]=Math.Max(0,Math.Min(side.Convoys*.51*side.SeaAccess,total)-booked);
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
            if(u.Org<.34 || u.Strength<.44 || u.Supply<.36 || !sim.HasLift(side,u,path))return false;
            bool leaves=sim.Connected(u.At,side.Capital);
            if(leaves && u.Divisions>Home())return false;
            int area=sim.Landmass(port);
            double space=Free(sim.Controller(port),area),needed=u.Divisions*u.Demand;
            if(space<needed*.91)return false;
            _room[area]=Math.Max(0,space-needed);
            if(leaves)_remaining-=u.Divisions;
            return true;
        }
    }
}
