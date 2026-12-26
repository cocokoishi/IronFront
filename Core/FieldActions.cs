using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    private void Record(Engagement e,string result,string why)
    {
        if(!e.Active)return;
        if(e.Landing && FieldArmy(C(e.Attacker),e.Lead) is {} landing)
            ReleaseCraft(C(e.Attacker),landing);
        if(e.Pending!=null && e!=_resolving)CloseFireReport(e,false);
        e.Finish=D;e.FinishHour=Hour;e.Outcome=result;e.Reason=why;
        if(e.AssignedSupport!=null && S.Wars.Find(w=>w.Id==e.War) is {} theatre)
            foreach(var front in theatre.For(e.Attacker).Fronts)
                foreach(var order in front.Orders)
                    if(order.Battle==e.Id){order.State=result;order.Reason=why;}
        S.Battles.Remove(e);
        S.BattleReports.Add(e);
        if(S.BattleReports.Count>144)
        {
            // Keep the report while a column is still on the road. Within
            // each group retain the player's reports and expire oldest first.
            int remove=0,lowest=4;
            for(int i=0;i<S.BattleReports.Count;i++)
            {
                var entry=S.BattleReports[i];
                bool player=S.Player!="" && (entry.Involves(S.Player) || entry.Retreats.Exists(r=>r.Tag==S.Player));
                int rank=(entry.Retreats.Exists(r=>r.Outcome=="marching")?2:0)+(player?1:0);
                if(rank>=lowest)continue;
                lowest=rank;remove=i;
                if(rank==0)break;
            }
            S.BattleReports.RemoveAt(remove);
        }
    }

    // Hourly fire, movement and tactical reviews normally look up the same
    // formations. Keep only a possible list position, never a unit reference.
    // Transfers, disbandment, reloads and hash collisions all revalidate it.
    private readonly int[] _fieldPositions=new int[2048];
    private Army? FieldArmy(Country side,int unit)
    {
        var armies=side.Armies;
        ref int pos=ref _fieldPositions[unit&(_fieldPositions.Length-1)];
        if((uint)pos<(uint)armies.Count && armies[pos].Id==unit)return armies[pos];
        for(int i=0;i<armies.Count;i++)
            if(armies[i].Id==unit){pos=i;return armies[i];}
        return null;
    }

    private bool ClearToFight(Engagement e,War? w)
    {
        if(w==null || !w.Active || R(e.To).Control!=e.Defender)return false;
        var a=C(e.Attacker);var b=C(e.Defender);
        var unit=FieldArmy(a,e.Lead);
        if(unit==null || unit.At!=e.From || unit.To!=0 || unit.Theatre!=b.Tag || !Friendly(a,e.From))return RelieveAssault(e);
        if(e.Landing)return unit.Order=="auto" || unit.Order=="land" && unit.Objective==e.To;
        return MayLead(a,unit,b,e.To) || RelieveAssault(e);
    }

    private void DirectContacts(bool hourly=false)
    {
        foreach(var side in S.Countries.Values)
        {
            if(!side.AtWar || !side.Active)continue;
            foreach(var unit in side.Armies)
            {
                if(unit.Order=="land" && unit.Executing){if(!hourly)PlayerLanding(side,unit);continue;}
                if(!unit.Executing || unit.Order!="attack" || !CanPush(unit,D) || InAction(unit.Id))continue;
                int target=unit.Objective;
                if(target==0 || !Map[unit.At].Adjacent.Contains(target))continue;
                var other=Controller(target);
                if(!MayLead(side,unit,other,target) || Pinned(target))continue;
                var conflict=Conflict(side.Tag,other.Tag);
                if(conflict!=null)Begin(conflict,side,other,unit.At,target,unit,false);
            }
        }
        ExecutePlans();
    }

    private Engagement? _resolving;
    private void ResolveContacts()
    {
        if(S.Battles.Count==0)return;
        var fighting=S.Battles.ToArray();
        AssignFlights(fighting);
        foreach(var e in fighting)
        {
            if(!e.Active)continue;
            var conflict=Conflict(e.Attacker,e.Defender);
            if(!ClearToFight(e,conflict))Record(e,"cancel","出发地、目标或部队命令改变");
            else
            {
                _resolving=e;
                try
                {
                    Fight(conflict!,e);
                    ReturnFlights(e);
                    CloseFireReport(e,true);
                }
                finally{_resolving=null;}
            }
        }
        _flightOrders.Clear();
        foreach(var e in fighting)if(e.Active && (e.Begin==D || e.Garrison.Divisions==0 || D%3==0))Respond(e);
        foreach(var e in fighting)
            if(e.Active && !ClearToFight(e,Conflict(e.Attacker,e.Defender)))Record(e,"cancel","接触中断");
        foreach(var side in S.Countries.Values)
            if(side.AtWar && side.Armies.RemoveAll(u=>u.Strength<=.00001)>0)CargoChanged(side);
    }

    private void ApplyLosses(War w,Engagement e,bool offense,double received,double portion,double friction)
    {
        var wing=offense?e.Assault:e.Garrison;
        if(wing.Divisions==0 || received<=0)return;
        var aircraft=(offense?e.Garrison:e.Assault).Aviation;
        double hazard=Limit(received/wing.Divisions/15,.03,4);
        double pace=offense && C(e.Attacker).Posture=="rapid"?1.1:1;
        double volume=friction*(w.Type=="civil"?.74:1)*pace*wing.Risk;
        foreach(var t in e.Troops)
        {
            if((t.Role=="defend")==offense || t.Left>=0 || t.Committed==0)continue;
            var side=C(t.Tag);
            var unit=FieldArmy(side,t.Unit);
            if(unit==null || unit.At!=t.At || unit.Retreat!=null)continue;
            // A manual reorganization, a relief or a supply action can alter
            // a corps between assessments. Keep its divisions in agreement.
            if(t.Org!=unit.Org || t.Strength!=unit.Strength)
                foreach(var p in t.Line)
                {
                    p.Strength=Adjust(p.Strength,t.Strength,unit.Strength);
                    p.Org=Adjust(p.Org,t.Org,unit.Org);
                }
            var commander=Commander(side,unit);
            bool push=offense && commander?.Using("assault",D)==true;
            double discipline=side.Training*.23+unit.Experience*.18;
            double shock=(.012+hazard*.078)*(1.11-discipline)*(1.4-.4*t.Supply);
            if(push)shock*=1.19;
            shock*=portion;
            double loss=(.0008+.0081*hazard)*volume*(offense && e.Landing?1.38:1);
            if(unit.Stance=="cautious")loss*=.85;
            if(commander?.Trait=="scout")loss*=.95;
            if(push)loss*=1.24;
            loss*=portion;
            double medical=(side.Has("medic")?.86:1)*(side.Has("antibiotics")?.88:1);
            // A low-level strike can disorganize a column even behind
            // effective ground cover. Armour, earthworks and dispersion
            // reduce exposure. The reserve is away from the target area.
            double exposure=Hour==0?aircraft.Intensity*(1-.39*unit.Dig)*(unit.Type=="armor"?.7:1)*
                (side.Has("dispersion")?.81:1):0;
            double extra=.00072*exposure;
            double airShock=.018*exposure;
            double raw=unit.Establishment*(loss+extra)*medical*(unit.Design?.MedicalFactor??1);
            if(S.ProtectGround && side.Tag==S.Player){raw=0;shock=airShock=0;}
            double lost=0,depletion=0;
            foreach(var part in t.Line)
            {
                if(!part.OnLine)continue;
                part.Hours++;
                double taken=Math.Min(part.Strength*unit.Establishment,raw);
                double drop=Math.Min(part.Org,volume*shock+airShock);
                aircraft.GroundLoss+=taken*extra/(loss+extra);
                aircraft.Shock+=Math.Max(0,drop-volume*shock);
                part.LastShock=drop;
                part.Org=Limit(part.Org-drop);
                part.LastLoss=taken;
                part.Loss+=taken;
                part.Strength=Limit(part.Strength-taken/unit.Establishment);
                // Broken divisions no longer hold frontage until midnight.
                // Re-evaluate surviving divisions before the next volley.
                if(part.Broken)e.Reassemble=true;
                lost+=taken;depletion+=drop;
            }
            unit.LastCombat=D;
            unit.Org=Limit(unit.Org-depletion/t.Divisions);
            t.OrgLost+=depletion/t.Divisions;
            unit.Strength=Limit(unit.Strength-lost/(unit.Divisions*unit.Establishment));
            unit.Experience=Limit(unit.Experience+lost/(unit.Divisions*47000));
            t.Loss+=lost;t.Strength=unit.Strength;t.Org=unit.Org;
            unit.Dig=Limit(unit.Dig-(offense?.17:.021)*portion);
            unit.Prepared=Limit(unit.Prepared-(offense?.05:.015)*portion);
            if(commander!=null)
            {
                if(!t.Fought)commander.Engagements++;
                commander.Merit+=(.22+.12*Math.Min(3,hazard))*portion;
            }
            t.Fought=true;
            var action=side.Tag==w.A || side.Tag==w.B?w:Conflict(side.Tag,e.Attacker);
            if(action!=null){BookLoss(action,side,lost);EvacuateWounded(side,unit,lost);}
            if(offense)e.LossA+=lost;else e.LossB+=lost;
            if(lost>0)
            {
                var broken=DamageKit(side,unit,t.Committed/(double)unit.Divisions,loss+extra*1.84);
                t.Materiel+=broken;
                if(offense)e.Pending!.GearA+=broken;else e.Pending!.GearB+=broken;
            }
            // A trapped defender remains in place until the position falls.
            // At midnight Fight also reviews the uncommitted reserves.
            if(!offense && Hour!=0 && unit.Org<=.068 && unit.Strength>.00001 && !unit.Afloat && unit.At==e.To)
            {
                int exit=SafeExit(side,e.To,C(e.Attacker),unit);
                if(exit>0)Withdraw(e,side,unit,exit,true);
            }
        }
    }

    private static void BookLoss(War w,Country c,double lost)
    {
        c.Losses+=lost;c.Experience=Limit(c.Experience+lost/15000,0,500);
        c.Fatigue=Limit(c.Fatigue+lost/Math.Max(1,c.Population)*149,0,100);
        if(c.Tag==w.A)w.LossA+=lost;else w.LossB+=lost;
    }

    private int SafeExit(Country side,int tile,Country attacker,Army? routed=null)
    {
        int best=0;double score=double.PositiveInfinity;
        foreach(int n in Map[tile].Adjacent)
        {
            var host=Controller(n);
            if(host!=side && !SharesDefence(side,host,attacker,n))continue;
            double weight=(host==side?0:22)+Distance(side.Capital,n)-Map[n].Value*9-R(n).Rail*4;
            // Prefer an exit whose supply route will survive losing the
            // current field. Spread withdrawing columns across usable roads.
            var distances=Network(side);
            var routes=_routesByNation[side.Index]!;
            if(!double.IsFinite(distances[n]))weight+=540;
            else
            {
                for(int next=n;next is >0 and <BySea;next=routes.Parent[next])
                    if(next==tile){weight+=315;break;}
                double present=0;
                foreach(var u in side.Armies)
                    if(u.At==n || u.To==n)present+=u.Divisions*u.Demand;
                weight+=Math.Min(310,148*present/Handling(side,n,routes.Parent[n]));
                weight+=R(n).Damage*45;
            }
            double screen=ExitScreen(side,attacker,n);
            var (edges,outlets,rear,breach)=ReceivingGround(side,attacker,tile,n);
            weight+=RoadCost(tile,n)*.35-screen*92+edges*27;
            // A crowded safe road is better than an undefended cul-de-sac.
            // A force that can cover a flank buys a little more latitude.
            if(outlets==0)weight+=Map[n].Port?140:460;
            else if(rear==0)weight+=128;
            else if(rear>1)weight-=32;
            int hours=0;
            if(routed!=null)hours=WithdrawalHours(side,routed,n,true);
            else foreach(var u in side.Armies)
                if(u.At==tile && !u.Afloat && !u.Withdrawing(D))
                    hours=Math.Max(hours,WithdrawalHours(side,u,n,false));
            weight+=Math.Min(235,Math.Max(0,hours-24)*(1-.54*screen));
            if(Pinned(n))weight+=breach is {} eta && eta<=hours?610:245;
            if(weight>=score)continue;
            best=n;score=weight;
        }
        return best;
    }

    private void Withdraw(Engagement e,Country side,Army unit,int exit,bool forced)
    {
        var enemy=C(e.Attacker);
        var current=e.Troops.Find(t=>t.Unit==unit.Id && t.Left<0);
        if(current!=null){current.Left=D;e.Reassemble=true;}
        if(exit==0)
        {
            if(forced && Map[unit.At].Port && SeaExit(side,unit.At,0,[unit]) is {Available:true} lift)
            {
                DepartUnderFire(e,side,unit,lift,true);return;
            }
            double lost=unit.Men;
            e.Prisoners+=(int)Math.Round(lost);
            PrisonerReturn(enemy,side,unit.At,(int)Math.Round(lost),unit.Name,e);
            if(Conflict(side.Tag,enemy.Tag) is {} war)BookLoss(war,side,lost);
            ReleaseCraft(side,unit);
            if(side.Ledger.Recording)side.Ledger.Combat+=IssuedEquipment(unit);
            side.Armies.Remove(unit);
            CargoChanged(side);
            return;
        }
        StartWithdrawal(e,side,unit,exit,forced);
        e.Withdrawal+=unit.Divisions;
    }

    public Result BreakOff(Country c,int tile,int destination=0)
    {
        var e=S.Battles.Find(b=>b.To==tile && b.Involves(c.Tag));
        if(e==null)return Result.No("指定地块没有本国参与的战斗");
        if(e.Attacker==c.Tag)
        {
            foreach(var u in c.Armies.Where(a=>!a.Withdrawing(D) &&
                (e.Attacking(a.Id) || a.Order is "attack" or "support" && a.Objective==tile)))
            {
                ManualOrder(u);u.Order="hold";u.RestUntil=D+2;
            }
            Record(e,"cancel","主动停止进攻");
            return Result.Yes("已停止进攻，部队留在出发地整顿");
        }
        var defenders=c.Armies.Where(u=>!u.Afloat && !u.Withdrawing(D) && u.At==tile).ToArray();
        if(defenders.Length==0)return Result.No("该地没有可撤出的本国守军");
        int exit=destination==0?SafeExit(c,tile,C(e.Attacker)):destination;
        if(Map[tile].Port && (exit==0 || exit>0 && exit<Map.Length && Map[exit].Port && !Map[tile].Adjacent.Contains(exit)))
            return SailOut(e,c,defenders,destination);
        if(exit<=0 || exit>=Map.Length || !Friendly(c,exit) || destination!=0 &&
            (!Map[tile].Adjacent.Contains(exit) || !HostileBase(c,C(e.Attacker),exit)))
            return Result.No("找不到安全的相邻撤退地块");
        foreach(var u in defenders)Withdraw(e,c,u,exit,false);
        RetireOrders();
        return Result.Yes($"{defenders.Sum(u=>u.Divisions)} 师从{At(tile)}撤向{At(exit)}，预计 {AtHour(defenders.Max(u=>u.ArrivesAt))} 全部抵达，{Format(defenders.Max(u=>u.RegroupUntil))} 整编完毕");
    }
}

