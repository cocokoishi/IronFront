using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    private IEnumerable<Relation> IndochinaGrants()=>S.Agreements.Where(r=>r.Kind=="base" && r.A=="JAP" &&
        r.B is "FRA" or "VIC" && r.Stations.Any(i=>i is 162 or 161));
    private static bool IndochinaPort(int at)=>at>0 && Map[at].Hub is 160 or 161 or 162 or 176 or 180;
    private bool PacificWar()=>new[]{"USA","ENG","INS","HOL","MAL","PHI"}.Any(C("JAP").Hostile);
    private bool HarbourCompromise()=>Signed("modus") && !PacificWar() && !S.Timers.ContainsKey("modus/failed") &&
        (!S.Timers.TryGetValue("modus/cleared",out int day) || D-day<90);

    private void SendGarrison(Country side,int port)
    {
        if(!AI(side) || side.VictoryLoss>.1 || side.SeaAccess<.34 || side.Supply<.42 || Pinned(port) ||
            R(port).Port==0 || !HasStation(side,Controller(port),port) ||
            side.Armies.Any(u=>u.Post==port && u.Duty=="mission" || u.Route.LastOrDefault()==port))return;
        double lift=side.Convoys-MilitaryConvoys(side);
        foreach(var unit in side.Armies.Where(u=>u.Order=="auto" && u.FieldPlan==0 && u.Host=="" &&
            !u.Executing && !InTransit(u) && !u.Regrouping(D) && !InAction(u.Id) && !Pinned(u.At) &&
            (!Posted(u,D) || AtDisposal(u)) && u.RestUntil<=D && u.Org>.44 && u.Strength>.62 && u.Supply>.39 &&
            u.Divisions>=2 && Connected(u.At,side.Capital) && !Mobile(u) &&
            !Map[u.At].Adjacent.Any(i=>side.Hostile(R(i).Control))).OrderBy(u=>Distance(u.At,port)).ThenBy(u=>u.Id))
        {
            var draft=unit.Draft();draft.Divisions=1;
            if(HullsRequired(draft)>lift)continue;
            var path=Route(side,unit.At,port);
            if(path.Count==0 || path.Any(Pinned))continue;
            int from=unit.At;bool passage=true;double cost=0;
            foreach(int to in path)
            {
                if(!Map[from].Adjacent.Contains(to))
                {
                    var report=InspectPassage(side,draft,from,to);
                    if(report.Route.Length==0 || report.Danger>.68)passage=false;
                    cost+=report.Fuel;
                }
                from=to;
            }
            if(!passage || cost>side.Fuel)continue;
            var column=Detach(side,unit,1);
            column.Route=path;
            PostUnit(side,column,"",port,"mission",365);
            return;
        }
    }

    private void RecallIndochina(Country side)
    {
        if(!AI(side))return;
        foreach(var unit in side.Armies)
        {
            if(unit.Order!="auto" || unit.FieldPlan>0 || unit.Host!="" || unit.Afloat || unit.Withdrawing(D) ||
                unit.To!=0 || InAction(unit.Id) || Pinned(unit.At))continue;
            if(!IndochinaPort(unit.At))
            {
                if(unit.Duty=="mission" && IndochinaPort(unit.Post))ResetOrder(unit);
                continue;
            }
            int home=HomeTerminal(side);
            if(home==0 || side.Convoys-MilitaryConvoys(side)<HullsRequired(unit) || unit.Duty=="returning")continue;
            var path=Route(side,unit.At,home);
            if(path.Count==0)continue;
            ResetOrder(unit);unit.Route=path;
            PostUnit(side,unit,"",home,"returning",65);
        }
    }

    private void ReviewIndochina()
    {
        if(D%7!=0)return;
        var japan=C("JAP");var west=C("USA");
        if(!japan.Active)return;
        if(Note("modus") is {State:NoteStatus.Signed} terms && !S.Timers.ContainsKey("modus/cleared") &&
            !S.Timers.ContainsKey("modus/failed"))
        {
            bool deployed=japan.Armies.Any(u=>IndochinaPort(u.At) || u.Route.Any(IndochinaPort) || IndochinaPort(u.To));
            if(!west.Active || PacificWar() || D-terms.Closed>56 && deployed)
            {
                S.Timers["modus/failed"]=D;Report("modusfailed","USA","JAP",161);return;
            }
            if(deployed){RecallIndochina(japan);return;}
            foreach(var pact in IndochinaGrants().ToArray())Cancel(pact);
            west.Decisions.RemoveAll(x=>x=="embargo/JAP");
            japan.Embargoed=Active.Any(other=>RestrictsOil(other,japan));
            japan.Trust["USA"]=Math.Max(japan.Opinion("USA"),-18);
            S.Timers["modus/cleared"]=D;
            DisputePaid(japan,C("INS"),90);DisputePaid(japan,C("MAL"),90);
            Report("modusclear","USA","JAP",161);return;
        }
        if(HarbourCompromise())return;
        foreach(var (fields,port,key) in new[]{(NorthernDistricts,162,"northarrival"),(SouthernDistricts,161,"southarrival")})
        {
            var host=Controller(port);
            if(!HasStation(japan,host,port) || host.Tag is not ("VIC" or "FRA"))continue;
            if(!JapaneseGarrison(fields))
            {
                if(japan.Hostile("CHI"))SendGarrison(japan,port);
                continue;
            }
            if(!S.Timers.TryAdd("garrison/"+key,D))continue;
            Report(key,"JAP",host.Tag,port);
        }
    }
}
