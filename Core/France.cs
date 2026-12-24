using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    private static bool MetropolitanFrance(int i)=>Map[i].Latitude>=39 && Map[i].Longitude is >=-10 and <=13;
    private static bool SouthernZone(Place p)=>p.Hub is 142 or 143 or 144 or 145 or 146 or 147 or 148 or 149 or 204 or 205 ||
        p.Latitude<46.5 && p.Longitude>.18 && p.Longitude<6.15 || p.Latitude<44.1 && p.Longitude>-.6;
    private static bool FreeFrenchDistrict(int i)=>Map[i].Hub is
        156 or 166 or 170 or 177 or 178 or 191 or 201 or 208 or 220 or 223 or 225 or 226 or 227;

    private bool FrenchCrisis(Country france)
    {
        var ger=C("GER");
        if(!ger.Active || !france.Active || C("VIC").Exists || !france.Hostile("GER") ||
            france.OriginalCapital!=121 || !Held("GER",121) || !Held("FRA",145) ||
            !Lands("FRA").Any(i=>FreeFrenchDistrict(i) && Map[i].IsHub) ||
            RulingParty(ger)!=2 || ger.VictoryLoss>=.22 || ger.Overlord!="")return false;
        // Political collapse is possible before general military defeat,
        // especially if the rail approaches to the capital have fallen.
        return france.VictoryLoss>=.25 || Origins["FRA"].Count(i=>Map[i].IsHub && MetropolitanFrance(i) &&
            Map[i].Value>=4 && Held("GER",i))>=4;
    }

    private (bool Yes,string Why) SeekArmistice(Country f)
    {
        bool refuge=f.WartimeSeat>0 && Controller(f.WartimeSeat)==f && f.Supply>.62;
        double desperation=f.VictoryLoss+(100-f.Stability)*.0012+f.Fatigue*.002+
            Math.Min(.09,Math.Max(0,D-R(121).LastChange)*.006);
        double resolve=.34+(refuge?.058:0)+Math.Max(0,f.Unity-.46)*.28+
            Math.Max(0,f.Support-60)*.0016+(C("ENG").Hostile("GER")?.017:0);
        return (desperation>=resolve,desperation>=resolve?
            $"巴黎已失守，本土胜利点损失 {f.VictoryLoss:P0}，继续抵抗有被完全占领的危险":
            "政府仍有后方据点和动员能力，可以继续抵抗");
    }

    // A second loss of Paris or recovery of the southern seat can restore
    // the possibility of discussions. An explicit refusal remains binding.
    private bool RenewFrenchRequest(DiplomaticNote old)=>old.State==NoteStatus.Lapsed &&
        Math.Max(R(121).LastChange,R(145).LastChange)>=old.Closed && FrenchCrisis(C("FRA"));

    private bool AwaitFrenchTerms(Country france)
    {
        if(!FrenchCrisis(france))return false;
        var file=Note("armistice");
        if(file!=null && !RenewFrenchRequest(file))return file.Pending && D<=file.Due;
        return S.GlobalAI && (AI(france) || Player==france) && D-R(121).LastChange<=18;
    }

    private NegotiatingPosition WesternTerms(Negotiation t)
    {
        var fr=C("FRA");var vic=C("VIC");var ger=C("GER");
        bool returned=Held("FRA",121) && (fr.OriginalCapital==121 || fr.Jurisdiction.Length>0);
        if(t.Key=="armistice")
            return new(FrenchCrisis(fr)?"":"需要巴黎失守、德军实际突破和可供维希与海外抵抗力量接管的地区",
                $"本土胜利点损失 {fr.VictoryLoss:P0}，稳定度 {fr.Stability:0}。",145,[]);
        if(t.Key=="levies")
            return new(Signed("armistice") && returned && !fr.Hostile("VIC") && vic.Overlord=="" &&
                (!ger.Active || ger.VictoryLoss>.15 || !Held("GER",145))?"":"需要法国部队重新控制巴黎并能与维希交换命令",
                "双方将移交实际控制下的行政机构、幸存军队和物资。",121,[]);
        int[] south=Lands(vic.Tag).Where(MetropolitanFrance).ToArray();
        bool landing=vic.Jurisdiction.Any(i=>!MetropolitanFrance(i) && R(i).Control is "ENG" or "USA" or "FRA" &&
            Map[i].Latitude is >22 and <39 && Map[i].Longitude<13 && Map[i].Longitude> -15) ||
            Origins["FRA"].Any(i=>MetropolitanFrance(i) && Map[i].Port && R(i).Control is "FRA" or "ENG" or "USA" &&
                R(i).LastChange>(Note("armistice")?.Closed??D) && D-R(i).LastChange>=7 &&
                Controller(i).Armies.Any(u=>!u.Afloat && u.Strength>.4 && Distance(u.At,i)<175));
        return new(Signed("armistice") && !returned && ger.Hostile("FRA") && MayFight(ger,vic) &&
            Contact(ger,vic) && ger.VictoryLoss<.12 && landing && south.Length>0 && Lands("VIC").Any(i=>!MetropolitanFrance(i) && Map[i].IsHub)?
            "":"需要盟军在法国或北非取得登陆场、空闲德军和维希海外驻地",
            $"仍有 {south.Length} 个南部地块受维希控制。",145,south);
    }

    private void PartitionFrance()
    {
        var fr=C("FRA");var ger=C("GER");var vic=C("VIC");
        var home=Lands("FRA").Where(i=>Map[i].Tag=="FRA").ToArray();
        // A foreign force can continue fighting at its own post. It does
        // not acquire a corridor, arsenal or ownership of the hinterland.
        var guards=Active.Where(c=>c!=fr && c.Hostile("GER") && Allies(fr,c))
            .SelectMany(c=>c.Armies.Where(u=>!u.Afloat && !u.Withdrawing(D) && u.Strength>.1 && Controller(u.At)==fr)
                .Select(u=>(u.At,c,weight:FieldWeight(c,u))))
            .GroupBy(x=>x.At).ToDictionary(g=>g.Key,g=>g.MaxBy(x=>x.weight).c);
        guards.Remove(145);
        var southern=home.Where(i=>!guards.ContainsKey(i) &&
            (MetropolitanFrance(i)?SouthernZone(Map[i]):!FreeFrenchDistrict(i))).ToArray();
        var north=home.Where(i=>MetropolitanFrance(i) && !SouthernZone(Map[i]) && !guards.ContainsKey(i)).ToArray();
        var south=southern.ToHashSet();
        var handed=southern.Concat(north).ToHashSet();
        int freeSeat=home.Where(i=>FreeFrenchDistrict(i) && Map[i].IsHub).MaxBy(i=>i==156?100:Map[i].Value);
        guards.Remove(freeSeat);
        DemobilizeGovernment(fr,false);
        foreach(var battle in S.Battles.Where(e=>handed.Contains(e.To) || handed.Contains(e.From) ||
            (e.Attacker=="FRA" || e.Defender=="FRA") && MetropolitanFrance(e.To)).ToArray())
            Record(battle,"cancel","停战划界，交战中止");
        // Overseas garrisons keep their actual posts. Small formed units
        // may remain in the non-occupied zone. Other mainland formations
        // demobilise or enter captivity, preserving the distinction from KIA.
        int interned=0,disarmed=0,guardsLeft=8;
        foreach(var u in fr.Armies.ToArray())
        {
            if(u.Afloat)continue;
            // A withdrawing corps is still indexed at the road's origin,
            // which may already be occupied. The armistice also covers a
            // column whose receiving post is surrendered on this watch.
            bool onRoad=u.Retreat!=null;
            bool entering=onRoad && handed.Contains(u.To);
            bool cutOff=onRoad && Map[u.At].Tag=="FRA" && Map[u.To].Tag=="FRA" &&
                MetropolitanFrance(u.At) && MetropolitanFrance(u.To) && Controller(u.At)==ger && Controller(u.To)==ger;
            if(!handed.Contains(u.At) && !entering && !cutOff)continue;
            bool inSouth=south.Contains(u.At) || entering && south.Contains(u.To) && Controller(u.At)!=ger;
            CloseColumn(u,inSouth?"disarmed":"interned");
            u.Retreat=null;ReleaseShipping(fr,u);ResetOrder(u);
            fr.Armies.Remove(u);
            fr.Mobilized=Math.Max(0,fr.Mobilized-u.Men);
            if(!onRoad && inSouth && (!MetropolitanFrance(u.At) || u.Divisions<=guardsLeft))
            {
                if(MetropolitanFrance(u.At))guardsLeft-=u.Divisions;
                u.Order="hold";u.Org=Math.Min(.46,u.Org);
                PlaceUnderCommand(vic,u);vic.Armies.Add(u);vic.Mobilized+=u.Men;
            }
            else if(inSouth)disarmed+=(int)Math.Round(u.Men);
            else interned+=(int)Math.Round(u.Men);
        }
        fr.OriginalCapital=fr.Capital=freeSeat;fr.CapitalLostDay=-1;
        fr.VictoryLoss=0;fr.Besieged=0;fr.IsolationDay=-1;fr.Priority=0;fr.AirTarget=0;
        foreach(var entry in guards)
            if(Map[entry.Key].Tag=="FRA")Transfer(entry.Key,entry.Value.Tag);
        foreach(int i in north)Transfer(i,"GER");
        Constitute(vic,fr,fr,145,southern,.67,false,"");
        fr.Jurisdiction=Lands("FRA").Where(i=>FreeFrenchDistrict(i)).ToArray();
        vic.Autonomy=73;vic.SeaMission="reserve";vic.Posture="hold";
        fr.Stability=Limit(fr.Stability+9,22,90);fr.Unity=Math.Max(fr.Unity,.8);
        // Preserve all hulls, dockyards and aircraft. No ships change hands
        // merely because the army in Paris surrendered.
        DivideServices(fr,vic,.72,.65);
        foreach(var u in vic.Armies)u.Order="auto";
        foreach(var u in fr.Armies.Where(u=>!u.Afloat && u.Retreat==null && u.Order=="auto"))ResetOrder(u);
        fr.Building.RemoveAll(job=>Controller(job.At)!=fr);fr.Recruits.RemoveAll(job=>Controller(job.At)!=fr);
        fr.Wings.RemoveAll(wing=>Controller(wing.Home)!=fr);
        foreach(var side in Active)
        {
            if(side==fr || side==vic || side==ger)continue;
            ReturnForces(side);
        }
        RetireOrders();ResetAir(fr);ResetAir(vic);UpdateIndustry(ger);UpdateIndustry(vic);UpdateIndustry(fr);
        _networks.Clear();_berthDay=-1;
        S.Timers["paris/armistice"]=D;
        string forces=fr.Divisions>0?$"继续作战的法军仍有 {fr.Divisions} 个师"+(fr.Ships>=.5?$"和约 {fr.Ships:0} 艘军舰。":"。"):
            fr.Ships>=.5?$"约 {fr.Ships:0} 艘法国军舰仍在海外指挥部辖下。":"";
        var continuation=Report("rallyfrance","FRA","GER",freeSeat,forces);
        string internment=interned>0?$"约 {interned:N0} 名法国军人被扣押。":"";
        string demobilization=disarmed>0?$"南部另有约 {disarmed:N0} 人解除武装。":"";
        Report("armistice","FRA","VIC",145,internment+demobilization+continuation.Text,
            southern.Count(MetropolitanFrance).ToString());
    }

    private static void DivideServices(Country from,Country to,double navy,double air)
    {
        double hulls=from.Ships*navy,convoys=from.Convoys*navy,yards=from.Yards*navy;
        double aircraft=from.Aircraft*air,people=from.Crews*air;
        from.Ships-=hulls;to.Ships+=hulls;from.Convoys-=convoys;to.Convoys+=convoys;from.Yards-=yards;to.Yards+=yards;
        from.Aircraft-=aircraft;to.Aircraft+=aircraft;from.Crews-=people;to.Crews+=people;
    }

    private void OccupySouth()
    {
        var vic=C("VIC");var ger=C("GER");
        int[] land=Lands("VIC").Where(MetropolitanFrance).ToArray();
        int seat=Lands("VIC").Where(i=>!MetropolitanFrance(i) && Map[i].IsHub).MaxBy(i=>i==151?100:Map[i].Value);
        DemobilizeGovernment(vic,false);
        vic.Capital=vic.OriginalCapital=seat;
        foreach(var u in vic.Armies.Where(u=>!u.Afloat && land.Contains(u.At)).ToArray())
        {
            CloseColumn(u);ReleaseShipping(vic,u);vic.Armies.Remove(u);
            vic.Mobilized=Math.Max(0,vic.Mobilized-u.Men);
        }
        Reassign(ger,land,false);
        vic.Jurisdiction=vic.Jurisdiction.Where(i=>!MetropolitanFrance(i)).ToArray();
        RetireOrders();
        Report("anton","GER","VIC",145,"维希的残余机构迁到"+At(seat)+"。",land.Length.ToString());
    }

    private void ReuniteFrance()
    {
        var fr=C("FRA");var vic=C("VIC");
        int[] territory=Lands("VIC").ToArray();
        DemobilizeGovernment(vic,false);
        foreach(var w in Fighting.Where(w=>w.Involves("VIC")).ToArray())EndWar(w,"");
        foreach(var r in S.Agreements.Where(r=>r.A=="VIC" || r.B=="VIC" || r.Kind=="base" && r.Goods=="VIC").ToArray())Cancel(r);
        foreach(var f in S.Battles.Where(e=>e.Involves("VIC")).ToArray())Record(f,"cancel","行政机构重新统一");
        foreach(int i in Origins["FRA"].Concat(vic.Jurisdiction).Distinct())
        {
            if(R(i).Owner==vic.Tag){R(i).Owner=fr.Tag;S.Revision++;}
            if(S.CoreOverrides.TryGetValue(i,out var cores))cores.Remove(vic.Tag);
        }
        foreach(int i in territory)Transfer(i,"FRA");
        foreach(var u in vic.Armies)
        {
            CloseColumn(u);u.Retreat=null;ReleaseShipping(vic,u);ResetOrder(u);
            PlaceUnderCommand(fr,u);fr.Armies.Add(u);
        }
        vic.Armies.Clear();vic.Wings.Clear();vic.Building.Clear();vic.Recruits.Clear();
        fr.Population+=vic.Population;vic.Population=0;
        fr.Reserves+=vic.Reserves;vic.Reserves=0;fr.Mobilized+=vic.Mobilized;vic.Mobilized=0;
        fr.Bank+=vic.Bank;vic.Bank=0;fr.Ordnance.Stock+=vic.Ordnance.Stock;vic.Ordnance.Stock=0;
        foreach(string good in new[]{"guns","trucks","tanks","fuel","steel","coal","rubber"})
        {
            double amount=vic.Stock(good);fr.AddStock(good,amount);vic.AddStock(good,-amount);
        }
        DivideServices(vic,fr,1,1);
        vic.Exists=false;vic.Defeated=true;vic.DefeatedDay=D;vic.Jurisdiction=[];
        S.Choices.RemoveAll(q=>q.Tag=="VIC");S.Orders.RemoveAll(o=>o.Side=="VIC" || o.Target=="VIC");
        foreach(var other in Active){other.Guarantees.Remove("VIC");if(other.Overlord=="VIC")other.Overlord="FRA";}
        fr.OriginalCapital=fr.Capital=121;fr.Jurisdiction=[];fr.VictoryLoss=0;
        ReturnForces(fr);UpdateIndustry(fr);RetireOrders();_networks.Clear();
        if(S.Player=="VIC")Switch("FRA");
        Report("levies","FRA","VIC",121,amount:territory.Length.ToString());
    }
}
