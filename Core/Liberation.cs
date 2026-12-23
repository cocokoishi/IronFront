using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed record ReturnMandate(string Block,int At,int[] Territory,int Soldiers,int Rifles)
{
    public bool Available=>Block=="" && Territory.Length>0;
}

public sealed partial class Simulation
{
    private const int ReturnCost=24;

    // Only connected, secured territory actually controlled by the sponsor
    // can change hands. Another occupier, a collaborator, a distant exclave
    // or a district whose title has changed is never part of this transfer.
    public ReturnMandate Recovery(Country sponsor,string tag)
    {
        int seat=Capitals.GetValueOrDefault(tag);
        ReturnMandate Stop(string why)=>new(why,seat,[],0,0);
        if(!S.Resistance.TryGetValue(tag,out var m) || seat==0 || !C(tag).Occupied || C(tag).Active)
            return Stop("没有等待恢复的本地政府");
        if(!sponsor.Active || sponsor.Hostile(tag) || sponsor.Overlord!="" || OccupationalAuthority(m,sponsor) ||
            !m.Participants.Any(enemy=>sponsor.Hostile(enemy) || C(enemy).Defeated && C(enemy).DefeatedDay>=m.Formed))
            return Stop("需由对占领方作战或击退占领方的独立政府发起");
        if(Controller(seat)!=sponsor || R(seat).Owner!=tag || Pinned(seat))
            return Stop("须实际收复并守住"+At(seat));
        if(sponsor.Capital==seat || !sponsor.Armies.Any(u=>Stationed(u,seat)) ||
            !double.IsFinite(TransitKm(sponsor,seat)) || SupplyAt(sponsor,seat)<.25)
            return Stop("首都需要已有驻军及畅通的补给线");
        if(sponsor.Power<ReturnCost)return Stop("需要 24 政治点");
        if(m.Organization<22 || m.People<2800 || m.Weapons<545)
            return Stop("本地组织需要 22 协调度、2,800 人和 545 单位装备");
        var zone=new HashSet<int>{seat};
        var q=new Queue<int>();q.Enqueue(seat);
        while(q.TryDequeue(out int i))
            foreach(int n in Map[i].Adjacent)
                if(!zone.Contains(n) && Controller(n)==sponsor && Map[n].Tag==tag &&
                    R(n).Owner==tag && !Pinned(n) && zone.Add(n))q.Enqueue(n);
        if(zone.Count<Math.Min(4,Origins[tag].Length) || zone.Count>=Lands(sponsor.Tag).Count || zone.Contains(sponsor.Capital))
            return Stop("需要连通的首都周边地区，且不得移交本国指挥部");
        // Staff the unit from the recovered pool. A shortfall leaves the
        // militia below establishment and cannot be counted twice as reserves.
        int size=Army.Size("militia"),guns=Divisions["militia"].Guns;
        int people=Math.Min(size,Math.Min(m.People,(int)((long)m.Weapons*size/guns)));
        return new("",seat,zone.Order().ToArray(),people,(int)Math.Ceiling((double)people*guns/size));
    }

    public Result RestoreGovernment(Country liberator,string tag)
    {
        var offer=Recovery(liberator,tag);
        if(!offer.Available)return Result.No(offer.Block);
        var movement=S.Resistance[tag];var local=C(tag);
        liberator.Power-=ReturnCost;
        local.Exists=true;local.Occupied=false;local.Defeated=false;local.DefeatedDay=-1;
        local.Auto=S.Player!=tag;
        local.Overlord="";local.Autonomy=100;local.Bloc=liberator.Bloc;
        local.Jurisdiction=offer.Territory;local.Capital=local.OriginalCapital=offer.At;
        local.WartimeSeat=local.Besieged=0;local.IsolationDay=local.CapitalLostDay=-1;
        local.VictoryLoss=local.MaritimeStress=0;local.Aim="";local.Pressure=0;
        local.Guarantees.Clear();local.Decisions.RemoveAll(d=>d.StartsWith("limited/",StringComparison.Ordinal));
        local.Trust[liberator.Tag]=Math.Max(50,local.Opinion(liberator.Tag));
        local.TradeSlots=0;local.Crews=local.Aircraft=local.Convoys=local.Ships=0;
        local.Approaches.Clear();Array.Clear(local.FleetShare);
        local.Mobilized=offer.Soldiers;
        local.Reserves=movement.People-offer.Soldiers;local.Guns=movement.Weapons-offer.Rifles;
        local.Stability=Limit(32+movement.Organization*.27,25,62);
        local.Readiness=Limit(.26+movement.Organization*.004);
        local.NextInitiative=D+42;local.NextPlan=D+14;local.NextReport=D+30;
        local.Home.TrainShare=0;
        foreach(int i in offer.Territory)Transfer(i,tag);
        var cadre=Raise(local,"militia",1,offer.At);
        cadre.Name=At(offer.At)+"地方防卫队";
        cadre.Strength=(double)offer.Soldiers/cadre.Establishment;
        cadre.Rifles=(double)offer.Rifles/cadre.Needs.Guns;
        cadre.Org=.31;cadre.Experience=.12+movement.Organization*.002;
        cadre.Magazine=Math.Min(cadre.DailyRounds*2,local.Ordnance.Stock);
        local.Ordnance.Stock-=cadre.Magazine;
        S.Resistance.Remove(tag);
        if(!Allies(liberator,local))BaseRight(liberator.Tag,tag);
        Assure(liberator.Tag,tag);
        var remaining=Origins[tag].Where(i=>R(i).Owner==tag && Controller(i)!=local)
            .Select(Controller).Distinct().Where(other=>liberator.Hostile(other.Tag) &&
                OccupationalAuthority(movement,other) && MayFight(local,other)).ToArray();
        foreach(var other in remaining)
        {
            OpenWar(local,other,"收复仍有外国驻军的本国领土",false);
            if(!Allies(liberator,local))BaseRight(liberator.Tag,tag,other.Tag);
        }
        ReturnForces(liberator);UpdateIndustry(liberator);UpdateIndustry(local);
        _networks.Clear();_berthDay=-1;S.Revision++;
        Report("returnoffice",liberator.Tag,tag,offer.At,
            $"地方防卫队编入 {offer.Soldiers:N0} 人，余下人员和装备交还地方仓库。",offer.Territory.Length.ToString());
        return Result.Yes($"{local.Name}政府返回{At(offer.At)}，接管 {offer.Territory.Length} 格");
    }

    private void ReviewLiberation()
    {
        if(S.Exercise!=null || D%14!=0 || S.Resistance.Count==0)return;
        foreach(var m in S.Resistance.Values.ToArray())
        {
            int seat=Capitals.GetValueOrDefault(m.Home);
            if(seat==0 || D-R(seat).LastChange<14)continue;
            var side=Controller(seat);
            if(!AI(side) || !side.Active || side.Power<58 || side.VictoryLoss>.12 ||
                side.Opinion(m.Home)<-40 || side.Occupation=="guard" && side.Opinion(m.Home)<10 || !Recovery(side,m.Home).Available)continue;
            RestoreGovernment(side,m.Home);
        }
    }
}
