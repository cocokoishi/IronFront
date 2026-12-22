using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    private const int Pulse=4;
    partial void Operations()
    {
        foreach(var c in Active)Travel(c);
        if(D%Pulse!=0)return;
        var fronts=Fighting.Select(w=>new Theatre(w,ContactLine(C(w.A),C(w.B)),ContactLine(C(w.B),C(w.A)))).ToList();
        foreach(var c in Active)
        {
            if(!c.AtWar && !c.Armies.Any(a=>a.Order!="auto"))continue;
            if(c.AtWar && (D%12==0 || c.Armies.Any(a=>a.Theatre=="" && a.Order=="auto")))Assign(c,fronts);
            SupplyArmies(c);
        }
        AirAndSea(fronts);
        foreach(var t in fronts)
        {
            if(!t.War.Active)continue;
            StrikeLand(t);
        }
        foreach(var e in S.Battles.ToArray())
        {
            var w=S.Wars.Find(w=>w.Id==e.War);
            if(w==null || !w.Active || R(e.To).Control!=e.Defender || !Friendly(C(e.Attacker),e.From))
                S.Battles.Remove(e);
            else Fight(w,e);
        }
        foreach(var army in Active.Where(c=>c.AtWar))
            army.Armies.RemoveAll(a=>a.Strength<=.015);
        S.Battles.RemoveAll(e=>!C(e.Attacker).Armies.Any(u=>u.Id==e.Lead && u.At==e.From) ||
            !e.Landing && !HostileBase(C(e.Attacker),C(e.Defender),e.From));
        Review();
        if(D%28==0)WarNews();
    }

    private void Fight(War w,Engagement e)
    {
        Country a=C(e.Attacker),b=C(e.Defender);
        var lead=a.Armies.Find(u=>u.Id==e.Lead);
        if(lead==null || lead.At!=e.From || !e.Landing && !HostileBase(a,b,e.From) || lead.Order=="hold" || lead.Theatre!=b.Tag || lead.Order is "front" or "plan" && !lead.Executing)
        { S.Battles.Remove(e);return; }
        int to=e.To, from=e.From;
        var p=Map[to];
        double left=a.Tag==w.A?w.EffortA:w.EffortB;
        double right=a.Tag==w.A?w.EffortB:w.EffortA;
        double attackSupply=e.Landing?Limit(.74*a.SeaAccess+.15):SupplyAt(a,from);
        double defenseSupply=SupplyAt(b,to);
        double air=GroundAir(a,b,to),opposing=GroundAir(b,a,to);
        double dominance=(air-opposing)/(air+opposing+225);
        double support=1+dominance*(a.AirMission=="support"?(a.Has("closeair")?.27:.18):.09);
        int flanks=p.Adjacent.Count(j=>R(j).Control==a.Tag);
        double link=1+Math.Clamp(flanks-1,0,3)*.056;
        double nearby=a.Armies.Where(u=>u.At==from || u.At==to).Sum(UnitWeight);
        double garrison=b.Armies.Where(u=>u.At==to).Sum(u=>UnitWeight(u)*(.7+u.Dig*.5)*DefenseCommand(b,u));
        double defense=Obstacle(a,b,to)*DefendFactor(b,to);
        double assault=AttackFactor(a,b)*WeatherFactor(a,to);
        if(!e.Landing)
        {
            double maxWidth=13+Math.Sqrt(Math.Max(1,right))*15;
            // More formations than the road and terrain can accommodate
            // provide diminishing returns rather than infinite attack power.
            left=Math.Min(left,maxWidth)+Math.Max(0,left-maxWidth)*.6;
            right=Math.Min(right,170)+Math.Max(0,right-170)*.65;
        }
        else
        {
            // A landing concentrates shipping at one beach against the local
            // garrison, not the entirety of the opposing field army.
            left=Math.Min(left,18+a.Convoys*.09)*(a.Has("landing")?1.02:.65)*(lead.Type=="marines"?1.32:1);
            right=Math.Max(4,.38*right+2*Math.Sqrt(garrison)+R(to).Fort);
            defense*=1.12;
        }
        double concentration=1+Math.Min(.25,nearby*.012);
        double reserves=1+Math.Min(.33,garrison*.015);
        var offensive=w.For(a.Tag);
        var response=w.For(b.Tag);
        if(!e.Landing && offensive.Advancing)
        {
            // The operational reserve is committed to fewer simultaneous
            // engagements, leaving less support for the unselected sectors.
            double bulk=Limit(left/145)*Limit((a.Divisions-8)/65.0);
            double direction=Sector(offensive,to);
            concentration*=.83+bulk*1.32*direction;
            attackSupply=Limit(attackSupply+.15*direction*FuelReadiness(a));
        }
        if(!e.Landing && response.Advancing)reserves*=.84+.25*Sector(response,to);
        if(a.Priority==to)concentration*=1.15;
        if(b.Priority==to)reserves*=1.17;
        if(lead.Order is "plan" or "attack" && lead.Executing)concentration*=1.14;
        if(lead.Stance=="rapid")concentration*=1.08;
        if(lead.Stance=="cautious")concentration*=.95;
        e.Weather=Weather(to);e.Supply=attackSupply;e.Terrain=defense;
        var officer=Commander(a,lead);
        assault*=AttackCommand(a,lead,e,p);
        if(officer!=null)
        {
            officer.Merit+=1.4;if(e.Begin==D)officer.Engagements++;
        }
        foreach(var g in b.Armies)
        {
            if(g.At!=to || Commander(b,g) is not {} local)continue;
            local.Merit+=1.1;
            if(e.Begin==D)local.Engagements++;
        }
        e.Attack=left*support*link*concentration*assault*(.33+.67*attackSupply);
        e.Defense=Math.Max(.25,right*defense*reserves*(.46+.54*defenseSupply));
        // Long occupied corridors tie down troops and consume motor transport.
        // Industrial centers can absorb reserves from the defending hinterland.
        if(p.Tag==b.Tag && !e.Landing)
        {
            double extension=Limit((TransitKm(a,from)-400)/1350);
            double congestion=Limit((a.Divisions-40)/190.0);
            double unrest=Limit((w.Occupied-10)/68.0);
            e.Attack*=1-extension*congestion*.21;
            if(w.A==a.Tag && b.Doctrine=="纵深")
            {
                e.Defense*=1+unrest*.15+Limit((D-w.Start)/560.0)*.25;
                if(p.Value>=8)e.Defense*=1+Limit(b.Reserves/1200000)*.24;
            }
        }
        double ratio=Limit(e.Attack/e.Defense,.09,7);
        int duration=D-e.Begin+Pulse;
        double draw=Range(.92,1.08);
        double speed=a.Doctrine=="机动"?16:a.Doctrine=="游击"?8:12;
        if(w.Type=="civil")speed*=.19;
        if(a.Doctrine=="机动" && b.Doctrine=="筑垒" && R(to).Fort<3 && p.Tag==b.Tag) speed*=1.16;
        if(a.Has("motorpool"))speed*=1.12;
        if(a.Posture=="rapid")speed*=1.18;
        speed*=.65+.35*FuelReadiness(a,2);
        // A cell represents tens of kilometres. Assembly and fighting time
        // scales with actual terrain, urban density and opposing formations.
        double span=e.Landing?140:Limit(e.Km,30,220)+Math.Min(39,garrison*2.1)+p.Value*2.6;
        double pace=Limit((ratio*draw-.79)*1.35,-.7,1.58);
        e.Progress=Limit(e.Progress+Pulse*pace*speed*(.51+.49*attackSupply)/span);
        e.Last=D;
        double pressure=Limit(Math.Min(left,right)+Math.Max(left,right)*.14,1,235);
        double focus=pressure/Math.Max(1,S.Battles.Count(s=>s.War==w.Id));
        double violence=focus*Pulse*(w.Type=="civil"?3:8.2)*Range(.85,1.14);
        double lossA=violence*Limit(1.23/Math.Sqrt(ratio),.43,2.5)*(a.Posture=="rapid"?1.12:1);
        double lossB=violence*Limit(Math.Sqrt(ratio)*.93,.36,2.2);
        if(e.Landing)lossA*=1.34;
        if(lead.Stance=="cautious")lossA*=.85;
        if(officer?.Trait=="scout")lossA*=.95;
        if(officer?.Using("assault",D)==true){lossA*=1.25;lead.Org=Math.Max(.04,lead.Org-.025);}
        e.LossA+=Suffer(w,a,lossA,from);
        e.LossB+=Suffer(w,b,lossB,to);
        lead.Org=Limit(lead.Org-(.027+.018/Math.Max(.6,ratio)),.03,1);
        a.Planning=Limit(a.Planning-.0023);
        b.Planning=Limit(b.Planning-.0011);
        R(to).Damage=Limit(R(to).Damage+.009*Limit(focus/25,.2,2));
        if(e.Progress>=.999)
        {
            Capture(w,e,a,b,lead);
            S.Battles.Remove(e);
        }
        else if((duration>=12 && e.Progress<.045) || duration>(w.Type=="civil"?196:84) || lead.Org<.12 || lead.Strength<.09)
        {
            w.Repulses++;
            if(!e.Landing)
            {
                if(to==b.Capital)offensive.CapitalHeld=true;
                if(offensive.Advancing && to==offensive.Goal)
                    Finish(offensive,a,At(to)+"战役受阻");
                offensive.Setbacks++;offensive.LastFailure=D;
            }
            S.Timers["rest/"+a.Tag+"/"+to]=D;
            lead.RestUntil=D+8;
            if(e.Landing){a.Convoys=Math.Max(0,a.Convoys-3);w.Siege*=.53;}
            if(lead.Order is "attack" or "land"){ResetOrder(lead);lead.Order="hold";}
            S.Battles.Remove(e);
            if(Map[to].Value>=8 || e.Landing)
                w.Milestones.TryAdd("repulse/"+At(to),D);
            if((Map[to].Value>=8 || e.Landing || S.Player==a.Tag || S.Player==b.Tag) && Mark("repulse/"+to,90))
                Report("repulse",a.Tag,b.Tag,to,$"补给到位率 {attackSupply:P0}，地形防御系数 {defense:0.00}，攻守比 {ratio:0.00}。本轮战损 {e.LossA+e.LossB:N0} 人。",severity:Map[to].Value>=9?3:2);
            if(e.Weather is "严寒" or "泥泞" && Mark("weather/"+a.Tag,105))
                Report(e.Weather=="严寒"?"winter":"mud",a.Tag,b.Tag,to);
        }
    }
    private double Suffer(War w,Country c,double raw,int at)
    {
        if(S.ProtectGround && c.Tag==S.Player)return 0;
        double medical=(c.Has("medic")?.86:1)*(c.Has("antibiotics")?.88:1)*(c.Has("health")?.93:1);
        double losses=raw*medical;
        double total=0;
        string enemy=w.Other(c.Tag);
        foreach(var u in c.Armies)
            if(u.Theatre==enemy)total+=u.Men*(at!=0 && u.At==at?2.4:1);
        if(total<=.1)return 0;
        double actual=0;
        foreach(var u in c.Armies)
        {
            if(u.Theatre!=enemy)continue;
            double lost=Math.Min(u.Men,losses*u.Men*(at!=0 && u.At==at?2.4:1)/total);
            u.Strength=Limit(u.Strength-lost/(u.Divisions*Army.Size(u.Type)));
            u.Experience=Limit(u.Experience+lost/(u.Divisions*50000));
            actual+=lost;
        }
        c.Losses+=actual;
        c.Experience=Limit(c.Experience+actual/15000,0,500);
        c.Fatigue=Limit(c.Fatigue+actual/Math.Max(1,c.Population)*149,0,100);
        c.Tanks=Math.Max(0,c.Tanks-actual*(c.Has("repair")?.005:.008));
        c.Trucks=Math.Max(0,c.Trucks-actual*(c.Has("repair")?.007:.011));
        c.Guns=Math.Max(0,c.Guns-actual*(c.Has("tooling")?.078:.09));
        if(c.Tag==w.A)w.LossA+=actual;else w.LossB+=actual;
        return actual;
    }

    private void Capture(War w,Engagement e,Country a,Country b,Army lead)
    {
        int id=e.To;
        var p=Map[id];
        bool back=p.Tag==a.Tag, capital=b.Capital==id;
        int fall=0;
        foreach(var u in b.Armies.Where(u=>u.At==id).ToArray())
        {
            int exit=p.Adjacent.Where(i=>R(i).Control==b.Tag).MinByOrDefault(i=>Distance(b.Capital,i)-Map[i].Value*15);
            if(exit==0 && p.Port && b.SeaAccess>.42 && b.Convoys>8)
                exit=Lands(b.Tag).Where(i=>i!=id && Map[i].Port).MinByOrDefault(i=>Distance(i,id));
            if(exit==0)
            {
                double trapped=u.Men;
                b.Losses+=trapped;fall+=(int)trapped;
                if(w.A==b.Tag)w.LossA+=trapped;else w.LossB+=trapped;
                b.Armies.Remove(u);
            }
            else
            {
                ResetOrder(u);u.Theatre=a.Tag;
                Rebase(b,u,exit,"retreat");u.RestUntil=D+4;
            }
        }
        if(fall>0 && Mark("pocket/"+w.Id,35))Report("encircle",a.Tag,b.Tag,id,$"约 {fall:N0} 人失去有组织撤退的条件。");
        var traffic=Passing(id);
        Transfer(id,a.Tag);
        if(traffic.Oil+traffic.Steel*.5+traffic.Rubber>8 && Mark("supply_cut/"+id,120))
            Report("supply_cut",a.Tag,b.Tag,id,$"预计受影响的每日转运量为燃料 {traffic.Oil:0.#}、钢铁 {traffic.Steel:0.#}、橡胶 {traffic.Rubber:0.#}。");
        var r=R(id);
        r.Damage=Limit(r.Damage+.13);
        r.Fort=Math.Max(0,r.Fort-2);r.Rail=Math.Max(1,r.Rail-1);
        double population=b.Population*p.Value/Math.Max(1,Origins[b.Tag].Sum(i=>Map[i].Value));
        long displaced=(long)(population*Range(.012,.051)*(b.Has("relief")?.64:1));
        S.Displaced+=displaced;b.Displaced+=displaced;
        w.LastAdvance=D;
        w.Milestones.TryAdd("take/"+At(id),D);
        if(lead.Order=="auto")lead.Route.Clear();
        lead.RestUntil=D+(w.Type=="civil"?35:4);
        Rebase(a,lead,id,e.Landing?"landing":"advance");lead.Theatre=b.Tag;
        if(e.Landing)w.Siege*=.27;
        if(capital)b.CapitalLostDay=D;
        if(p.Value>=6 || capital || back || a.Tag==S.Player || b.Tag==S.Player || Mark("field/"+w.Id,30))
        {
            string type=e.Landing?"beach":back?"liberate":capital?"capital":p.Value>=5?"city":"capture";
            if(back && p.Value>=7 && w.HighWater>=9 && Mark("turn/"+w.Id,540))type="turn";
            Report(type,a.Tag,b.Tag,id,$"持续 {D-e.Begin+Pulse} 天，战损约 {e.LossA+e.LossB+fall:N0} 人。当地铁路等级 {r.Rail}。");
        }
        if(displaced>18000 && Mark("refugees/"+b.Tag,160))Report("refugees",b.Tag,a.Tag,id,$"本轮登记的迁徙人口估计有 {displaced:N0} 人。");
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

