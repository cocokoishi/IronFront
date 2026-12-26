using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    // A passage right permits movement. It does not turn a neutral territory
    // into an attack base. A named launch agreement is a separate commitment.
    private bool HostileBase(Country a,Country b,int tile)
    {
        var host=Controller(tile);
        return host==a || Allies(host,a) && host.Hostile(b.Tag) || LaunchRight(a,host,b,tile);
    }
    // Defensive cooperation is directional. A launch clause covers the host's
    // troops and visiting forces against that foe only if both are at war.
    // A plain transit pass or a neutral host cannot create a co-belligerent.
    private bool SharesDefence(Country guest,Country host,Country enemy,int at=0)=>
        guest.Active && host.Active && guest.Hostile(enemy.Tag) && host.Hostile(enemy.Tag) &&
        (Allies(guest,host) || CombatGrant(guest,host,enemy,at));

    private void RallySubjects(Country senior,Country enemy)
    {
        foreach(var client in Active.Where(c=>c.Overlord==senior.Tag && c.Autonomy<50 &&
            Contact(c,enemy) && MayFight(c,enemy)).ToArray())
        {
            if(!AI(client))
            {
                if(client.Tag==S.Player)InviteToWar(client,senior,enemy);
                continue;
            }
            OpenWar(client,enemy,"边境基地被宗主国用于共同作战",false);
        }
    }

    // Buildup is based on visible political pressure, the state of the
    // current front, and war preparations, with a reserve against surprises.
    private void AlertBorders()
    {
        if((D+1)%14==0)ReviewOverseasRelief();
        if((D+1)%28!=0)return;
        var alerts=new List<(Country Side,Country Foe,List<Edge> Line,double Share)>();
        foreach(var actor in Active)
        {
            if(!AI(actor) || actor.Aim=="" || actor.Pressure<.28 || actor.VictoryLoss>.1)continue;
            var target=C(actor.Aim);
            if(!target.Active || !MayFight(actor,target))continue;
            var border=ContactLine(actor,target);
            if(border.Count==0)continue;
            var program=Goals.GetValueOrDefault(actor.Tag)?.FirstOrDefault(i=>i.Target==target.Tag);
            if(program?.Kind is "protector" or "union" or "coerce" or "security")continue;
            int other=program?.Kind=="depth"?ContinentalThreats(actor):HomeFronts(actor);
            if(other==0 || actor.Pressure>.65)
            {
                double commitment=Limit(actor.Pressure+.13,.32,.91)*(other>0?.25:1);
                StageReserves(actor,target,border,commitment);
            }
            if(actor.Pressure<.68 || !AI(target) || target==Player || target.AtWar && target.VictoryLoss>.06)continue;
            // The defending staff sees troop concentrations, not the hidden
            // next move of an adversary.
            var line=border.Select(e=>e.From).Distinct().ToArray();
            int seen=actor.Armies.Count(a=>!a.Afloat && a.Retreat==null &&
                line.Any(i=>Distance(a.At,i)<190) && InSight(target,actor,a.At));
            if(seen<2)continue;
            var forward=border.Select(e=>new Edge(e.To,e.From)).ToList();
            double alarm=.19+Limit(seen/(double)Math.Max(1,target.Armies.Count))*.43;
            if(!target.AtWar && line.Length>=15 && target.Divisions>=36)
                alerts.Add((target,actor,forward,alarm));
            else StageReserves(target,actor,forward,target.AtWar?alarm*.46:alarm);
        }
        // The same frontier needs only one call-up. A quiet sector, a
        // different threat or an unavailable reserve keeps the old warning.
        var covered=WatchConcentrations();
        foreach(var alert in alerts)
            if(!covered.Contains((alert.Side,alert.Foe)))
                StageReserves(alert.Side,alert.Foe,alert.Line,alert.Share);
    }

    // Trace short approaches backwards from the actual departure fields.
    // Passage through a friendly host is valid, a nearby shore across a
    // strait is not. The march is costed along the road in its forward direction.
    private HashSet<int> LandApproaches(Country side,List<Edge> line,double limit)
    {
        var visited=new HashSet<int>();
        var price=new Dictionary<int,double>();
        var open=new PriorityQueue<int,double>();
        var network=Network(side);
        foreach(var edge in line)
            if(double.IsFinite(network[edge.From]) && Friendly(side,edge.From) && price.TryAdd(edge.From,0))
                open.Enqueue(edge.From,0);
        while(open.TryDequeue(out int tile,out double cost))
        {
            if(!visited.Add(tile))continue;
            foreach(int from in Map[tile].Adjacent)
            {
                if(visited.Contains(from) || !double.IsFinite(network[from]) || !Friendly(side,from))continue;
                double travel=cost+RoadCost(from,tile);
                if(travel>limit || price.TryGetValue(from,out double old) && travel>=old)continue;
                price[from]=travel;open.Enqueue(from,travel);
            }
        }
        return visited;
    }

    private bool StageReserves(Country side,Country enemy,List<Edge> edges,double share,int visibleLimit=0)
    {
        if(edges.Count==0 || side.Divisions==0)return false;
        // Budget divisions, including committed columns still travelling.
        // Counting only the available corps would reissue the same call-up
        // every month until even a small frontier absorbed the entire army.
        int opposition=visibleLimit>0?visibleLimit:
            3+(int)Math.Ceiling(Intelligence(side,enemy).Divisions.Estimate*1.45);
        int amount=Math.Clamp((int)Math.Ceiling(side.Divisions*share),1,opposition);
        var stations=edges.Select(e=>e.From).ToHashSet();
        foreach(var u in side.Armies)
        {
            if(u.Theatre!=enemy.Tag || u.Withdrawing(D))continue;
            bool committed=InTransit(u) || u.Order!="auto" || u.FieldPlan>0 || Posted(u,D) && !AtDisposal(u);
            int target=u.Route.LastOrDefault(u.At);
            // A supply yard one road behind the screen belongs to this
            // commitment too. Its reinforcements cannot be called twice.
            // The post can expire before a long rail journey finishes.
            // A diplomatic warning can also follow a visual one.
            bool inbound=InTransit(u) && u.Front==target && side.Aim!=enemy.Tag && !side.Hostile(enemy.Tag);
            if(committed && (stations.Contains(target) || inbound || u.Post==target &&
                u.Duty is "reserve" or "relief" or "recover"))amount-=u.Divisions;
        }
        if(amount<=0)return true;
        var center=edges.MinBy(e=>Distance(e.To,enemy.Capital)).From;
        var candidates=side.Armies.Where(a=>!InTransit(a) && !a.Regrouping(D) && a.Order=="auto" &&
                a.FieldPlan==0 && a.RestUntil<=D && (!Posted(a,D) || AtDisposal(a)) && !InAction(a.Id) && !Pinned(a.At))
            .OrderByDescending(a=>a.Theatre==enemy.Tag)
            .ThenBy(a=>Distance(a.At,center)*(Mobile(a)?.58:1));
        List<Army> reserves=[];
        foreach(var unit in candidates)
        {
            if(unit.Theatre!="" && unit.Theatre!=enemy.Tag && !side.Hostile(unit.Theatre) &&
                !Ready("reserved/"+side.Tag+"/"+unit.Theatre,26))continue;
            if(side.Hostile(unit.Theatre) && Map[unit.At].Adjacent.Any(j=>R(j).Control==unit.Theatre))
            {
                // Pull only the second echelon. Never count two withdrawing
                // columns as each other's replacement on the old front.
                if(side.Aim!=enemy.Tag || side.VictoryLoss>=.1 ||
                    Ready("flankStage/"+side.Tag+"/"+unit.Theatre,14) ||
                    !side.Armies.Any(u=>u!=unit && u.At==unit.At && !reserves.Contains(u) &&
                        StandingGuard(u) && u.Divisions>=2 && u.Route.Count==0))continue;
            }
            reserves.Add(unit);
            amount-=unit.Divisions;
            if(amount<=0)break;
        }
        foreach(var a in reserves)
        {
            if(a.Theatre==enemy.Tag)continue;
            if(AtDisposal(a))CancelPost(a);
            a.Theatre=enemy.Tag;
            a.Route.Clear();a.To=a.Arrive=a.Depart=a.From=0;a.Front=0;
        }
        Distribute(side,enemy,edges,reserves,true);
        return reserves.Any(u=>stations.Contains(u.Route.LastOrDefault(u.At)) ||
            u.Post>0 && u.Post==u.Route.LastOrDefault(u.At) && u.Duty=="reserve");
    }

    // The cheapest map route can include a coastal voyage even when the
    // two stations are connected by road. Compare its actual ship, fuel and
    // escort requirements with the road before putting a corps on the quay.
    private List<int> TransferRoute(Country side,Army unit,int to,ref Reception? berths)
    {
        int from=unit.At;
        bool inland=Connected(from,to);
        int hulls=HullsRequired(unit);
        if(inland && (side.Convoys<hulls || side.SeaAccess<.47))
            return Route(side,from,to,false,false);
        var path=Route(side,from,to);
        int last=from;
        double risk=0,fuel=0;
        bool sea=false,closed=false;
        foreach(int next in path)
        {
            if(!Map[last].Adjacent.Contains(next))
            {
                var voyage=InspectPassage(side,unit,last,next);
                sea=true;
                risk=Math.Max(risk,voyage.Danger);
                fuel+=voyage.Fuel;
                if(voyage.Route.Length==0 || Pinned(last) || Pinned(next))closed=true;
            }
            last=next;
        }
        if(!sea)return path;
        closed|=risk>=.83 || fuel>side.Fuel || !HasLift(side,unit,path);
        // A hull already assigned to a waiting embarkation cannot be
        // promised to a second corps if it has a clear road alternative.
        int booked=hulls;
        foreach(var other in side.Armies)
        {
            if(other==unit || other.Afloat || other.Retreat!=null || other.Route.Count==0)continue;
            int position=other.At;
            foreach(int step in other.Route)
            {
                if(!Map[position].Adjacent.Contains(step)){booked+=HullsRequired(other);break;}
                position=step;
            }
        }
        bool exposed=risk>.53 || side.SeaAccess<.47 || side.Convoys<booked;
        bool nearby=inland || Distance(from,to)<3700;
        if((closed || exposed) && nearby)
        {
            var road=Route(side,from,to,false,false);
            if(road.Count>0)return road;
        }
        if(closed)return [];
        if((berths??=new Reception(this,side)).Approve(unit,path))return path;
        return !exposed && nearby?Route(side,from,to,false,false):[];
    }

    // A passage can close after the order was issued. An automatic column
    // still waiting on the pier may take a road to the same destination.
    private void DivertAtPort(Country side,Army u)
    {
        if(u.Order!="auto" || u.To!=0 || u.Route.Count==0 || u.RestUntil>D ||
            Map[u.At].Adjacent.Contains(u.Route[0]) || !Connected(u.At,u.Route[^1]) ||
            Pinned(u.At) || InAction(u.Id))return;
        if(InspectPassage(side,u,u.At,u.Route[0]).Issue=="")return;
        var road=Route(side,u.At,u.Route[^1],false,false);
        if(road.Count>0)u.Route=road;
    }

    private bool NeedsSeaSupply(Country side,int cell)
    {
        if(_holder[cell]!=side || Connected(side.Capital,cell))return false;
        var network=Network(side);
        if(!double.IsFinite(network[cell]))return true;
        var trunk=LoadLines(side,network);
        if(trunk.Detours.TryGetValue(cell,out var other))return other.Sea;
        while(cell is >0 and <BySea)cell=trunk.Parent[cell];
        return cell==BySea;
    }

    private void Distribute(Country side,Country foe,List<Edge> edges,IEnumerable<Army> source,bool assembling)
    {
        var units=source.Where(u=>!u.Afloat && !u.Withdrawing(D)).ToArray();
        if(units.Length==0 || edges.Count==0)return;
        var cells=edges.Select(e=>e.From).Distinct().ToArray();
        // A reserve can fan out when assembling. A front already under
        // attack needs short relief marches, not a new deployment on every
        // road. Keep established corps together while posts are falling.
        if(!side.Hostile(foe.Tag) || !FrontUnderPressure(side,foe))
            units=LineColumns(side,units,cells.Length);
        bool spread=assembling && !side.Hostile(foe.Tag) && side.Aim!=foe.Tag && AI(side) &&
            side!=Player && S.Exercise==null && cells.Length>=15 && units.Length>=8 &&
            cells.Count(i=>Connected(side.Capital,i))>=15;
        var front=cells.ToHashSet();
        var used=new Dictionary<int,int>();
        var held=new HashSet<int>();
        var waiting=new List<Army>();
        Reception? berths=null;

        void Account(Army u,bool ours)
        {
            int target=u.Route.LastOrDefault(u.At);
            if(!front.Contains(target))return;
            used[target]=used.GetValueOrDefault(target)+u.Divisions;
            if(ours)u.Front=target;
            // Orders to relieve a post only count as cover after arrival.
            if(StandingGuard(u))held.Add(target);
        }
        var pool=units.ToHashSet();
        foreach(var u in side.Armies)
        {
            if(u.Afloat || u.Retreat!=null)continue;
            if(!pool.Contains(u)){Account(u,false);continue;}
            DivertAtPort(side,u);
            if(!InTransit(u) && u.RestUntil<=D && !InAction(u.Id) && !Pinned(u.At))continue;
            Account(u,true);pool.Remove(u);
        }
        // Infantry takes over the screen when it is fit. A lone tank corps
        // keeps its post until there is a real replacement on the ground.
        var screen=held.ToHashSet();
        double Guard(Army u)=>u.Org*u.Strength*u.Usable*(.5+.5*u.Supply)*
            (StandingGuard(u)?1:.25)*(Mobile(u)?.56:1);
        foreach(var u in units.Where(pool.Contains).OrderByDescending(Guard))
        {
            if(front.Contains(u.At) && screen.Add(u.At)){Account(u,true);continue;}
            waiting.Add(u);
        }
        if(waiting.Count==0)return;
        var estimate=new TrafficEstimate(this,side,waiting);
        int goal=side.Priority>0 && R(side.Priority).Control==foe.Tag?side.Priority:foe.Capital;
        var op=Conflict(side.Tag,foe.Tag)?.For(side.Tag);
        if(op is {Active:true})goal=op.Goal;
        var charges=new double[cells.Length];
        var overseas=new bool[cells.Length];
        bool autonomous=AI(side);
        var assault=new HashSet<int>();
        if(op is {Active:true,Staging:>0})
        {
            assault.Add(op.Staging);
            foreach(int near in Map[op.Staging].Adjacent)assault.Add(near);
        }
        var partners=new Dictionary<int,int>();
        if(!assembling && cells.Any(i=>_holder[i]!=side))
            foreach(var ally in CoBelligerents(side,foe))
                foreach(var u in ally.Armies)
                {
                    if(u.Afloat || u.Retreat!=null)continue;
                    int tile=u.Route.LastOrDefault(u.At);
                    if(SharesDefence(side,ally,foe,tile))partners[tile]=partners.GetValueOrDefault(tile)+u.Divisions;
                }
        for(int k=0;k<cells.Length;k++)
        {
            int place=cells[k];
            overseas[k]=autonomous && NeedsSeaSupply(side,place);
            double ahead=Distance(place,goal);
            charges[k]=ahead*(spread?.05:assembling?.34:.14)-Map[place].Value*8-R(place).Rail*3;
            if(side.Posture=="hold")charges[k]-=R(place).Fort*12;
            charges[k]+=Math.Min(225,partners.GetValueOrDefault(place)*16);
            if(!assembling && !held.Contains(place) && used.ContainsKey(place))
                charges[k]-=Math.Min(245,used[place]*54);
            if(op is {Active:true} && op.Staging>0)
            {
                double axis=Limit(1-Distance(place,op.Staging)/335);
                charges[k]-=axis*145*SupplyAt(side,place);
            }
        }
        bool allOverseas=overseas.All(sea=>sea);
        // Give the mobile echelon first choice of the lift on the main
        // road. Spare troops continue to cover the rest of the frontier.
        foreach(var army in waiting.OrderByDescending(u=>assault.Count>0 && Mobile(u) && FreshColumn(u)))
        {
            int pick=0,send=army.Divisions;
            bool domestic=autonomous && army.Order=="auto" && army.FieldPlan==0 &&
                !Posted(army,D) && Connected(army.At,side.Capital);
            double load=army.Demand*army.Divisions;
            bool tired=!assembling && army.Org<.38;
            if(tired && autonomous && army.Order=="auto" && army.FieldPlan==0 && army.Host=="" &&
                NearbyRecovery(side,foe,army,estimate))
            {
                estimate.Add(army.Post,army);
                continue;
            }
            if(tired && estimate.Forecast(army.At,load)>.60 &&
                !Map[army.At].Adjacent.Any(j=>side.Hostile(Controller(j).Tag)))
            {
                OrderRecovery(side,army,foe,army.At);
                estimate.Add(army.At,army);
                continue;
            }
            double least=double.PositiveInfinity;
            for(int k=0;k<cells.Length;k++)
            {
                int id=cells[k];
                int assigned=used.GetValueOrDefault(id);
                // Measure alternative overseas fronts in steaming time.
                // A full quay at the nearest one must leave the others
                // eligible. Troops already on the ground prefer their coast.
                double distance=Distance(army.At,id)*(domestic && allOverseas?.21:1);
                double price=distance*(spread?.26:1)+charges[k]+assigned*(spread?122:assembling?45:66);
                int seats=army.Divisions;
                if(domestic && overseas[k])
                {
                    seats=(berths??=new Reception(this,side)).Seats(army,id);
                    if(seats<=0)continue;
                    price+=(army.Divisions-seats)*48;
                }
                if(assault.Contains(id) && FreshColumn(army))
                {
                    int room=Math.Max(0,BaseWidth(id)/18+1-assigned);
                    if(room>0)
                    {
                        double priority=Mobile(army)?390:157;
                        if(id==op!.Staging)priority+=82;
                        price-=priority*Limit(room/(double)Math.Max(1,army.Divisions));
                    }
                }
                if(price>=least)continue;
                // Preserve a screen on an empty field, but penalize routing
                // an entire army through one depot behind the front.
                double delivery=estimate.Forecast(id,seats*army.Demand);
                if(domestic && overseas[k] && delivery<(assigned==0?.35:.48))continue;
                if(assigned>0 && delivery<.39 && assault.Contains(id))continue;
                price+=(1-delivery)*(spread?390:assigned>0?435:176);
                if(price>=least)continue;
                least=price;pick=id;send=seats;
            }
            if(pick==0){estimate.Add(army.At,army);continue;}
            bool allied=_holder[pick]!=side && HostileBase(side,foe,pick);
            if(send==army.Divisions && (spread && (used.GetValueOrDefault(pick)>=3 || estimate.Forecast(pick,load)<.50) ||
                !assembling && (tired || (allied || used.GetValueOrDefault(pick)>=4) && estimate.Forecast(pick,load)<.53)))
            {
                // Keep follow-on formations in an adjacent second line
                // while the assault echelon consumes the available lift.
                int rear=0;
                double score=0;
                double tight=estimate.Forecast(pick,load);
                void ConsiderRear(int id)
                {
                    if(!HostileBase(side,foe,id) || Map[id].Adjacent.Any(j=>side.Hostile(Controller(j).Tag)))return;
                    double arriving=estimate.Forecast(id,load);
                    if(arriving<(allied?.34:tired?.47:.38))return;
                    double spare=arriving-tight;
                    double value=spare*640-Distance(pick,id)-used.GetValueOrDefault(id)*15;
                    if(spread)value+=125*arriving;
                    if(tired)value+=290*arriving-.45*Distance(army.At,id);
                    if(allied && tired && army.Supply<.41)value+=350*arriving;
                    if(value<=score)return;
                    rear=id;score=value;
                }
                foreach(int id in Map[pick].Adjacent)ConsiderRear(id);
                // When the whole sector shares a single track, follow it
                // back to the first usable staging yard. The troops remain
                // on the map and will have to march forward again.
                foreach(int id in estimate.Upstream(pick))ConsiderRear(id);
                if(tired)
                {
                    foreach(int id in Map[army.At].Adjacent)ConsiderRear(id);
                    foreach(int id in estimate.Upstream(army.At))ConsiderRear(id);
                }
                if(allied && rear==0 && (tired || tight<.36))
                {
                    // Each expedition has to trace its own cargo back to
                    // the coast. A host can lend a siding, not more trains.
                    foreach(int port in Harbors(_holder[pick]))
                        if(Connected(port,pick) && Distance(port,pick)<730)ConsiderRear(port);
                }
                if(rear>0 && (tired?OrderRecovery(side,army,foe,rear):
                    PostUnit(side,army,foe.Tag,rear,"reserve",21)))
                {
                    used[rear]=used.GetValueOrDefault(rear)+army.Divisions;
                    estimate.Add(rear,army);
                    continue;
                }
            }
            Army column=army;
            if(pick!=army.At)
            {
                if(allied && !Connected(army.At,pick) && estimate.Forecast(pick,load)<.32 &&
                    used.GetValueOrDefault(pick)>0)
                {
                    estimate.Add(army.At,army);continue;
                }
                // Test a smaller first wave on a draft. A closed passage
                // must not fragment a corps into idle detachments at home.
                if(send<army.Divisions){column=army.Draft();column.Divisions=send;}
                var path=TransferRoute(side,column,pick,ref berths);
                if(path.Count==0){estimate.Add(army.At,army);continue;}
                if(send<army.Divisions)
                {
                    column=Detach(side,army,send);
                    estimate.Add(army.At,army);
                }
                column.Route=path;
            }
            estimate.Add(pick,column);
            column.Front=pick;
            used[pick]=used.GetValueOrDefault(pick)+column.Divisions;
        }
    }
}
