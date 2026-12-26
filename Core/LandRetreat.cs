using static IronFront.Core.Catalog;
using System.Text.Json.Serialization;
namespace IronFront.Core;

// A field report keeps the outcome even when the column no longer exists.
// Losses after the firefight have a separate ledger from Engagement.DailyLog.
public class WithdrawalLog
{
    public int Unit,From,To,Start,Arrival,Gather,Pursuer,Caught,Diverted,Prisoners;
    public int StartHour,ArrivalHour,CaughtHour,HaltedAt=-1;
    [JsonIgnore] public int ResolvedAt=>HaltedAt<0?ArrivesAt:HaltedAt;
    [JsonIgnore] public string Status=>Outcome switch
    {
        "arrived"=>"抵达","cutoff"=>"退路被截","returned"=>"遣返",
        "interned"=>"停战扣押","disarmed"=>"解除武装","disbanded"=>"撤编",_=>"预计抵达"
    };
    [JsonIgnore] public int StartedAt=>Start*24+StartHour;
    [JsonIgnore] public int ArrivesAt=>Arrival*24+ArrivalHour;
    [JsonIgnore] public int CaughtAt=>Caught*24+CaughtHour;
    public string Tag="",Outcome="marching";
    public List<int> Via=[];
    public bool Forced;
    public double Cover,Losses;
    public GearLoss Materiel;
}

public sealed class LandRetreat : WithdrawalLog
{
    public int Battle,PursuitDay,PursuitHour;
    [JsonIgnore] public int PursuitAt=>PursuitDay*24+PursuitHour;
    public string Enemy="";
    public double Road,Screen=-1;
}

public sealed partial class Engagement
{
    public List<WithdrawalLog> Retreats=[];
    public int Rearguard,RoadColumns;
    // A withdrawing force on the same edge slows overtaking. It is not
    // available to defend the receiving tile or draw ammunition there.
    public double RoadDelay;
    public double RearDelay;
}

public sealed partial class Army
{
    public LandRetreat? Retreat;
    public int RegroupUntil,LastPursuit=-1;
    public bool Regrouping(int day)=>Retreat==null && day<RegroupUntil;
    public bool Withdrawing(int day)=>Retreat!=null || day<RegroupUntil;
}

public sealed record LandExit(int From,int To,int Divisions,int Days,int Gather,double Cover,
    bool Pinned,int Edges,int Stocks)
{
    public int Hours {get;init;}
    public int ArrivalAt {get;init;}
    public int Outlets {get;init;}
    public int RearOutlets {get;init;}
    public int? BreachHours {get;init;}
    public bool Late=>BreachHours is {} eta && eta<=Hours;
    public string Outlook=>Late?$"或在 {BreachHours} 时内失守":
        Pinned?"接收地交火中":Outlets==0?"没有后续陆路":
        RearOutlets==0?$"仅 {Outlets} 条前沿出路":$"后路 {Outlets} 条 · 纵深 {RearOutlets} 条";
    public string Summary=>$"{Map[From].Name} → {Map[To].Name}   {Divisions} 师   约 {Elapsed(Hours)} 抵达   再整编 {Gather} 天   掩护 {Cover:P0}"+
        "   "+Outlook+(Edges>0?$"   接收地毗邻 {Edges} 处敌区":"")+
        (BreachHours is {} span?$"   按当前推进速度，约 {span} 小时后敌军可能抵达":"")+
        (Stocks<Days?$"   最少仅携粮 {Stocks} 天":"");
}

public sealed partial class Simulation
{
    // Only troops already at the receiving position can screen a road.
    // Own units and allied co-belligerents protect one another.
    private double ExitScreen(Country side,Country enemy,int exit)
    {
        double strength=0;
        foreach(var tag in enemy.Rivals)
        {
            var host=C(tag);
            if(host!=side && !SharesDefence(side,host,enemy,exit) && !SharesDefence(host,side,enemy,exit))continue;
            foreach(var u in host.Armies)
            {
                if(u.At!=exit || u.To!=0 || u.Route.Count>0 || u.Withdrawing(D) || u.Afloat ||
                    u.Org<.2 || u.Strength<.2 || u.Order is "attack" or "support" or "land" || InAction(u.Id))continue;
                strength+=u.Divisions*u.Strength*u.Org*u.Usable*(.6+.4*u.Supply)*
                    (1+.4*u.Dig+(u.Duty is "screen" or "guard"?.22:0));
            }
        }
        return Limit(strength/3.5)*(Pinned(exit)?.4:1);
    }

    private (int hours,int gather,double cover,double screen) ExitTerms(Engagement e,Country side,Army u,int to,bool forced)
    {
        double screen=ExitScreen(side,C(e.Attacker),to);
        double cover=Limit((forced?.04:.17)+.13*u.Dig+.12*u.Org+.09*u.Experience+
            .41*screen+(e.Garrison.Tactic switch {"elastic"=>.10,"screen" when e.Directions>1=>.08,_=>0})+
            .12*(Map[to].Difficulty-1)-
            .05*Math.Max(0,e.Directions-1)-(Pinned(to)?.13:0),0,.92);
        bool rallied=Commander(side,u)?.Using("rally",D)==true;
        int gather=Math.Clamp((forced?4:2)+(u.Org<.22?1:0)+(u.Supply<.42?1:0)-
            (cover>=.55?1:0)-(rallied?1:0),1,6);
        return (WithdrawalHours(side,u,to,forced),gather,cover,screen);
    }

    private double ColumnPace(Country side,Army u,int to)
    {
        double fuel=u.Type is "armor" or "motor"?.52+.48*FuelReadiness(side,7):1;
        return Pace(side,u,to)*fuel*WeatherFactor(side,to);
    }

    private int WithdrawalHours(Country side,Army u,int to,bool forced)
    {
        double pace=ColumnPace(side,u,to)*(forced?.73:.94)*(.84+.16*u.Org);
        return (int)Math.Ceiling(Math.Clamp(24*RoadCost(u.At,to)/pace,24,95*24));
    }

    // Judge the next move as if the abandoned tile had already fallen.
    // Only map control and a friendly position's current battle reports are
    // known. A quiet continuation cannot be inferred from unseen units.
    private (int edges,int exits,int rear,int? hours) ReceivingGround(Country side,Country enemy,int from,int to)
    {
        int edges=0,exits=0,rear=0;
        foreach(int next in Map[to].Adjacent)
        {
            if(next==from)continue;
            var host=Controller(next);
            if(side.Hostile(host.Tag)){edges++;continue;}
            if(host!=side && !SharesDefence(side,host,enemy,next) || Pinned(next))continue;
            exits++;
            bool exposed=false;
            foreach(int flank in Map[next].Adjacent)
                if(flank==from || side.Hostile(_holder[flank].Tag)){exposed=true;break;}
            if(!exposed)rear++;
        }
        int? hours=null;
        foreach(var battle in S.Battles)
        {
            if(battle.To!=to || !side.Hostile(battle.Attacker) || battle.LastChange<=.001)continue;
            // Express the reported daily rate in hours. Do not forecast an
            // earlier occupation than the battle's own minimum duration.
            int travel=(int)Math.Ceiling((1-battle.Progress)*24/battle.LastChange);
            hours=Math.Max(1,Math.Max(travel,battle.BeganAt+MinimumContact(battle)-TotalHours));
            break;
        }
        return (edges,exits,rear,hours);
    }

    public LandExit? InspectRetreat(Country side,int from,int to=0)
    {
        var battle=S.Battles.Find(b=>b.To==from && b.Attacker!=side.Tag && b.Involves(side.Tag));
        if(battle==null)return null;
        var enemy=C(battle.Attacker);
        if(to==0)to=SafeExit(side,from,enemy);
        if(to<=0 || to>=Map.Length || !Map[from].Adjacent.Contains(to) || !HostileBase(side,enemy,to))return null;
        int count=0,hours=0,ready=0,stocks=int.MaxValue;
        double cover=0;
        foreach(var u in side.Armies)
        {
            if(u.At!=from || u.Afloat || u.Withdrawing(D))continue;
            var terms=ExitTerms(battle,side,u,to,false);
            hours=Math.Max(hours,terms.hours);
            ready=Math.Max(ready,(TotalHours+terms.hours)/24+terms.gather);
            cover+=terms.cover*u.Divisions;count+=u.Divisions;
            stocks=Math.Min(stocks,(int)(u.Stocks*.96/ConsumptionRate(side,u)));
        }
        var (edges,outlets,rear,breach)=ReceivingGround(side,enemy,from,to);
        int eta=TotalHours+hours;
        return count==0?null:new LandExit(from,to,count,(hours+23)/24,ready-eta/24,cover/count,Pinned(to),edges,stocks)
            {Hours=hours,ArrivalAt=eta,Outlets=outlets,RearOutlets=rear,BreachHours=breach};
    }

    private void StartWithdrawal(Engagement e,Country side,Army u,int to,bool forced)
    {
        var (hours,gather,cover,screen)=ExitTerms(e,side,u,to,forced);
        int eta=TotalHours+hours;
        var r=new LandRetreat{Unit=u.Id,Tag=side.Tag,Battle=e.Id,Enemy=e.Attacker,Forced=forced,
            From=u.At,To=to,Start=D,StartHour=Hour,Arrival=eta/24,ArrivalHour=eta%24,
            Gather=gather,Cover=cover,Screen=screen,Road=RoadCost(u.At,to)};
        ResetOrder(u);
        u.Order="hold";u.Prepared=u.Dig=0;u.Theatre=e.Attacker;
        u.Org=Limit(u.Org-(forced?.23:.08)*(1-.55*cover),.04,1);
        u.Stocks*=1-(forced?.24:.04)*(1-cover);
        r.Materiel=DamageKit(side,u,1,(forced?.023:.003)*(1-cover));
        u.Issued=0;u.Distance=40000;u.Supply=ReadyRations(u,0);
        SetRetreatLeg(u,r);
        CargoChanged(side);
        e.Retreats.Add(r);
    }

    private void SetRetreatLeg(Army u,LandRetreat r)
    {
        u.Retreat=r;
        _nextWithdrawalCheck=Math.Min(_nextWithdrawalCheck,r.ArrivesAt);
        u.From=u.At;u.To=r.To;u.Route=[r.To];
        u.Depart=u.LastRetreat=u.LastMoved=D;u.Arrive=r.Arrival;u.DepartHour=Hour;u.ArriveHour=r.ArrivalHour;
        // Regrouping remains a staff check on the morning roll.
        u.RestUntil=u.RegroupUntil=r.Arrival+r.Gather;
    }

    private void UpdateWithdrawal(LandRetreat r)
    {
        // A saved army and its report are independent objects after loading.
        // Match a particular departure even if the same unit retreated twice.
        var e=S.Battles.Find(b=>b.Id==r.Battle)??S.BattleReports.Find(b=>b.Id==r.Battle);
        if(e==null)return; // The rolling archive may have expired.
        int i=e.Retreats.FindIndex(x=>x.Unit==r.Unit && x.StartedAt==r.StartedAt);
        if(i>=0)e.Retreats[i]=r;
    }

    private void CloseColumn(Army u,string disposition="disbanded")
    {
        if(u.Retreat is not {} r)return;
        r.Outcome=disposition;r.HaltedAt=TotalHours;
        if(r.Caught==0)r.Pursuer=0;
        UpdateWithdrawal(r);
    }

    private void ConsumeRetreatRations(Country side,Army u)
    {
        u.Issued=0;
        u.Stocks=Math.Max(0,u.Stocks-ConsumptionRate(side,u));
        u.Supply=ReadyRations(u,0);
        if(u.Supply>=.4)return;
        var r=u.Retreat!;
        u.Org=Limit(u.Org-.012,.04,1);
        if(Conflict(side.Tag,r.Enemy) is not {} w)return;
        RetreatLoss(w,side,u,r,(.4-u.Supply)*.0015);
        UpdateWithdrawal(r);
    }

    private void RetreatLoss(War w,Country side,Army u,LandRetreat r,double rate)
    {
        if(S.ProtectGround && side.Tag==S.Player)return;
        double loss=u.Men*rate;
        u.Strength*=1-rate;r.Losses+=loss;
        r.Materiel+=DamageKit(side,u,1,1.45*rate);
        BookLoss(w,side,loss);
    }

    // One detachment may follow the most exposed column for a day. It
    // cannot take another tile. Prior head start is measured in road km,
    // with a small allowance for the length of a strung-out rearguard.
    private double Chase(Country side,Army point,Army fleeing,LandRetreat r,int stamp)
    {
        if(point.Stance=="cautious" || point.Strength<.38 || point.Org<.36 || point.Usable<.5 ||
            point.Supply<.49 || point.Type is "armor" or "motor" && FuelReadiness(side,5)<.36)return 0;
        double speed=ColumnPace(side,point,r.To)*(point.Stance=="rapid"?1.14:.94);
        double reach=Math.Min(75,speed);
        double tail=Math.Min(11,fleeing.Divisions*1.7+2)*(1-r.Cover);
        double gap=r.Road*(stamp-r.StartedAt)/(r.ArrivesAt-r.StartedAt)-tail;
        if(reach<=gap)return 0;
        double penetration=Limit((reach-gap)/Math.Max(10,reach));
        double force=Limit(point.Men/Math.Max(1,fleeing.Men),.08,1.5);
        return (.26+.74*penetration)*(1-r.Cover)*force*(r.Forced?1:.46);
    }

    private void Pursue(Engagement e,Country side)
    {
        if(e.Retreats.Count==0 || side.Posture is "hold" or "cautious")return;
        Army? point=null;LandRetreat? column=null;
        double high=0;
        foreach(var entry in e.Retreats)
        {
            if(entry.Outcome!="marching" || entry.Diverted>0 || entry.ArrivesAt<TotalHours+24)continue;
            var unit=C(entry.Tag).Armies.Find(u=>u.Id==entry.Unit);
            if(unit?.Retreat is not {} r || r.Battle!=e.Id || r.StartedAt!=entry.StartedAt)continue;
            foreach(var item in _assault)
            {
                var u=item.Army;
                if(item.Role=="support" || u.At!=e.To || u.RestUntil>D+2 || u.LastPursuit>=D)continue;
                double risk=Chase(side,u,unit,r,TotalHours+24);
                if(risk<=high)continue;
                high=risk;column=r;point=u;
            }
        }
        if(point==null || column==null)return;
        column.Pursuer=point.Id;column.PursuitDay=D+1;column.PursuitHour=Hour;
        _nextWithdrawalCheck=Math.Min(_nextWithdrawalCheck,column.PursuitAt);
        UpdateWithdrawal(column);
    }

    private void ResolvePursuit(Country side,Army u,LandRetreat r)
    {
        var enemy=C(r.Enemy);
        var point=enemy.Armies.Find(a=>a.Id==r.Pursuer);
        r.PursuitDay=r.PursuitHour=0;
        if(r.Screen>=0)
        {
            // A promised guard may have departed or come under fire.
            double present=CanReceive(side,enemy,r.To)?ExitScreen(side,enemy,r.To):0;
            r.Cover=Limit(r.Cover+.41*(present-r.Screen),0,.92);
            r.Screen=present;
        }
        double pressure=0;
        if(point!=null && point.At==r.From && point.To==0 && point.Route.Count==0 && point.LastPursuit<D &&
            point.LastCombat<D && !point.Withdrawing(D) && point.Order is not ("attack" or "support" or "land") &&
            enemy.Posture is not ("hold" or "cautious") && !InAction(point.Id) && !Pinned(r.From) &&
            HostileBase(enemy,side,r.From))
            pressure=Chase(enemy,point,u,r,TotalHours);
        if(pressure>0 && Conflict(enemy.Tag,side.Tag) is {} w)
        {
            point!.LastCombat=point.LastPursuit=D;
            point.Org=Limit(point.Org-.022);point.Prepared=Limit(point.Prepared-.03);
            double fuel=point.Divisions*(point.Needs.Tanks*point.ArmorFleet*.0031+
                point.Needs.Trucks*point.MotorPool*.00085);
            enemy.Fuel=Math.Max(0,enemy.Fuel-fuel);
            point.RestUntil=Math.Max(point.RestUntil,D+1);
            r.Caught=D;r.CaughtHour=Hour;
            u.Org=Limit(u.Org-.115*pressure,.04,1);
            u.Stocks*=1-.17*pressure;u.Supply=ReadyRations(u,0);
            RetreatLoss(w,side,u,r,.034*pressure);
        }
        else r.Pursuer=0;
        UpdateWithdrawal(r);
    }

    // Only a due arrival or an intercept can change a road column
    // between daily logistics checks. Rebuild from the active columns on
    // the first watch after loading a campaign or publishing a new state.
    private int _nextWithdrawalCheck;
    private void ProcessWithdrawals()
    {
        if(TotalHours<_nextWithdrawalCheck)return;
        _nextWithdrawalCheck=int.MaxValue;
        foreach(var side in S.Countries.Values)if(side.Active)
        for(int k=side.Armies.Count-1;k>=0;k--)
        {
            var unit=side.Armies[k];
            if(unit.Retreat is not {} r)continue;
            if(r.PursuitAt==TotalHours)ResolvePursuit(side,unit,r);
            if(unit.ArrivesAt>TotalHours)
            {
                _nextWithdrawalCheck=Math.Min(_nextWithdrawalCheck,r.PursuitDay>0?r.PursuitAt:unit.ArrivesAt);
                continue;
            }
            var enemy=C(r.Enemy);
            if(CanReceive(side,enemy,r.To))
            {
                r.Outcome="arrived";unit.Retreat=null;
                Rebase(side,unit,r.To,"retreat");
                unit.Order=AI(side)?"auto":"hold";
            }
            else BlockedExit(side,unit,r,enemy);
            UpdateWithdrawal(r);
        }
    }

    private bool CanReceive(Country side,Country enemy,int tile)=>side.Hostile(enemy.Tag)?
        HostileBase(side,enemy,tile):Friendly(side,tile);

    private void BlockedExit(Country side,Army u,LandRetreat r,Country enemy)
    {
        // At the closed end of the road the column can double back, or
        // turn onto an open flank shared by BOTH ends. Never pathfind
        // through the enemy position to reach a remote friendly enclave.
        int start=u.At,blocked=r.To;
        if(r.Via.Count==0 && r.Diverted!=0)r.Via.Add(r.Diverted);
        // A second interception need not mean surrender. Re-check the
        // shared flank after every leg, but never repeat a directed road.
        bool Open(int next)
        {
            if(!CanReceive(side,enemy,next))return false;
            int at=r.From;
            foreach(int via in r.Via)
            {
                if(at==blocked && via==next)return false;
                at=via;
            }
            return true;
        }
        int exit=Open(start)?start:0;
        if(exit==0)
        {
            exit=Map[start].Adjacent.Where(i=>Map[blocked].Adjacent.Contains(i) && Open(i))
                .MinByOrDefault(i=>RoadCost(blocked,i)+(Pinned(i)?350:0)-70*ExitScreen(side,enemy,i));
        }
        if(exit>0)
        {
            r.Via.Add(blocked);r.Diverted=blocked;r.To=exit;
            u.At=blocked; // Edge of the tile, in transit only.
            r.Road=RoadCost(blocked,exit);
            int eta=TotalHours+WithdrawalHours(side,u,exit,true);
            r.Arrival=eta/24;r.ArrivalHour=eta%24;
            r.Gather=Math.Max(4,r.Gather);r.Cover*=.5;
            u.Org=Limit(u.Org-.09,.04,1);
            SetRetreatLeg(u,r);
            if(Conflict(side.Tag,enemy.Tag) is {} war)RetreatLoss(war,side,u,r,.009*(1-r.Cover));
            return;
        }
        var captor=Controller(blocked);
        var conflict=Conflict(side.Tag,captor.Tag);
        if(conflict==null)
        {
            captor=Controller(start);
            conflict=Conflict(side.Tag,captor.Tag);
        }
        u.Retreat=null;
        if(conflict==null)
        {
            // Passage ended peacefully. Use the ordinary repatriation
            // procedure, never book prisoners to a closed war.
            r.Outcome="returned";
            ResetOrder(u);ReturnForce(side,u);
            if(!AI(side))u.Order="hold";
            return;
        }
        r.Outcome="cutoff";r.Prisoners=(int)Math.Round(u.Men);
        BookLoss(conflict,side,u.Men);
        r.Materiel+=DamageKit(side,u,1,2);
        side.Armies.Remove(u);CargoChanged(side);
        PrisonerReturn(captor,side,blocked,r.Prisoners,u.Name,null);
    }

    private void CoverRetreat(Engagement e,Country side)
    {
        // Give the staff a chance to leave while it still has cohesion.
        // A key junction or a defended home city warrants a longer stand.
        if(!AI(side) || side.Capital==e.To || e.LastChange<.025 || e.Forecast<.59 ||
            e.Garrison.Org>.39 || e.Garrison.Divisions==0)return;
        double threshold=ValuablePost(e.To)?.78:.54;
        if(side.Posture=="hold")threshold+=.1;
        if(e.Progress<threshold)return;
        var units=side.Armies.Where(u=>u.At==e.To && !u.Afloat && !u.Withdrawing(D)).ToArray();
        if(units.Length==0 || units.Any(u=>u.Order!="auto") || units.Average(u=>u.Org)>.44)return;
        if(InspectRetreat(side,e.To) is not {Pinned:false} route)return;
        if(route.Edges>1 && route.Cover<.25)return;
        BreakOff(side,e.To,route.To);
    }
}
