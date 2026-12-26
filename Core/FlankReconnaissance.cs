using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // A local staff sketch lasts only for this review. The colour of a
    // district is public. Troop counts require observation of that field,
    // including for a defender fighting on a partner's ground.
    private sealed class FlankSurvey(Simulation sim,Country side,Country foe)
    {
        private readonly Dictionary<int,int> _strength=[];
        private readonly Dictionary<(int,int),int> _closures=[];

        // -1 means unobserved. Neither a vacant crossing nor evidence of
        // a garrison can be inferred from an unseen piece of ground.
        internal int Strength(int at)
        {
            var owner=sim._holder[at];
            if(!side.Hostile(owner.Tag))return 0;
            if(_strength.TryGetValue(at,out int found))return found;
            if(!sim.InSight(side,owner,at))return _strength[at]=-1;
            int count=0;
            foreach(string tag in side.Rivals)
            {
                var force=sim.C(tag);
                if(force!=owner && !sim.SharesDefence(force,owner,side,at))continue;
                foreach(var u in force.Armies)
                    if(u.At==at && !u.Afloat && u.Retreat==null)count+=u.Divisions;
            }
            return _strength[at]=count;
        }

        // Temporarily remove one or two crossings from the staff map.
        // Only value a closure if the observed force is on the short side
        // and the opposite bank still leads into the enemy hinterland.
        // A harbour, a friendly foreign frontier, or a large component
        // means we cannot count on isolation. No enemy supply tree is read.
        internal int Sealed(int one,int two=0)
        {
            if(one==two)return 0;
            var key=one<two?(one,two):(two,one);
            if(_closures.TryGetValue(key,out int found))return found;
            bool Visible(int i)=>i!=one && i!=two && sim._holder[i]==foe && Strength(i)>0;
            if(!Map[one].Adjacent.Any(Visible) && (two==0 || !Map[two].Adjacent.Any(Visible)))
                return _closures[key]=0;
            int trapped=0;
            bool outside=false;
            var enclosed=new HashSet<int>();
            var search=new List<int>(16);
            void Explore(int root)
            {
                if(root==one || root==two || sim._holder[root]!=foe || enclosed.Contains(root))return;
                search.Clear();search.Add(root);
                int seen=0;
                for(int j=0;j<search.Count;j++)
                {
                    int at=search[j];
                    if(Map[at].Port || at==foe.Capital){outside=true;return;}
                    seen+=Math.Max(0,Strength(at));
                    foreach(int next in Map[at].Adjacent)
                    {
                        var owner=sim._holder[next];
                        if(owner==foe)
                        {
                            if(next==one || next==two || search.Contains(next))continue;
                            search.Add(next);
                            if(search.Count>12){outside=true;return;}
                        }
                        else if(owner!=side && (sim.Allies(foe,owner) ||
                            sim.Agreement(foe.Tag,owner.Tag,"access") || sim.HasStation(foe,owner,next)))
                        {outside=true;return;}
                    }
                }
                enclosed.UnionWith(search);
                trapped+=seen;
            }
            foreach(int n in Map[one].Adjacent)Explore(n);
            if(two!=0)foreach(int n in Map[two].Adjacent)Explore(n);
            return _closures[key]=outside?trapped:0;
        }

        internal bool Open(int from,int at)=>sim._holder[at]==foe && Strength(at)==0 &&
            !sim.Pinned(at) && sim.WeatherFactor(side,at)>=.83 && sim.FortCover(from,at)<3 &&
            sim.Ready("rest/"+side.Tag+"/"+at,20);

        // Consider a turn as far as the next observed crossing. It is only
        // a possible continuation. The tip must still occupy the first
        // field, remain supplied and report a clear road on the next review.
        internal double Beyond(Army point,int first,int goal)
        {
            double best=0,origin=Distance(point.At,goal);
            foreach(int next in Map[first].Adjacent)
            {
                if(!Open(first,next))continue;
                double gain=origin-Distance(next,goal);
                int cut=Sealed(first,next);
                if(cut==0 && gain<22)continue;
                int flanks=0;
                foreach(int j in Map[next].Adjacent)
                    if(j!=first && Strength(j)!=0)flanks++;
                if(flanks>2 || sim.LegHours(side,point,first,next)>96)continue;
                double value=Math.Min(6,Math.Max(0,gain)*.047)+Math.Min(9,cut*3)-flanks;
                best=Math.Max(best,value);
            }
            return best;
        }
    }

    private readonly record struct GapOrder(Army Lead,int To,double Score,bool LeaveGuard,bool Independent);

    // Two columns with different roads to the rear may converge behind
    // one observed position. Test both orders before committing either.
    private static (GapOrder First,GapOrder Second)? Pincer(FlankSurvey sketch,List<GapOrder> openings)
    {
        (GapOrder,GapOrder)? best=null;
        double value=0;
        for(int i=0;i<openings.Count;i++)
        for(int j=i+1;j<openings.Count;j++)
        {
            var left=openings[i];var right=openings[j];
            if(left.Lead.At==right.Lead.At || left.To==right.To ||
                !Map[left.To].Adjacent.Any(n=>Map[n].Adjacent.Contains(right.To) && sketch.Strength(n)>0))continue;
            int closed=sketch.Sealed(left.To,right.To);
            if(closed<=sketch.Sealed(left.To)+sketch.Sealed(right.To) ||
                closed>2*(left.Lead.Divisions+right.Lead.Divisions))continue;
            double score=Math.Min(closed,8)*6+left.Score+right.Score;
            if(score>value){value=score;best=(left,right);}
        }
        return best;
    }
}
