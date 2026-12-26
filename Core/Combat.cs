using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    private const int Pulse=4;
    partial void Operations()
    {
        if(D%7==0)MaintainAid();
        ProcessWithdrawals();
        GuidePlans();
        foreach(var c in Active)Travel(c);
        DirectContacts();
        ReceiveOrders();
        if(D%Pulse!=0)
        {
            MorningReconnaissance();
            ResolveContacts();
            if(_mapChangedToday)Review();
            _mapChangedToday=false;
            return;
        }
        var fronts=Fighting.Select(w=>new Theatre(w,ContactLine(C(w.A),C(w.B)),ContactLine(C(w.B),C(w.A)))).ToList();
        foreach(var c in Active)
        {
            if(!c.AtWar && !c.Armies.Any(a=>a.Order!="auto"))continue;
            if(c.AtWar && (D%DeploymentInterval==0 || c.Armies.Any(a=>a.Theatre=="" && a.Order=="auto" && !Posted(a,D))))Assign(c,fronts);
            SupplyArmies(c);
            ProtectWithdrawal(c);
        }
        SurveyFlights();
        AirAndSea(fronts);
        foreach(var t in fronts)
        {
            if(!t.War.Active)continue;
            StrikeLand(t);
        }
        ResolveContacts();
        _mapChangedToday=false;
        Review();
        if(D%28==0)WarNews();
    }

    private bool _mapChangedToday;
    private void Fight(War w,Engagement e)
    {
        var a=C(e.Attacker);var b=C(e.Defender);
        var lead=FieldArmy(a,e.Lead)!;
        int to=e.To;
        EvaluateBattle(w,e,lead);
        if(e.Landing)LandingDamage(e,a,lead);
        int days=D-e.Begin+1;
        double ratio=Limit(e.Attack/Math.Max(.1,e.Defense),.035,8);
        bool defended=e.Garrison.Divisions>0;
        e.Last=D;
        if(defended)
        {
            ExchangeFire(w,e);
            foreach(var item in _defenders)
            {
                var u=item.Army;
                if(u.Afloat || u.Org>.068 || u.Strength<=.00001 || u.At!=to)continue;
                int exit=SafeExit(item.Side,to,a,u);
                if(exit>0)Withdraw(e,item.Side,u,exit,true);
            }
        }
        IssueAdvance(w,e,lead,ratio,defended);
        if(MarchOnObjective(e) && TakeObjective(e,w,lead,false))return;
        int patience=lead.Stance=="cautious"?3:lead.Stance=="rapid"?9:6;
        bool stalled=days>=patience && e.Progress<.035 || days>(w.Type=="civil"?97:47);
        if(!stalled && (lead.Org<.12 || lead.Strength<.07) && RelieveAssault(e))return;
        if(stalled || lead.Org<.12 || lead.Strength<.07)
        {
            string reason=lead.Org<.12?"主攻部队组织度耗尽":lead.Strength<.07?"主攻部队损失过重":
                e.Assault.CutOff?"补给线被切断":e.Supply<.42?"前线补给不足":e.Terrain>1.6?"地形和工事阻滞":
                e.Garrison.ArmorFactor>1.1?"难以击穿守军装甲":ratio<.85?"守军火力占优":"进攻未取得进展";
            Repel(w,e,a,b,reason);
            return;
        }
        if(defended && (to==b.Capital || Map[to].Value>=8) &&
            TotalHours-e.BeganAt>=72 && e.LossA+e.LossB>=2500 && Mark("stronghold/"+to,150))
            Report("stronghold",a.Tag,b.Tag,to,FieldDispatch(e),battle:e);
        if(defended)CoverRetreat(e,b);
        if(e.Troops.Any(t=>t.Role=="defend" && t.Left<0)){FieldCommand(e,true);FieldCommand(e,false);}
    }

    private static double FrontDepth(Engagement e)=>e.Landing?88:Limit(e.Km,22,220);

    // Keep an assessed pace until orders, relief or daily service change
    // the balance. Fire and movement both accrue at the working hour.
    private void IssueAdvance(War w,Engagement e,Army lead,double ratio,bool defended)
    {
        var a=C(e.Attacker);
        double pace=Pace(a,lead,e.To)*(.52+.48*e.Assault.Supply)*WeatherFactor(a,e.To);
        if(w.Type=="civil")pace*=.51;
        if(e.Landing)pace*=.70;
        else pace/=BridgeCost(a,e.From,e.To);
        double change=!defended?pace*(1-e.RearDelay)/Math.Sqrt(e.Terrain):
            Limit((ratio-.83)*.44,-.35,1.10)*pace/Math.Sqrt(e.Terrain);
        if(change>0)change*=e.Assault.Tempo*e.Garrison.Tempo;
        else if(e.Garrison.Tactic=="elastic" && defended)change*=.68;
        if(change>0 && !e.Landing)
        {
            // Even an empty field requires the pioneers and supply train
            // to cross the same roads as a friendly march. Do not multiply
            // terrain or bridge penalties twice when both limits apply.
            double transit=FrontDepth(e)*24/LegHours(a,lead,e.From,e.To);
            change=Math.Min(change,transit*WeatherFactor(a,e.To))*(1-e.RoadDelay);
        }
        // Spread the time to clear and secure the field over the approach,
        // instead of advancing the marker to 96% and waiting there.
        e.LastChange=Math.Min(change/FrontDepth(e),24d/MinimumContact(e));
    }

    private static int MinimumContact(Engagement e)=>e.Garrison.Divisions>0 || e.RearDelay>.20?48:24;

    private static double AdvanceLight(Engagement e,int hour)=>e.Landing?1:LocalHour(e.To,hour) is >=6 and <18?1.25:.75;

    // Hold the last assessed rate constant, accounting for day/night, the
    // securing time and already travelled distance. No future weather, orders
    // or reserve arrivals are consulted. Recompute when staff reports change.
    public int? ApproachHours(Engagement e)
    {
        if(!e.Active || e.LastChange<=.001 || e.Id==0)return null;
        double left=.999-Math.Max(e.Progress,e.AdvanceKm/FrontDepth(e));
        // Every full day has twelve hours of each watch.
        int days=Math.Max(0,(int)Math.Floor(left/e.LastChange)-1);
        left-=days*e.LastChange;
        int hours=days*24;
        while(left>1e-10 && hours<days*24+48)
        {
            hours++;
            left-=AdvanceLight(e,Hour+hours)*e.LastChange/24;
        }
        return Math.Max(1,Math.Max(hours,e.BeganAt+MinimumContact(e)-TotalHours));
    }

    private bool MarchOnObjective(Engagement e)
    {
        double span=FrontDepth(e);
        // The two watches sum to a full day of movement on a stable front.
        // Night orders still move at once but make slower progress.
        double light=AdvanceLight(e,Hour);
        e.AdvanceKm=Limit(e.AdvanceKm+light*e.LastChange*span/24,0,span);
        e.Progress=Limit(e.AdvanceKm/span);
        int minimum=MinimumContact(e);
        if(TotalHours-e.BeganAt<minimum && e.Progress>.96)e.Progress=.96;
        return e.Progress>=.999;
    }

    private bool TakeObjective(Engagement e,War w,Army lead,bool checkRelief)
    {
        if(lead.Strength<=.02 || lead.Org<=.07)return false;
        var a=C(e.Attacker);var b=C(e.Defender);
        if(checkRelief)
        {
            Assemble(e,a,b,lead,null,arrival:true);
            // Fresh defenders must have a chance to fight. Do not award a
            // vacant objective using a report written before they arrived.
            foreach(var guard in _defenders)
                if(!e.TakingPart(guard.Army.Id))
                {
                    e.Progress=.90;e.AdvanceKm=.9*FrontDepth(e);e.LastChange=0;
                    return false;
                }
        }
        Capture(w,e,a,b,lead);
        Record(e,"taken",e.Prisoners>0?"守军退路被切断":e.Withdrawal>0?"守军撤出阵地":"占领目标地块");
        if(!e.Landing)ReinforceGain(a,b,w.For(a.Tag),e.To);
        return true;
    }

    private void FieldHour()
    {
        if(S.Battles.Count==0)return;
        for(int i=S.Battles.Count-1;i>=0;i--)
        {
            if(i>=S.Battles.Count)continue;
            var e=S.Battles[i];
            bool newOrder=e.BeganAt==TotalHours;
            var w=Conflict(e.Attacker,e.Defender);
            if(!ClearToFight(e,w)){Record(e,"cancel","接触中断");continue;}
            var lead=FieldArmy(C(e.Attacker),e.Lead)!;
            bool assess=newOrder || e.Reassemble || e.NextAssembly>0 && e.NextAssembly<=TotalHours || e.TacticChanged(TotalHours);
            if(assess)
            {
                AssignFlights([e]);
                EvaluateBattle(w!,e,lead);
                _flightOrders.Clear();
                IssueAdvance(w!,e,lead,Limit(e.Attack/Math.Max(.1,e.Defense),.035,8),e.Garrison.Divisions>0);
            }
            ExchangeFire(w!,e);
            if(MarchOnObjective(e) && !newOrder && TakeObjective(e,w!,lead,true))continue;
            if(lead.Org<.12 || lead.Strength<.07)
            {
                if(RelieveAssault(e))continue;
                Repel(w!,e,C(e.Attacker),C(e.Defender),
                    lead.Org<.12?"主攻部队组织度耗尽":"主攻部队损失过重");
                continue;
            }
            if(newOrder)Respond(e);
        }
        if(_mapChangedToday)
        {
            _mapChangedToday=false;
            Review();
        }
    }

    private void Repel(War w,Engagement e,Country a,Country b,string reason)
    {
        w.Repulses++;
        int to=e.To;
        if(!e.Landing)
        {
            var offensive=w.For(a.Tag);
            if(to==b.Capital)offensive.CapitalHeld=true;
            if(offensive.Advancing && to==offensive.Goal)Finish(offensive,a,At(to)+"战役受阻");
            offensive.Setbacks++;offensive.LastFailure=D;
        }
        S.Timers["rest/"+a.Tag+"/"+to]=D;
        if(e.Landing)EndCrossing(w,a,e,false);
        foreach(var unit in a.Armies)
        {
            if(!e.Attacking(unit.Id))continue;
            unit.RestUntil=Math.Max(unit.RestUntil,D+(unit.Org<.23?8:4));
            if(unit.Order is "attack" or "support" or "land"){ManualOrder(unit);unit.Order="hold";}
        }
        if(Map[to].Value>=8 || e.Landing)w.Milestones.TryAdd("repulse/"+At(to),D);
        if((Map[to].Value>=8 || e.Landing || S.Player==a.Tag || S.Player==b.Tag) && Mark("repulse/"+to,90))
        {
            bool stand=(to==b.Capital || Map[to].Value>=8) && (e.LossA+e.LossB>=3000 || TotalHours-e.BeganAt>=7*24);
            Report(stand?"stand":"repulse",a.Tag,b.Tag,to,stand?FieldDispatch(e):
                $"{reason}。主攻方投入 {e.Assault.Divisions} 师，补给 {e.Supply:P0}，双方损失 {e.LossA+e.LossB:N0} 人。",
                severity:stand?3:2,battle:e);
        }
        if(e.Weather is "严寒" or "泥泞" && Mark("weather/"+a.Tag,105))
            Report(e.Weather=="严寒"?"winter":"mud",a.Tag,b.Tag,to);
        Record(e,"repelled",reason);
    }

    private void Capture(War w,Engagement e,Country a,Country b,Army lead)
    {
        int id=e.To;
        var p=Map[id];
        var sovereign=C(R(id).Owner);
        var recipient=sovereign!=a && SharesDefence(a,sovereign,b,id)?sovereign:a;
        bool liberating=recipient!=a;
        bool back=p.Tag==a.Tag, capital=b.Capital==id;
        _mapChangedToday=true;
        foreach(var side in S.Countries.Values)
        {
            if(!side.Active || side==a || !side.Hostile(a.Tag))continue;
            for(int k=side.Armies.Count-1;k>=0;k--)
            {
                var u=side.Armies[k];
                if(u.Afloat || u.Retreat!=null || u.At!=id || u.Strength<=.00001)continue;
                Withdraw(e,side,u,SafeExit(side,id,a,u),true);
            }
        }
        var passage=PassageBefore(id);
        var traffic=Passing(id);
        Transfer(id,recipient.Tag);
        if(FormationPlan(lead) is {Running:true,Kind:"thrust"} thrust && thrust.Breach==id)thrust.Pivot=id;
        foreach(var order in S.FieldPlans)
            if(order.Running && (order.Enemy==b.Tag || order.Line.Contains(id)))order.NextReview=D;
        if(traffic.Oil+traffic.Steel*.5+traffic.Rubber+traffic.Coal*.34>8 && Mark("supply_cut/"+id,120))
            Report("supply_cut",a.Tag,b.Tag,id,$"预计受影响的每日转运量为燃料 {traffic.Oil:0.#}、钢铁 {traffic.Steel:0.#}、橡胶 {traffic.Rubber:0.#}、煤炭 {traffic.Coal:0.#}。");
        var r=R(id);
        r.Damage=Limit(r.Damage+.13);
        r.Fort=Math.Max(0,r.Fort-2);r.Rail=Math.Max(1,r.Rail-1);
        double population=sovereign.Population*p.Value/Math.Max(1,Origins[sovereign.Tag].Sum(i=>Map[i].Value));
        long displaced=(long)(population*Range(.012,.051));
        S.Displaced+=displaced;sovereign.Displaced+=displaced;
        w.LastAdvance=D;
        if(p.IsHub)w.Milestones.TryAdd("take/"+At(id),D);
        foreach(var item in _assault)
        {
            var unit=item.Army;
            if(unit.Strength<=.00001)continue;
            if(item.Role=="support")
            {
                if(unit.Order=="support"){ManualOrder(unit);unit.Order="hold";}
                continue;
            }
            if(unit.Order=="auto")unit.Route.Clear();
            unit.RestUntil=D+(w.Type=="civil"?12:unit.Type is "armor" or "motor"?1:2);
            unit.Prepared=Limit(unit.Prepared-.15);
            Rebase(a,unit,id,e.Landing?"landing":"advance");unit.Theatre=b.Tag;
        }
        if(!e.Landing)Pursue(e,a);
        SecureAdvance(a,b,id);
        if(e.Landing)EndCrossing(w,a,e,true);
        if(capital)b.CapitalLostDay=D;
        string sea=PassageAfter(id,passage);
        string riverName="";
        if(!e.Landing && !liberating && !back && !capital && p.Value<7 && e.LossA+e.LossB>=3000 &&
            Rivers.Crossing(e.From,id) is {Major:true} river && !river.Name.Contains("未名") &&
            w.Milestones.TryAdd("cross/"+a.Tag+"/"+river.Name,D))riverName=river.Name;
        if(p.Value>=6 || capital || back || liberating || riverName!="" || sea!="" || a.Tag==S.Player || b.Tag==S.Player || Mark("field/"+w.Id,30))
        {
            string type=liberating?"restoreally":e.Landing?"beach":back?"liberate":capital?"capital":p.Value>=5?"city":"capture";
            if(back && p.Value>=7 && w.HighWater>=9 && Mark("turn/"+w.Id,540))type="turn";
            if(riverName!="")type="bridgehead";
            if(sea!="" && !capital && !back && !liberating && Mark("straits/"+id,90))type="seagate";
            Report(type,a.Tag,liberating?recipient.Tag:b.Tag,id,sea+FieldDispatch(e,type=="bridgehead"),amount:riverName,battle:e);
        }
        if(displaced>18000 && Mark("refugees/"+sovereign.Tag,160))Report("refugees",sovereign.Tag,a.Tag,id,$"本轮登记的迁徙人口估计有 {displaced:N0} 人。");
    }

    private void WarNews()
    {
        foreach(var c in Active.Where(c=>c.AtWar))
        {
            foreach(int n in new[]{50000,250000,500000,1000000,2000000,5000000,10000000})
                if(c.Losses>=n && c.Losses-n<200000 && Mark("loss/"+c.Tag+"/"+n,1000000))
                    Report("loss",c.Tag,amount:n.ToString("N0"),severity:n>=500000?3:2);
        }
    }
}

