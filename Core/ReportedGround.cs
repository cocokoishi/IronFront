using static IronFront.Core.Catalog;

namespace IronFront.Core;

// A sighting is a dated report. It never upgrades to live coverage when the
// observer or a friendly formation moves away. Null divisions means no count.
public readonly record struct GroundReport(bool Shared,bool Visible,bool MainRail,
    int? Divisions,PatrolSighting? Sighting);

public sealed partial class Simulation
{
    // Use the same public 1936 survey when initializing the scenario and
    // drawing railway connections in terrain beyond the player's reports.
    public static int SurveyRail(Place p)=>TrunkLines.At(p.Id)==""?LocalRail(p):Math.Max(3,LocalRail(p));
    private static int LocalRail(Place p)=>p.Id==0?0:p.Tag=="ALB"?1:
        Math.Clamp((p.Value>=4?3:1)+(p.Flags.Contains('a')?2:0)+(p.Flags.Contains('i')?1:0)
            +(Nations[p.Tag].Civil>=14 && p.Terrain!="沙漠"?1:0)-(p.Difficulty>1.3?1:0),1,10);

    // Sharing includes operational intelligence, stores and facility levels.
    // Direct contact only identifies troops in this particular location.
    public bool SharesGround(Country side)=>!S.Fog || Player is not {} viewer || Allies(viewer,side);
    public bool GroundContact(Country side,int tile)=>tile>0 && tile<Map.Length &&
        (!S.Fog || Player is not {} viewer || InSight(viewer,side,tile));

    // Participants and their coalition can read after-action reports. Moving
    // within sight of a battlefield later does not reveal an old combat log.
    public bool GroundBattleShared(Engagement battle)=>!S.Fog || Player is not {} viewer ||
        battle.Involves(viewer.Tag) || Allies(viewer,C(battle.Attacker)) || Allies(viewer,C(battle.Defender)) ||
        battle.Troops.Any(t=>Allies(viewer,C(t.Tag)));

    public bool GroundBattleVisible(Engagement battle)=>GroundBattleShared(battle) || battle.Active &&
        (GroundContact(C(battle.Defender),battle.To) || GroundContact(C(battle.Attacker),battle.From));

    public GroundReport ReportedGround(int id)
    {
        if(id<=0 || id>=Map.Length)throw new ArgumentOutOfRangeException(nameof(id));
        var side=Controller(id);
        bool shared=SharesGround(side);
        bool visible=shared || GroundContact(side,id);
        int? count=visible?side.Armies.Where(a=>!a.Afloat && a.At==id).Sum(a=>a.Divisions):null;
        var photo=shared?null:LastSighting(Player!,id);
        bool main=(shared?R(id).Rail:SurveyRail(Map[id]))>=3;
        return new(shared,visible,main,count,photo);
    }

    // Control of both ends is public. No observer can infer hidden damage
    // or resistance from an otherwise intact foreign freight corridor.
    public double? ReportedThroughput(Corridor route)
    {
        var operatorSide=C(route.Tag);
        if(SharesGround(operatorSide))return Throughput(route);
        if(Controller(route.Source)!=operatorSide)return 0;
        foreach(int stop in route.Hubs)
            if(!Allies(operatorSide,Controller(stop)))return 0;
        return null;
    }
}
