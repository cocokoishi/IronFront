using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    // The orientation belongs to the ground. A change of flag cannot turn a
    // casemate around. New, all-round field works can reinforce either face.
    private readonly record struct Belt(string Face,int Works,string Name);
    private static readonly Belt[] Defences=Map.Select(p=>
    {
        Belt Facing(string frontier,int works,string name)=>
            p.Adjacent.Any(i=>Map[i].Tag==frontier)?new(frontier,works,name):default;
        return p.Tag switch
        {
            "FRA" when p.Hub is 128 or 129 or 130 or 131=>
                Facing("GER",p.Hub==128?9:p.Latitude>48.6?8:6,"马奇诺防线"),
            "CZE"=>Facing("GER",p.Longitude>15.8?5:3,"捷克斯洛伐克边防工事"),
            "BEL" when p.Hub==1032=>Facing("GER",p.Latitude>50.5?3:1,"列日外围阵地"),
            "FIN" when p.Hub==1094=>Facing("SOV",4,"卡累利阿地峡防线"),
            "GRE"=>Facing("BUL",p.Longitude<24.5?3:1,"梅塔克萨斯防线"),
            _=>default
        };
    }).ToArray();

    private static int LegacyWorks(Place p)=>(p.Flags.Contains('f')?4:0)+(p.Capital?1:0);
    public static int InitialFortLevel(int at)=>Math.Max(Defences[at].Works,LegacyWorks(Map[at]));
    public static string FortLine(int at)=>Defences[at].Name??"";

    private void RestoreBelts()
    {
        if(S.PreparedBelts)return;
        // Leave improvements, damage and captured posts in old games intact.
        for(int i=1;i<Map.Length;i++)
        {
            var r=R(i);
            if(Defences[i].Works>0 && r.Owner==Map[i].Tag && r.Control==r.Owner &&
                r.LastChange<0 && r.Damage==0 && r.Fort==LegacyWorks(Map[i]))
                r.Fort=InitialFortLevel(i);
        }
        S.PreparedBelts=true;
    }

    public double FortCover(int from,int target)
    {
        var r=R(target);
        if(r.Fort==0)return 0;
        var belt=Defences[target];
        double level=r.Fort;
        if(from>0 && belt.Works>0 && Map[from].Tag!=belt.Face)
        {
            // Firing ports and pre-registered fire protect the main approach.
            // An attack from the rear still has to fight through the blockhouses.
            level-=Math.Min(belt.Works,r.Fort)*.75;
        }
        return level*(1-r.Damage*.78);
    }

    private double EngagedWorks(Engagement battle)
    {
        if(battle.Fort==0)return 0;
        if(_axes.Count<=1)return FortCover(battle.From,battle.To);
        // A single supporting battalion cannot cancel a fortress. Weight each
        // direction by the formed units actually present at that approach.
        double mass=0,works=0;
        foreach(var x in _assault)
        {
            double strength=x.Army.Divisions*x.Army.Strength*x.Army.Org;
            mass+=strength;
            works+=strength*FortCover(x.Army.At,battle.To);
        }
        return mass>0?works/mass:FortCover(battle.From,battle.To);
    }

    private double BreachCost(int from,int to)
    {
        double cover=FortCover(from,to);
        return cover*(8+2.8*cover);
    }

    // Include the known approach in planning. During battle the cost is
    // applied to each formation individually, including supporting axes.
    private static double BridgeCost(Country c,int from,int target)=>
        Rivers.Crossing(from,target)?.Obstacle(c.Has("engineer"))??1;

    internal double ApproachObstacle(Country attacker,Country defender,int from,int target)=>
        Obstacle(attacker,defender,target,FortCover(from,target))*BridgeCost(attacker,from,target);
}
