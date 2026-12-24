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
        if(D%Pulse!=0)
        {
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
        var lead=a.Armies.Find(u=>u.Id==e.Lead)!;
        int to=e.To;
        EvaluateBattle(w,e,lead);
        if(e.Landing)LandingDamage(e,a,lead);
        int days=D-e.Begin+1;
        double ratio=Limit(e.Attack/Math.Max(.1,e.Defense),.035,8);
        bool defended=e.Garrison.Divisions>0;
        e.Last=D;
        if(defended)
        {
            OpenFire(e);
            ApplyLosses(w,e,true,e.Defense);
            ApplyLosses(w,e,false,e.Attack);
            a.Planning=Limit(a.Planning-.0007);
            b.Planning=Limit(b.Planning-.0003);
            var r=R(to);
            r.Damage=Limit(r.Damage+.002*Limit((e.Attack+e.Defense)/90,.3,2));
            foreach(var item in _defenders)
            {
                var u=item.Army;
                if(u.Afloat || u.Org>.068 || u.Strength<=.00001 || u.At!=to)continue;
                int exit=SafeExit(item.Side,to,a);
                if(exit>0)Withdraw(e,item.Side,u,exit,true);
            }
        }
        double span=e.Landing?88:Limit(e.Km,22,220);
        double pace=Pace(a,lead,to)*(.52+.48*e.Assault.Supply)*WeatherFactor(a,to);
        if(w.Type=="civil")pace*=.51;
        if(e.Landing)pace*=.70;
        else pace/=BridgeCost(a,e.From,e.To);
        double change=!defended?pace*(1-e.RearDelay)/Math.Sqrt(e.Terrain):
            Limit((ratio-.83)*.44,-.35,1.10)*pace/Math.Sqrt(e.Terrain);
        if(change>0)change*=e.Assault.Tempo*e.Garrison.Tempo;
        else if(e.Garrison.Tactic=="elastic" && defended)change*=.68;
        double previous=e.Progress;
        e.AdvanceKm=Limit(e.AdvanceKm+change,0,span);
        e.Progress=Limit(e.AdvanceKm/span);
        e.LastChange=e.Progress-previous;
        int minimum=defended || e.RearDelay>.20?3:2;
        if(days<minimum && e.Progress>=.999)e.Progress=.96;
        if(e.Progress>=.999 && days>=minimum && lead.Strength>.02 && lead.Org>.07)
        {
            Capture(w,e,a,b,lead);
            Record(e,"taken",e.Prisoners>0?"守军退路被切断":e.Withdrawal>0?"守军撤出阵地":"占领目标地块");
            if(!e.Landing)ReinforceGain(a,b,w.For(a.Tag),to);
            return;
        }
        int patience=lead.Stance=="cautious"?3:lead.Stance=="rapid"?9:6;
        if(days>=patience && e.Progress<.035 || days>(w.Type=="civil"?97:47) || lead.Org<.12 || lead.Strength<.07)
        {
            string reason=lead.Org<.12?"主攻部队组织度耗尽":lead.Strength<.07?"主攻部队损失过重":
                e.Assault.CutOff?"补给线被切断":e.Supply<.42?"前线补给不足":e.Terrain>1.6?"地形和工事阻滞":
                e.Garrison.ArmorFactor>1.1?"难以击穿守军装甲":ratio<.85?"守军火力占优":"进攻未取得进展";
            Repel(w,e,a,b,reason);
            return;
        }
        if(defended)CoverRetreat(e,b);
        if(e.Troops.Any(t=>t.Role=="defend" && t.Left<0)){FieldCommand(e,true);FieldCommand(e,false);}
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
            if(unit.Order is "attack" or "support" or "land"){ResetOrder(unit);unit.Order="hold";}
        }
        if(Map[to].Value>=8 || e.Landing)w.Milestones.TryAdd("repulse/"+At(to),D);
        if((Map[to].Value>=8 || e.Landing || S.Player==a.Tag || S.Player==b.Tag) && Mark("repulse/"+to,90))
            Report("repulse",a.Tag,b.Tag,to,$"{reason}。主攻方投入 {e.Assault.Divisions} 师，补给 {e.Supply:P0}，双方损失 {e.LossA+e.LossB:N0} 人。",severity:Map[to].Value>=9?3:2);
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
                Withdraw(e,side,u,SafeExit(side,id,a),true);
            }
        }
        int fall=e.Prisoners;
        if(fall>0 && Mark("pocket/"+w.Id,35))Report("encircle",a.Tag,b.Tag,id,$"约 {fall:N0} 人失去有组织撤退的条件。");
        var traffic=Passing(id);
        Transfer(id,recipient.Tag);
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
                if(unit.Order=="support"){ResetOrder(unit);unit.Order="hold";}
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
        if(p.Value>=6 || capital || back || liberating || a.Tag==S.Player || b.Tag==S.Player || Mark("field/"+w.Id,30))
        {
            string type=liberating?"restoreally":e.Landing?"beach":back?"liberate":capital?"capital":p.Value>=5?"city":"capture";
            if(back && p.Value>=7 && w.HighWater>=9 && Mark("turn/"+w.Id,540))type="turn";
            Report(type,a.Tag,liberating?recipient.Tag:b.Tag,id,$"持续 {D-e.Begin+1} 天，战损约 {e.LossA+e.LossB+fall:N0} 人。当地铁路等级 {r.Rail}。");
        }
        if(displaced>18000 && Mark("refugees/"+sovereign.Tag,160))Report("refugees",sovereign.Tag,a.Tag,id,$"本轮登记的迁徙人口估计有 {displaced:N0} 人。");
    }

    private void WarNews()
    {
        foreach(var c in Active.Where(c=>c.AtWar))
        {
            foreach(int n in new[]{50000,250000,500000,1000000,2000000,5000000,10000000})
                if(c.Losses>=n && c.Losses-n<200000 && Mark("loss/"+c.Tag+"/"+n,1000000))
                    Report("loss",c.Tag,amount:n.ToString("N0"));
        }
    }
}

