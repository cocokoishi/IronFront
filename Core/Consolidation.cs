using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    private bool ValuablePost(int at)
    {
        var p=Map[at];
        return p.Value>=6 || R(at).Depot>0 || p.Port && R(at).Port>=3 ||
            p.IsHub && p.Value>=4 && R(at).Rail>=4;
    }
    private bool LocalScreen(Country c,int at,Army? except=null)
    {
        foreach(var u in c.Armies)
            if(u!=except && !u.Withdrawing(D) && u.At==at && u.To==0 && u.Route.Count==0 && u.Strength>.23 && u.Org>.21)
                return true;
        return false;
    }

    // A short path to the rear is only one possible way out. A second
    // road through a neighboring defensive position may be one move longer
    // but avoids the contested neck. Count independent first exits only.
    private int CoveredExits(Country c,PocketRisk risk)
    {
        int roads=0;
        foreach(int at in Map[risk.At].Adjacent)
        {
            if(_holder[at]!=c || _rearDepth[at]<0 || _rearDepth[at]>risk.Depth || Pinned(at))continue;
            if(_rearDepth[at]<risk.Depth)roads++;
            else
            {
                foreach(int next in Map[at].Adjacent)
                {
                    if(next==risk.At || next==risk.Exit || _holder[next]!=c || _rearDepth[next]<0 ||
                        _rearDepth[next]>=risk.Depth || Pinned(next))continue;
                    roads++;break;
                }
            }
        }
        return roads;
    }

    // A dispatch, a passing unit and a formed replacement are different.
    // The existing screen is released only on actual arrival. Rest and
    // supply checks still apply when it next asks to go on the offensive.
    private void TakeOverScreen(Country side,Army relief)
    {
        if(!AI(side) || side==Player || side.Posture is "hold" or "cautious" ||
            relief.Order!="auto" || relief.Host!="" || relief.FieldPlan!=0 || Mobile(relief) ||
            relief.Post!=relief.At || !Posted(relief,D) || !side.Hostile(relief.Theatre) ||
            Controller(relief.At)!=side || Pinned(relief.At) || !StandingGuard(relief) ||
            !FreshColumn(relief) || relief.Divisions<2 || !CanSupply(side,relief.At))return;
        // Exchange one guard duty at a time. A second tank group may cover
        // the other side of an exposed junction and needs its own relief.
        foreach(var point in side.Armies)
        {
            if(point.At!=relief.At || point.Theatre!=relief.Theatre || !Mobile(point) ||
                point.Duty!="screen" || point.Post!=point.At || !Posted(point,D) ||
                point.Order!="auto" || point.Host!="" || point.FieldPlan!=0 ||
                !StandingGuard(point) || point.BeachLift>0)continue;
            relief.Until=Math.Max(point.Until,relief.Until);
            CancelPost(point);
            return;
        }
    }

    private bool CoverJunction(Country c,PocketRisk risk)
    {
        if(!ValuablePost(risk.At) || risk.Depth>2 || risk.Org<.28 ||
            risk.Supply<.32 && risk.Stocks<1.4 || risk.Delivery<.19 && risk.Stocks<.8)return false;
        int ways=CoveredExits(c,risk);
        if(ways>=2)return true;
        if(ways==0 || risk.HostileEdges>=5)return false;
        if(risk.Depth==1 && risk.Org>=.49 && risk.Supply>=.48)return true;
        // A relief column is not a garrison until arrival. A short wait
        // is reasonable with rations left and an unblocked exit behind it.
        foreach(var u in c.Armies)
            if(!u.Withdrawing(D) && u.At!=risk.At && u.To==risk.At && u.Arrive<=D+4 && u.Org>.33 && u.Strength>.32 &&
                (risk.Stocks>=1 || risk.Supply>.48))return true;
        return false;
    }

    // Reorganize a captured junction and call up a nearby reserve only if
    // its departure would not uncover another anchor. Allies, player orders
    // and explicit supporting attacks retain their normal disposition.
    private void SecureAdvance(Country c,Country enemy,int at)
    {
        if(!AI(c) || _holder[at]!=c || !ValuablePost(at))return;
        Army? point=null;
        int adjacent=0,friendly=0;
        foreach(int next in Map[at].Adjacent)
        {
            if(c.Hostile(_holder[next].Tag))adjacent++;
            if(_holder[next]==c)friendly++;
        }
        if(adjacent==0)return;
        int here=0;
        foreach(var a in c.Armies)
        {
            if(a.At!=at || a.Withdrawing(D) || a.Route.Count!=0 || a.Strength<.14)continue;
            here+=a.Divisions;
            if(a.Order!="auto" || a.Org<.21)continue;
            if(point==null || UnitWeight(a)>UnitWeight(point))point=a;
        }
        if(point!=null)PostUnit(c,point,enemy.Tag,at,"screen",Math.Clamp(3+adjacent,4,9));
        if(friendly<2 || here>=4 || !CanSupply(c,at))return;
        Army? best=null;double high=0;
        foreach(var u in c.Armies)
        {
            if(u.Order!="auto" || u.To>0 || u.At==at || u.RestUntil>D || u.Org<.52 || u.Strength<.44 ||
                u.Supply<.48 || u.Host!="" || u.Route.Count>0 || !Map[at].Adjacent.Contains(u.At) ||
                Posted(u,D) && u.Duty!="reserve" || InAction(u.Id) || Pinned(u.At))continue;
            if(ValuablePost(u.At) && !LocalScreen(c,u.At,u))continue;
            int days=LegDays(c,u,u.At,at);
            if(days>6)continue;
            int open=Map[u.At].Adjacent.Count(i=>c.Hostile(_holder[i].Tag));
            if(open>1 && !LocalScreen(c,u.At,u))continue;
            double score=UnitWeight(u)+6-days-open*1.7+(u.Type=="infantry"?2:0)+(u.Duty=="reserve"?3:0);
            if(score<=high)continue;
            high=score;best=u;
        }
        if(best!=null && PostUnit(c,best,enemy.Tag,at,"relief",12))StartMarch(c,best,at);
    }
}
