using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    private const int DeploymentInterval=12;

    public readonly record struct RecoveryStatus(int Post,int Review,bool Travelling,bool Recall,double Balance)
    {
        public string Title=>Travelling?"前往休整地":Recall?"等候调度":"驻地休整";
        public string Forecast=>Balance switch
        {
            >.005=>$"每日可补入 {Balance:0.00} 日份",
            < -.005=>$"每日缺 {-Balance:0.00} 日份，须动用储备",
            _=>"每日收支基本平衡"
        };
    }

    public RecoveryStatus? InspectRecovery(Country side,Army u)
    {
        if(u.Duty!="recover" || u.Order!="auto" || u.Post==0 || u.Afloat || u.Withdrawing(D) ||
            Player!=null && side!=Player || !side.Armies.Contains(u))return null;
        bool travel=u.At!=u.Post || InTransit(u);
        bool recall=!travel && (u.Until<D || RecallAfterRest(side,u));
        double balance=RationOrder(RestRation,StorageLimit(side,u)-u.Stocks)*u.Issued-RestRation;
        return new(u.Post,D+DeploymentInterval-D%DeploymentInterval,travel,recall,balance);
    }

    // Rest is an assignment, not a change in organization or a lock
    // on local defence. Inspect actual condition at each staff review.
    // Allow up to two normal reviews after the column physically arrives.
    private static int RecoveryWindow(Country c)=>
        DeploymentInterval*(c.CapitalLostDay>=0 || c.VictoryLoss>.15?1:2)-1;

    private bool RecallAfterRest(Country c,Army u)
    {
        if(FreshColumn(u) || Map[u.At].Adjacent.Any(i=>c.Hostile(Controller(i).Tag)))return true;
        // A threatened capital can make use of a formed guard earlier
        // than an offensive can use a fully supplied assault column.
        return (c.CapitalLostDay>=0 || c.VictoryLoss>.15) && u.Org>=.38 && StandingGuard(u);
    }

    private bool OrderRecovery(Country side,Army u,Country foe,int at)
    {
        if(!PostUnit(side,u,foe.Tag,at,"recover",RecoveryWindow(side)))return false;
        if(u.At==at)return true;
        // Travel for today's orders begins tomorrow. Keep the assignment
        // while traversing the route. Rebase updates the deadline if actual
        // marching time differs, e.g. after a road is interdicted.
        int from=u.At;
        u.Until++;
        foreach(int next in u.Route)
        {
            u.Until+=LegDays(side,u,from,next);
            from=next;
        }
        return true;
    }

    // A station which meets today's needs can still drain a column's
    // carriages. Compare usable ration-days over the same review window,
    // allowing for the march out and a return to the sector. This forecast
    // changes no train loads, stocks, organization or schedules.
    private static double RestValue(Country side,Army u,double issued,int travel)
    {
        int days=RecoveryWindow(side)+1-2*travel;
        double stock=Math.Max(0,u.Stocks-travel*Math.Max(0,MarchRation-u.Issued));
        double capacity=StorageLimit(side,u),available=0;
        for(int day=1;day<=days;day++)
        {
            double need=travel>0 && day<=2?MarchRation:RestRation;
            double request=RationOrder(need,capacity-stock);
            stock=Limit(stock+request*issued-need,0,capacity);
            double supply=ReadyRations(stock,request,issued);
            if(supply>=.33)available+=supply;
        }
        return available;
    }

    // The existing screen has first refusal on every occupied front
    // position. Only unattached follow-on columns reach this search.
    private bool NearbyRecovery(Country side,Country foe,Army u,TrafficEstimate traffic)
    {
        int best=0,via=0;
        double score=0;
        double load=u.Demand*u.Divisions*RationOrder(RestRation,StorageLimit(side,u)-u.Stocks);
        void Consider(int field,int through,int days)
        {
            if(RecoveryWindow(side)+1-2*days<=score || !HostileBase(side,foe,field) || Pinned(field) ||
                Map[field].Adjacent.Any(i=>side.Hostile(Controller(i).Tag)))return;
            double issued=FormationIssue(side,u,traffic.Forecast(field,load));
            if(issued<.38)return;
            double value=RestValue(side,u,issued,days);
            if(value<=score)return;
            best=field;via=through;score=value;
        }
        Consider(u.At,0,0);
        foreach(int step in Map[u.At].Adjacent)
        {
            if(!Friendly(side,step) || Pinned(step))continue;
            int days=LegDays(side,u,u.At,step);
            Consider(step,0,days);
            if(RecoveryWindow(side)+1-2*(days+1)<=score)continue;
            foreach(int next in Map[step].Adjacent)
                if(next!=u.At && Friendly(side,next))
                    Consider(next,step,days+LegDays(side,u,step,next));
        }
        if(best==0)return false;
        if(via!=0)u.Route=[via,best];
        if(OrderRecovery(side,u,foe,best))return true;
        if(via!=0)u.Route.Clear();
        return false;
    }
}
