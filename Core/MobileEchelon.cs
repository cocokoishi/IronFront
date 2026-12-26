using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // A moving column, an agreement with the local government and a
    // formation lending supporting fire do not hold the only road back.
    private bool CoversRoad(Country side,int at,Army? point=null)
    {
        foreach(var u in side.Armies)
            if(u!=point && u.At==at && u.Order is "hold" or "auto" && StandingGuard(u))return true;
        return false;
    }

    // A counterstroke can hit the sole road during the hours between a
    // staff review and the signal. Do not march deeper into that salient.
    // An attack which opens another road, or hits the source of the
    // counterstroke, is still useful. The ordinary combat test applies.
    private string? ProtectApproach(Country side,Army point,int target)
    {
        if(side==Player || !AI(side) || point.Order!="auto" || point.FieldPlan!=0 ||
            point.Host!="" || point.BeachLift>0 || point.ExecuteAt>0 || _holder[point.At]!=side)return null;
        int exit=ExposedRoad(side,point.At);
        if(exit==0 || _holder[exit]!=side || !Pinned(exit))return null;
        var fight=S.Battles.Find(e=>e.To==exit && e.Defender==side.Tag);
        if(fight==null || fight.From==target || target==side.Capital)return null;
        foreach(int next in Map[target].Adjacent)
            if(next!=point.At && next!=exit && _holder[next]==side && !Pinned(next) && CanSupply(side,next))return null;
        // A late column cannot protect an exit until it actually arrives.
        int hours=LegHours(side,point,point.At,exit);
        if(fight.Progress<.45 && hours<=36 && !ValuablePost(point.At) && CanSupply(side,exit) &&
            !side.Armies.Any(u=>DueAt(side,u,exit)) &&
            PostUnit(side,point,fight.Attacker,exit,"relief",(hours+Hour)/24+Pulse))
        {
            StartMarch(side,point,exit);
            return "唯一退路遭到攻击，回援"+At(exit);
        }
        return "唯一退路正在交火，暂停深入";
    }

    private readonly record struct ScreenRequest(Army Point,int At,double Value);

    // Hold the first echelon in place until a real relief column arrives.
    // The roads, supply quote and arrival handover use ordinary field orders.
    private bool BringUpInfantry(Country side,Country foe,Offensive plan,ScreenRequest request)
    {
        var point=request.Point;
        int to=request.At;
        if(!StandingGuard(point) || Pinned(to) || _holder[to]!=side || !CanSupply(side,to) ||
            CoversRoad(side,to,point) || side.Armies.Any(u=>DueAt(side,u,to)))return false;
        Army? foot=null;
        int via=0,eta=0;
        double best=double.NegativeInfinity;
        foreach(var u in side.Armies)
        {
            if(u.At==to || _holder[u.At]!=side || Mobile(u) || u.Divisions<2 || u.FieldPlan!=0 ||
                u.BeachLift>0 || u.ExecuteAt>0 || u.Executing || !ReserveCandidate(u,foe) || u.LastCombat>=D)continue;
            if(plan.Active && !plan.Advancing && plan.Preparation>.4 &&
                (u.At==plan.Staging || Map[u.At].Adjacent.Contains(plan.Staging)))continue;
            int mid=0,hours=int.MaxValue;
            if(Map[to].Adjacent.Contains(u.At))hours=LegHours(side,u,u.At,to);
            else
            {
                foreach(int step in Map[to].Adjacent)
                {
                    if(_holder[step]!=side || !Map[u.At].Adjacent.Contains(step) || Pinned(step))continue;
                    int travel=LegHours(side,u,u.At,step)+LegHours(side,u,step,to);
                    if(travel<hours){mid=step;hours=travel;}
                }
            }
            if(hours>5*24)continue;
            bool front=Map[u.At].Adjacent.Any(i=>side.Hostile(_holder[i].Tag));
            if(!CoversRoad(side,u.At,u) && (front || ValuablePost(u.At) || LastReserve(side,foe,u)))continue;
            var flow=new TrafficEstimate(this,side,[u]);
            double weight=u.Demand*u.Divisions,delivery=flow.Forecast(to,weight);
            if(delivery<.49 || mid!=0 && flow.Forecast(mid,weight)<.35)continue;
            double score=delivery*8-hours/9d-.9*Math.Abs(3-u.Divisions)+(front?0:3);
            if(score>best){foot=u;via=mid;eta=(hours+Hour)/24;best=score;}
        }
        if(foot==null)return false;
        foot.Route=via>0?[via,to]:[to];
        if(!PostUnit(side,foot,foe.Tag,to,"relief",eta+Pulse))
        {foot.Route.Clear();return false;}
        StartMarch(side,foot,foot.Route[0]);
        if(to==point.At)PostUnit(side,point,foe.Tag,to,"screen",eta+2);
        return true;
    }

    // When the centre is blocked, slide a fresh uncommitted group along
    // a friendly road to an observed gap. It must leave a screen at both
    // ends and will scout the crossing again after the march.
    private bool ChangeAxis(Country side,Country foe,Offensive op,int goal,FlankSurvey survey,Army point)
    {
        if(point.Divisions<2 || D-point.LastMoved<4 || !StandingGuard(point) || !CoversRoad(side,point.At,point) ||
            op.Active && !op.Advancing && op.Preparation>.4 && (point.At==op.Staging ||
                Map[op.Staging].Adjacent.Contains(point.At)))return false;
        int post=0,eta=0;
        double best=0;
        foreach(int tile in Map[point.At].Adjacent)
        {
            if(_holder[tile]!=side || Pinned(tile) || !CoversRoad(side,tile) || !CanSupply(side,tile) ||
                side.Armies.Any(u=>Mobile(u) && u.Route.LastOrDefault(u.At)==tile && !u.Withdrawing(D)))continue;
            int hours=LegHours(side,point,point.At,tile);
            if(hours>3*24)continue;
            foreach(int gap in Map[tile].Adjacent)
            {
                if(!survey.Open(tile,gap))continue;
                double gain=Distance(point.At,goal)-Distance(gap,goal);
                int closure=survey.Sealed(gap);
                if(gain<24 && closure==0 && gap!=goal)continue;
                int exits=0,flanks=0;
                foreach(int next in Map[gap].Adjacent)
                    if(_holder[next]==side && !Pinned(next))exits++;
                    else if(survey.Strength(next)!=0)flanks++;
                if(exits<2 && flanks>=2)continue;
                double score=Math.Min(10,gain*.1)+Math.Min(16,closure*4)-hours*.04-
                    flanks*1.1+(op.Path.FirstOrDefault()==gap?7:0);
                if(score<=best)continue;
                var quote=new TrafficEstimate(this,side,[point]);
                if(quote.Forecast(tile,point.Divisions*point.Demand)<.56)continue;
                best=score;post=tile;eta=(hours+Hour)/24;
            }
        }
        if(post==0 || !PostUnit(side,point,foe.Tag,post,"reserve",Math.Max(0,eta-1)))return false;
        StartMarch(side,point,post);
        return true;
    }
}
