using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed record SupplyFlight(string Home,int From,int To,int Depart,int Return,int Cargo,int Planes,int Fuel);
public sealed record AirliftOffer(string Block,SupplyFlight? Flight)
{
    public bool Available=>Block=="" && Flight!=null;
}

public sealed partial class Simulation
{
    // Reserve airframes and crews while the detachment is away. The order
    // consumes equipment on dispatch and never refills an overrun cache.
    private const int DropCargo=240,DropPlanes=12,DropCost=12;
    private bool AgainstOccupation(Country donor,ResistanceMovement m)=>
        donor.Active && !OccupationalAuthority(m,donor) && !donor.Hostile(m.Home) &&
        m.Participants.Any(donor.Hostile);

    private bool DropZone(ResistanceMovement m,Country donor,int i)
    {
        if(!UnderOccupation(m,i) || R(i).Resistance<13 || Pinned(i))return false;
        var host=Controller(i);
        if(!donor.Hostile(host.Tag) && (host.Overlord=="" || !donor.Hostile(host.Overlord)))return false;
        return !host.Armies.Any(u=>u.At==i && Stationed(u,i));
    }

    public AirliftOffer PlanDrop(Country donor,string home)
    {
        static AirliftOffer Stop(string reason)=>new(reason,null);
        if(!S.Resistance.TryGetValue(home,out var m) || C(home).Active || m.People<250 || m.Hideout==0 || m.Weapons>1000000-DropCargo)
            return Stop("没有可联络的当地组织");
        if(!AgainstOccupation(donor,m))return Stop("须与占领方交战");
        if(donor.Drop!=null)return Stop("另有空运队正在执行任务");
        if(m.LastDrop>=0 && D-m.LastDrop<42 || S.Countries.Values.Any(s=>s.Drop?.Home==home))
            return Stop("当地仍在转运上一批物资");
        if(donor.Power<DropCost || donor.Guns<DropCargo)return Stop("需 12 政治点和 240 单位步兵装备");
        if(ReadyPlanes(donor)-donor.Wings.Sum(w=>w.Size)<DropPlanes)return Stop("需要 12 架未分配的可用飞机及机组");
        int radius=Reach(donor,"bomb");
        var bases=Lands(donor.Tag).Where(i=>R(i).Airfield>0 && !Pinned(i) && AvailableRoom(donor,i)>=DropPlanes &&
            R(i).Damage<.52 && SupplyAt(donor,i)>.35).ToArray();
        int airfield=0,zone=0;
        double best=double.PositiveInfinity;
        foreach(int i in Origins[home])
        {
            if(!DropZone(m,donor,i))continue;
            foreach(int from in bases)
            {
                double km=Distance(from,i);
                if(km>radius)continue;
                double score=km*.28+Distance(m.Hideout,i)*.41-R(i).Resistance*4+(i==m.Hideout?-90:0);
                if(score>=best)continue;
                best=score;airfield=from;zone=i;
            }
        }
        if(zone==0)return Stop($"需要补给充足的机场，航程内须有接收地（半径 {radius} 千米）");
        double range=Distance(airfield,zone);
        int fuel=(int)Math.Ceiling(6+range*.013);
        if(donor.Fuel<fuel)return Stop($"本次往返需要 {fuel} 燃料");
        return new("",new(home,airfield,zone,D,D+(range>950?4:3),DropCargo,DropPlanes,fuel));
    }

    public Result SupportResistance(Country donor,string home)
    {
        var offer=PlanDrop(donor,home);
        if(!offer.Available)return Result.No(offer.Block);
        var flight=offer.Flight!;
        donor.Guns-=flight.Cargo;donor.Fuel-=flight.Fuel;
        donor.Power-=DropCost;donor.Drop=flight;
        if(donor.Ledger.Recording)donor.Ledger.Outward+=new EquipmentLot(Guns:flight.Cargo);
        ResetAir(donor);S.Revision++;
        return Result.Yes($"{At(flight.From)} → {Name(home)}，{flight.Planes} 架飞机预计 {Format(flight.Return)} 返回");
    }

    private void ResolveDrop(Country side,SupplyFlight flight)
    {
        if(!side.Active){side.Drop=null;return;}
        string Deliver()
        {
            if(!S.Resistance.TryGetValue(flight.Home,out var m) || C(flight.Home).Active ||
                !AgainstOccupation(side,m))return "当地政局或交战关系改变";
            if(Controller(flight.From)!=side || Pinned(flight.From) || RunwayCapacity(side,flight.From)<flight.Planes ||
                Math.Min(side.Aircraft,side.Crews)<flight.Planes)return "机场或运输分队已无法完成任务";
            if(!DropZone(m,side,flight.To))return "接收点已有守军或交战，未能完成交付";
            var enemy=Controller(flight.To);
            double opposition=AirCover(enemy,flight.To).Power;
            double escort=AirCover(side,flight.To).Power;
            double weather=FlyingWeather(Weather(flight.To));
            double integrity=(.79+.21*weather)/(1+.45*opposition/(100+escort)+.095*R(flight.To).Flak);
            int recovered=(int)Math.Floor(flight.Cargo*Limit(integrity,0,.98));
            if(recovered==0)return "接收人员未能收回物资";
            m.Received+=recovered;m.Weapons+=recovered;m.LastDrop=D;
            m.Organization=Limit(m.Organization+recovered*.028,0,100);
            m.Sponsor=side.Tag;
            Report("airparcel",side.Tag,m.Home,Capitals[m.Home],$"实际签收步兵装备 {recovered} 单位。");
            return "";
        }
        string reason=Deliver();
        side.Drop=null;ResetAir(side);S.Revision++;
        if(reason!="")Report("airmiss",side.Tag,flight.Home,Capitals[flight.Home],reason+"。");
    }

    private void ResistanceFlights()
    {
        if(S.Exercise!=null)return;
        foreach(var donor in S.Countries.Values)
        {
            if(donor.Drop is {} sortie && sortie.Return<=D)ResolveDrop(donor,sortie);
            if(!AI(donor) || !donor.Active || donor.Drop!=null || !donor.AtWar || !Every(donor,35) ||
                donor.VictoryLoss>.13 || donor.Supply<.53 || donor.Fuel<Math.Max(120,donor.Consumption*20) ||
                donor.Power<64 || donor.Guns<Math.Max(3500,donor.Divisions*82) || donor.Aircraft<72)continue;
            var choices=S.Resistance.Values.Where(m=>m.Hideout!=0 && m.Weapons<m.People/4 && AgainstOccupation(donor,m))
                .OrderByDescending(m=>m.Organization+R(m.Hideout).Resistance+Math.Min(30,m.Actions*5)-
                    Distance(donor.Capital,m.Hideout)*.0035);
            foreach(var network in choices)
                if(SupportResistance(donor,network.Home).Ok)break;
        }
    }
}
