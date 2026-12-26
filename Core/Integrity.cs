using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // Hourly saves must be safe to inspect in either client before
    // advancing time. Validate foreign keys and table indexes used by the UI,
    // not just the aggregate economic invariants in Validate().
    private void ValidateReferences()
    {
        static void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool condition,string area)
        {
            if(!condition)throw new InvalidDataException("存档中的"+area+"无效");
        }
        static bool Clock(int hour)=>hour is >=0 and <24;
        static bool Tag(string tag)=>Nations.ContainsKey(tag);
        static bool Optional(string tag)=>tag=="" || Tag(tag);
        static bool Index(int pos)=>pos>=0 && pos<Map.Length;
        static bool Land(int pos)=>pos>0 && pos<Map.Length;
        static bool Fraction(double n)=>n is >=0 and <=1.00001;
        static bool Useful(double n)=>double.IsFinite(n) && n>=-.01;
        static bool Gear(GearLoss kit)=>Useful(kit.Guns) && Useful(kit.Tanks) && Useful(kit.Trucks);
        static bool RetreatPath(WithdrawalLog r)
        {
            // Older records only store the previous diversion.
            if(r.Via.Count==0)return Map[r.Diverted==0?r.From:r.Diverted].Adjacent.Contains(r.To);
            if(r.Via.Count>=Map.Length || r.Via[^1]!=r.Diverted)return false;
            var used=new HashSet<(int,int)>();
            int last=0,at=r.From;
            foreach(int next in r.Via.Append(r.To))
            {
                if(!Land(next) || !Map[at].Adjacent.Contains(next) || !used.Add((at,next)))return false;
                if(last>0 && next!=last && !Map[last].Adjacent.Contains(next))return false;
                last=at;at=next;
            }
            return true;
        }
        bool Withdrawal(WithdrawalLog r)=>r.Unit>0 && r.Unit<S.NextArmy && Tag(r.Tag) &&
            Land(r.From) && Land(r.To) && Index(r.Diverted) &&
            RetreatPath(r) &&
            Clock(r.StartHour) && Clock(r.ArrivalHour) && Clock(r.CaughtHour) &&
            r.Start>=0 && r.StartedAt<=TotalHours && r.Arrival>r.Start && r.Arrival<=D+95 && r.Gather is >=1 and <=6 &&
            r.Pursuer>=0 && r.Pursuer<S.NextArmy && r.Caught>=0 && r.CaughtAt<=TotalHours &&
            (r.CaughtAt==0 || r.Pursuer>0 && r.Caught>r.Start && r.CaughtAt<=r.ArrivesAt) &&
            r.Outcome is "marching" or "arrived" or "cutoff" or "returned" or "disbanded" or "interned" or "disarmed" &&
            (r.HaltedAt==-1 && r.Outcome is not ("interned" or "disarmed") ||
             r.Outcome is "disbanded" or "interned" or "disarmed" && r.HaltedAt>=r.StartedAt &&
             r.HaltedAt<=TotalHours && r.HaltedAt<=r.ArrivesAt && r.CaughtAt<=r.HaltedAt) &&
            r.Prisoners>=0 && (r.Prisoners==0 || r.Outcome=="cutoff") &&
            Useful(r.Losses) && Fraction(r.Cover) && Gear(r.Materiel);
        static bool Sorties(AirSummary? a,double casualties)=>a==null ||
            Useful(a.Sorties) && Useful(a.Support) && Useful(a.OnTarget) && Useful(a.Lost) &&
            Useful(a.GroundLoss) && Useful(a.Shock) && Useful(a.Fuel) && a.GroundLoss<=casualties+.01 &&
            a.OnTarget<=a.Support+.01 && a.Support<=a.Sorties+.01 && a.Lost<=a.Sorties+.01;
        static bool Aviation(AirAction? a)=>a!=null && a.Flights!=null && Index(a.MainBase) &&
            Useful(a.Sorties) && Useful(a.Support) && Useful(a.OnTarget) && Useful(a.Disrupted) &&
            Useful(a.Airframes) && Useful(a.CrewLoss) && Useful(a.Fuel) && Useful(a.GroundLoss) &&
            Useful(a.Shock) && Fraction(a.Intensity) && a.Control is >=-1 and <=1 && Fraction(a.Weather) &&
            Useful(a.AirDefense) && a.OnTarget+a.Disrupted<=a.Support+.01 &&
            a.Flights.All(f=>Index(f.Base) && f.Wing>=0 && f.Mission is "support" or "superiority" &&
                Useful(f.Sorties) && Useful(f.Lost) && f.Lost<=f.Sorties+.01) &&
            Math.Abs(a.Flights.Sum(f=>f.Sorties)-a.Sorties)<.01 &&
            Math.Abs(a.Flights.Sum(f=>f.Lost)-a.Airframes)<.01 &&
            Math.Abs(a.Flights.Sum(f=>f.Mission=="support"?f.Sorties:0)-a.Support)<.01;
        void CheckPlan(Offensive op)
        {
            Need(Index(op.Goal) && Index(op.Staging) && Fraction(op.Preparation) &&
                (!op.Active || op.Staging>0) && Useful(op.FuelCost) && op.Path.Length<Map.Length &&
                op.Path.All(Land) && (op.Path.Length==0 || op.Path[^1]==op.Goal && Map[op.Staging].Adjacent.Contains(op.Path[0]) &&
                    op.Path.Zip(op.Path.Skip(1)).All(p=>Map[p.First].Adjacent.Contains(p.Second))),"战役计划");
            Need(op.NextSignal is >=-1 && op.NextSignal<=TotalHours+24 && op.Fronts.Count<Map.Length,"前线行动时刻");
            foreach(var f in op.Fronts)
            {
                Need(f.Drawn>=0 && f.Drawn<=TotalHours && f.Line.Length is >0 && f.Line.Length<Map.Length &&
                    f.Line.All(Land) && f.Line.Contains(f.Anchor) && Land(f.Goal) && f.Units.All(i=>i>0 && i<S.NextArmy) &&
                    f.Ready>=0 && f.Ready<=f.Strength && f.Orders.Count<=f.Units.Length,"战区部署");
                foreach(var axis in f.Orders)
                    Need(f.Line.Contains(axis.From) && Land(axis.To) && Map[axis.From].Adjacent.Contains(axis.To) &&
                        f.Units.Contains(axis.Lead) && axis.Start>=f.Drawn && axis.Start<=f.Drawn+24 &&
                        axis.Support.All(i=>i>0 && i<S.NextArmy && i!=axis.Lead) && axis.Battle>=0 && axis.Battle<S.NextBattle &&
                        axis.State is "queued" or "active" or "taken" or "repelled" or "cancel","战区攻击方向");
            }
        }
        Need(S.Countries.All(k=>k.Key==k.Value.Tag && Tag(k.Key)),"国家名录");
        Need(S.CoreOverrides.All(p=>Land(p.Key) && p.Value.All(Tag) && p.Value.Distinct().Count()==p.Value.Count),"核心主张");
        Need(S.History.Count>0 && S.History.All(m=>m.Day>=0 && m.Day<=D && m.Powers.All(
            k=>Tag(k.Key) && k.Value!=null)),"月报");
        if(S.Exercise is {} exercise)
            Need(Exercises.ContainsKey(exercise.Key) && Tag(exercise.Side) && Tag(exercise.Enemy) &&
                Land(exercise.Goal) && exercise.Until>0 && exercise.End<=D && exercise.Lead>0 &&
                exercise.Support>0 && exercise.Reserve>0 && exercise.Result is "" or "success" or "failure","战术演练");
        if(S.Entry is {} opening)
            Need(S.Exercise==null && Openings.Any(x=>x.Key==opening.Key) && Tag(opening.Tag) && Tag(opening.Opponent) &&
                Land(opening.Focus) && opening.Cities.Length>0 && opening.Cities.All(Land) &&
                opening.Orders.All(n=>n>0 && n<S.NextFieldPlan) && opening.Reserve.All(n=>n>0 && n<S.NextArmy),"战役开局");
        var plans=new HashSet<int>();
        foreach(var plan in S.FieldPlans)
        {
            Need(plan.Id>0 && plan.Id<S.NextFieldPlan && plans.Add(plan.Id) && Tag(plan.Tag) && Optional(plan.Enemy) &&
                plan.Kind is "line" or "border" or "advance" or "thrust" or "guard" &&
                plan.Anchors.Length<Map.Length && plan.Anchors.All(Land) && Index(plan.Origin) && Index(plan.Pivot) &&
                Index(plan.Breach) && plan.Wings.All(Land) && plan.Corridor.All(Land) &&
                plan.Completed>=0 && plan.Following.Count<=8 && (plan.Offensive || plan.Completed+plan.Following.Count==0) &&
                plan.Following.All(stage=>stage.Goals.Length is >0 and <=96 && stage.Goals.All(Land)) &&
                (plan.Kind!="guard" || plan.Anchors.Length>0 && !plan.Running && plan.Enemy=="" &&
                    plan.Anchors.DistinctBy(i=>Map[i].District).Count()==plan.Anchors.Length) &&
                (plan.Kind!="border" || plan.Enemy!="" && plan.Anchors.Length<=2) &&
                plan.Line.Length>0 && plan.Line.All(Land) && plan.Goals.All(Land) &&
                (!plan.Offensive || plan.Goals.Length>0 && plan.Enemy!="") && plan.Created<=D &&
                plan.Started<=D && plan.Finished<=D && (plan.ExecuteAt==0 ||
                    plan.Running && plan.ExecuteAt>=TotalHours && plan.ExecuteAt<=TotalHours+24),"战役计划标绘");
        }
        foreach(var c in S.Countries.Values)
        {
            Need(c.Jurisdiction.All(Land) && c.Jurisdiction.Distinct().Count()==c.Jurisdiction.Length,"政权辖区");
            if(c.Drop is {} drop)
                Need(Tag(drop.Home) && drop.Home!=c.Tag && Land(drop.From) && Land(drop.To) &&
                    Map[drop.To].Tag==drop.Home && drop.Depart>=0 && drop.Depart<=D && drop.Return>D &&
                    drop.Return-drop.Depart is 3 or 4 && drop.Planes==DropPlanes &&
                    drop.Cargo==DropCargo && drop.Fuel is >0 and <=40,"敌后空运任务");
            Need(Index(c.WartimeSeat) && (c.WartimeSeat==0 || Map[c.WartimeSeat].IsHub),"战时驻地");
            if(c.Column is {} moving)
            {
                Need(c.WartimeSeat==0 && Land(moving.At) && Land(moving.Goal) && Land(moving.Workshop) &&
                    moving.Start>=0 && moving.Start<=D && moving.Stranded<=D && moving.Next>moving.Start &&
                    moving.Route.Count>0 && moving.Route.Count<Map.Length && moving.Route[^1]==moving.Goal &&
                    Useful(moving.Arms) && Useful(moving.Civil),"战时转运");
                Need(moving.Transport==0 || moving.Transport>0 && moving.Transport<S.NextArmy && Map[moving.At].Port &&
                    Map[moving.Goal].Port && moving.Route.Count==1 && moving.Arms==0 && moving.Civil==0,"政府海运");
                int origin=moving.At;
                foreach(int step in moving.Route)
                {
                    Need(Land(step) && (moving.Transport!=0 || Map[origin].Adjacent.Contains(step)),"战时转运路线");
                    origin=step;
                }
            }
            Need(Index(c.Besieged) && c.IsolationDay<=D && Index(c.Capital) && Index(c.OriginalCapital) && Index(c.Priority) &&
                Index(c.SeaTarget) && Index(c.AirTarget) && Optional(c.Overlord) && Optional(c.Aim),"地图目标");
            Need(c.NextDesign>=1 && c.Designs.Count<=32 && c.Designs.All(d=>d.Valid && d.Id.StartsWith('d') &&
                int.TryParse(d.Id.AsSpan(1),out int key) && key>0 && key<c.NextDesign) &&
                c.Designs.DistinctBy(d=>d.Id).Count()==c.Designs.Count &&
                c.Armies.All(a=>a.Design==null || a.Design.Valid && a.Design.Type==a.Type) &&
                c.Recruits.All(a=>a.Design==null || a.Design.Valid && a.Design.Type==a.Kind),"师编制");
            Need(c.Columns.All(p=>Land(p.Key) && R(p.Key).Control==c.Tag &&
                p.Value.Companies is >=1 and <=3 && p.Value.TravelDays>0 && p.Value.Due>=0 && p.Value.LastBusy>=0 &&
                p.Value.Vehicles>=0 && p.Value.Vehicles<=p.Value.Companies*LorriesPerCompany),"运输连");
            Need(c.NextWing>=1 && c.Wings.Count<=48 && c.Wings.DistinctBy(w=>w.Id).Count()==c.Wings.Count &&
                c.Wings.All(w=>w.Id>0 && w.Id<c.NextWing && Land(w.Home) && Index(w.Target) &&
                    w.Size is >=10 and <=1000 && AirOrders.Contains(w.Mission) && w.Ready>=0 &&
                    Useful(w.Sorties) && Useful(w.Losses) && (!w.StaffRecon || w.Mission=="recon")) &&
                    AirOrders.Contains(c.AirMission) && c.AirMission!="recon","空军联队");
            Need(c.Reports.Count<=192 && c.Reports.All(r=>r.Day>=Math.Max(0,D-14) && r.Day<=D &&
                Land(r.At) && Land(r.Home) && Tag(r.Target) && r.Wing>0 && r.Wing<c.NextWing &&
                r.Radius is >0 and <=170 && Fraction(r.Quality) && Useful(r.Aircraft) && Useful(r.Lost) &&
                r.Lost<=r.Aircraft && r.Positions.Length is >0 and <256 &&
                r.Positions.All(p=>Land(p.At) && p.Day==r.Day && p.Mobile>=0 && p.Divisions>=p.Mobile &&
                    p.Rail is >=0 and <=10 && p.Fort is >=0 and <=10)),"空中侦察报告");
            foreach(var u in c.Armies)
                if(u.Convoy is {Recall:{} turn} recall)
                {
                    Need(recall.Homebound && recall.Diverted>0 && recall.Beach=="" && u.To==u.At &&
                        Land(u.At) && Map[u.At].Port && Land(turn.Destination) && Map[turn.Destination].Port && turn.Destination!=u.At &&
                        turn.Turn is >=0 and <=1 && turn.Course.Length>0 && turn.Course.Length<=Oceans.Waters.Length &&
                        turn.Course.All(k=>k>=0 && k<Oceans.Waters.Length) && turn.Course[0]==Oceans.Harbor[u.At] &&
                        turn.Course[^1]==Oceans.Harbor[turn.Destination] && turn.Course.Distinct().Count()==turn.Course.Length &&
                        turn.Course.Zip(turn.Course.Skip(1)).All(pair=>Oceans.Lanes.Any(link=>
                            link.From==pair.First && link.To==pair.Second || link.From==pair.Second && link.To==pair.First)) &&
                        recall.Course(u).Waters.SequenceEqual(recall.Track),"返航航迹");
                }
            foreach(var u in c.Armies)
                if(u.Convoy is {} sea)Need(Land(u.From) && u.From==u.At && Land(u.To) && Map[u.From].Port && Map[u.To].Port &&
                    Optional(sea.Beach) && sea.Beach!=c.Tag && Useful(sea.PaidFuel) &&
                    (sea.Beach==""?sea.Hulls==HullsRequired(u) || sea.Diverted>0 && sea.Hulls==AssaultHulls(u):
                        sea.Hulls==AssaultHulls(u) && !sea.Evacuating && sea.Diverted==0) && Useful(sea.Lost) && sea.Lost<=sea.Hulls && Useful(sea.Casualties) &&
                    sea.Track.Length>0 && sea.Track.Length<=Oceans.Waters.Length && sea.Track.Contains(sea.Zone) &&
                    sea.Track.All(i=>i>=0 && i<Oceans.Waters.Length) && sea.Track[^1]==Oceans.Harbor[u.To] &&
                    sea.Track.Zip(sea.Track.Skip(1)).All(t=>Oceans.Lanes.Any(p=>p.From==t.First && p.To==t.Second ||
                        p.To==t.First && p.From==t.Second)) &&
                    sea.Started>=0 && sea.Started<=u.Depart && u.Depart<D+1 && u.Arrive>D && sea.Stranded<=D &&
                    sea.Diverted<=D && u.Route.FirstOrDefault()==u.To,"部队海运");
            foreach(var u in c.Armies)
            {
                Need(u.BeachLift>=0 && u.BeachLift<=AssaultHulls(u) &&
                    (u.BeachLift==0 || !u.Afloat && S.Battles.Any(e=>e.Landing && e.Lead==u.Id && e.Attacker==c.Tag &&
                        Math.Abs(u.BeachLift+e.LandingLost-e.LandingTonnage)<.001)),"滩头运输船");
                Need(u.LastPursuit>=-1 && u.LastPursuit<=D && u.RegroupUntil>=0 && u.RegroupUntil<=D+101 &&
                    (!u.Regrouping(D) || u.To==0 && u.RestUntil>=u.RegroupUntil),"撤退整编");
                if(u.Retreat is not {} r)continue;
                Need(Withdrawal(r) && r.Outcome=="marching" && !u.Afloat && r.Unit==u.Id && r.Tag==c.Tag &&
                    r.Battle>0 && r.Battle<S.NextBattle && Tag(r.Enemy) && r.Enemy!=c.Tag &&
                    r.Road>0 && double.IsFinite(r.Road) && (r.Screen==-1 || Fraction(r.Screen)) &&
                    r.StartedAt<=u.DepartedAt && u.Depart==u.LastRetreat &&
                    r.ArrivesAt==u.ArrivesAt && u.ArrivesAt>TotalHours && r.Arrival+r.Gather==u.RegroupUntil &&
                    u.RestUntil>=u.RegroupUntil && u.At==u.From && u.From==(r.Diverted>0?r.Diverted:r.From) &&
                    u.To==r.To && u.Route.Count==1 && u.Route[0]==u.To && u.Order=="hold" && u.FieldPlan==0 &&
                    !u.Executing && Clock(r.PursuitHour) && (r.PursuitAt==0 || r.PursuitAt>TotalHours &&
                    r.PursuitAt<=TotalHours+24 && r.PursuitAt<=r.ArrivesAt && r.Caught==0 && r.Pursuer>0),"陆路撤退");
            }
            Need(c.Ordnance is {} depot && depot.Share is >=0 and <=AmmunitionLimit &&
                Useful(depot.Stock) && Useful(depot.Current) && Useful(depot.Expended) && Useful(depot.Produced) && Useful(depot.Issued) &&
                Useful(depot.Requested) && Useful(depot.Tempo) && depot.Issued<=depot.Requested+.01,"弹药库收支");
            Need(double.IsFinite(c.DraftBalance) && Useful(c.Reporting) && Useful(c.DraftBatch) &&
                c.DraftBalance<=c.DraftBatch+.001,"征召批次");
            var health=c.Home;
            Need(Useful(health.Waiting) && Useful(health.Incoming) && health.Incoming<=health.Waiting+.01 && Useful(health.Registered) && Useful(health.Unfit) && Useful(c.Recovered) &&
                Useful(health.Admitted) && Useful(health.Returned) && health.Registered<=c.Losses+.01 &&
                Fraction(health.TrainShare) && health.TrainShare<=.12001 && health.TrainDays is >=0 and <=21 &&
                health.Wards.Count<=42 && health.Wards.All(h=>h.Due>D && h.Due<=D+42 && Useful(h.People)) &&
                health.Wards.Zip(health.Wards.Skip(1)).All(w=>w.First.Due<w.Second.Due) &&
                Math.Abs(health.Registered-health.Waiting-health.Unfit-c.Recovered-health.Wards.Sum(t=>t.People))<.01,
                "战伤收治与归队");
            Need(Useful(health.Settled) && health.Settled<=c.Displaced+.01 && health.DrillDays is >=0 and <=14 &&
                health.LabDays is >=0 and <=45 && health.HousingDays is >=0 and <=30 && health.RestDays is >=0 and <=30 &&
                health.Minutes.Count<=12 && health.Minutes.All(m=>m.Day>=0 && m.Day<=D && Domestic(m.Key) &&
                    m.Answer is "a" or "b"),"国内施政记录");
            Need(c.RationDays is >=0 and <=90,"民用燃料配给期限");
            Need(Fraction(c.MaritimeStress) && c.Approaches.All(route=>
                route.Zone>=0 && route.Zone<Oceans.Waters.Length && route.Day<=D && Optional(route.Opponent) &&
                Fraction(route.Traffic) && Fraction(route.Blocked) && Useful(route.Escort) &&
                Useful(route.Raiders) && Useful(route.Lost)),"港口封锁记录");
            Need(c.Patrol>=-1 && c.Patrol<Oceans.Waters.Length &&
                (c.FleetShare.Length==0 || c.FleetShare.Length==Oceans.Waters.Length) &&
                c.FleetShare.All(Fraction) && c.FleetShare.Sum()<=1.0001,"海军部署");
            Need(c.Rivals.All(Tag) && c.Guarantees.All(Tag) && c.Trust.Keys.All(Tag),"国家关系");
            Need(c.ResearchSlots is >0 and <=100 && c.ResearchTargets.All(Techs.ContainsKey) &&
                c.ResearchTargets.Distinct().Count()==c.ResearchTargets.Count &&
                c.Studies.Count<=c.ResearchSlots && c.Studies.Select(p=>p.Id).Distinct().Count()==c.Studies.Count,"研究队列");
            Need(c.Technologies.All(Techs.ContainsKey) && c.Studies.All(t=>Techs.ContainsKey(t.Id) && Useful(t.Progress)),"科研课题");
            Need(c.Building.All(job=>Land(job.At) && Buildings.ContainsKey(job.Kind) && Useful(job.Done)) &&
                c.Recruits.All(job=>Land(job.At) && Divisions.ContainsKey(job.Kind) && job.Count>0),"训练和工程");
            Need(c.Occupation is "standard" or "local" or "guard" && c.Posture is "rapid" or "balanced" or "hold" or "cautious" &&
                Fraction(c.SecurityFraction) && Fraction(c.FuelFulfilled),"指挥设置");
            Need(c.Engineering is >=0 and <=100,"军工支援比例");
            Need(c.Ledger!=null && c.Ledger.Valid(D),"装备收支");
            Need(Useful(c.Trucks) && Useful(c.Tanks) && Useful(c.Convoys) && Useful(c.Population) &&
                Useful(c.Rubber) && Useful(c.Steel) && Useful(c.Coal) && Fraction(c.CoalSupply) &&
                Useful(c.Refineries) && c.BaseCoal>=0 && double.IsFinite(c.CoalDelta),"物资数量");
            Need(c.Popularity.Length==4 && c.Popularity.All(v=>v>=0 && v<=100.0001) &&
                Math.Abs(c.Popularity.Sum()-100)<.001 && c.Autonomy is >=0 and <=100,"国内政治");
            Need(c.Officers.Count==12 && c.CommandPower is >=0 and <=100 &&
                c.Officers.Select((o,i)=>o.Id==i+1 && o.Portrait is >=0 and <48 && o.Rank is >=1 and <=5 &&
                    Specialties.ContainsKey(o.Trait) && (o.Ability=="" || Directives.ContainsKey(o.Ability)) &&
                    Useful(o.Merit) && o.Until>=0 && o.Cooldown>=o.Until && o.Engagements>=0).All(v=>v),"军官档案");
            Need(c.Armies.All(a=>a.Leader>=0 && a.Leader<=c.Officers.Count && a.Id>0 && a.Id<S.NextArmy && a.Divisions<=10000 && UnitKinds.Contains(a.Type) &&
                Fraction(a.Supply) && Fraction(a.Issued) && a.Request is >=.4 and <=1 && a.Stocks is >=0 and <=14 &&
                Useful(a.Magazine) && Useful(a.LastIssue) && a.Magazine>=0 && a.LastIssue>=0 &&
                Fraction(a.Rifles) && Fraction(a.ArmorFleet) && Fraction(a.MotorPool) &&
                a.Replacement is "first" or "standard" or "hold" && a.PlanDay>=0 && a.PlanDay<=D && Index(a.To) && Index(a.From) && a.Depart>=0 && a.Depart<=D && a.Arrive>=0 &&
                (a.ExecuteAt==0 || a.ExecuteAt>TotalHours && a.ExecuteAt<=TotalHours+8760 &&
                    a.Order is "attack" or "support" or "move" && !a.Executing && a.To==0 && a.Objective>0 && a.FieldPlan==0) &&
                Clock(a.DepartHour) && Clock(a.ArriveHour) && (a.To==0 || a.From>0 && a.Arrive<=D+366 && a.DepartedAt<=TotalHours && a.ArrivesAt>=a.DepartedAt) && Index(a.Front) && Index(a.Objective) &&
                (a.ReturnPlan==0 || a.FieldPlan==0 && S.FieldPlans.Any(p=>p.Id==a.ReturnPlan && p.Tag==c.Tag)) &&
                Optional(a.Theatre) && Optional(a.Host) && (a.Host=="" || a.Order=="assist" && Tag(a.Theatre) && Land(a.Front)) && Index(a.Station) && (a.FieldPlan==0 || Land(a.Station) &&
                S.FieldPlans.Any(p=>p.Id==a.FieldPlan && p.Tag==c.Tag)) && Index(a.Post) && Fraction(a.Prepared) && a.LastCombat<=D && a.LastRetreat<=D && a.Route.All(Land) && a.Order is "auto" or "move" or "hold" or "attack" or "support" or "assist" or "front" or "plan" or "land"),
                "部队命令");
        }
        foreach(var r in S.Regions)
            Need(r.Rail is >=0 and <=10 && r.Depot is 0 or 1 && r.Fort is >=0 and <=10 && r.Industry>=0 && r.Arsenal>=0 &&
                double.IsFinite(r.MovedCivil) && double.IsFinite(r.MovedArms) && r.Airfield>=0 && r.Port>=0 && Fraction(r.Damage) && Fraction(r.Entrenchment) &&
                r.Resistance is >=0 and <=100,"地块设施");
        var wars=new HashSet<int>();
        foreach(var w in S.Wars)
        {
            Need(w.Id>0 && w.Id<S.NextWar && wars.Add(w.Id) && Tag(w.A) && Tag(w.B) &&
                w.A!=w.B && Optional(w.Winner) && w.Start<=D && w.End<=D && Clock(w.StartHour) && Clock(w.EndHour) && w.Start*24+w.StartHour<=TotalHours && w.End*24+w.EndHour<=TotalHours,"交战方");
            CheckPlan(w.PlanA);CheckPlan(w.PlanB);
            foreach(var crossing in new[]{w.CrossingA,w.CrossingB})
                Need(Index(crossing.From) && Index(crossing.To) && crossing.Unit>=0 && crossing.Unit<S.NextArmy &&
                    Useful(crossing.Required) && Useful(crossing.Preparation) &&
                    (crossing.To==0 || Land(crossing.From) && Map[crossing.From].Port && Map[crossing.To].Port),
                    "登陆准备");
        }
        Need(S.SeaBattles.All(b=>b.At>=0 && b.At<Oceans.Waters.Length && Tag(b.A) && Tag(b.B)),"海战记录");
        HashSet<int> serials=[];
        Need(S.NextBattle>0 && S.BattleReports.Count<=144 && S.Battles.All(b=>b.Active) &&
            S.BattleReports.All(b=>!b.Active && b.Finish>=b.Begin && b.Finish<=D),"战报日期");
        foreach(var b in S.Battles.Concat(S.BattleReports))
        {
            Need(wars.Contains(b.War) && b.Id>0 && b.Id<S.NextBattle && serials.Add(b.Id) &&
                Land(b.From) && Land(b.To) && Tag(b.Attacker) && Tag(b.Defender) &&
                b.Handovers>=0 && (b.Handovers==0 || b.FormerLead>0 && b.FormerLead<S.NextArmy &&
                    b.LastHandover>=b.BeganAt && b.LastHandover<=TotalHours) &&
                (b.AssignedSupport==null || b.AssignedSupport.All(id=>id>0 && id<S.NextArmy && id!=b.Lead)) &&
                b.NextAssembly>=0 && b.NextAssembly<=TotalHours+96 && Clock(b.BeginHour) && Clock(b.FinishHour) && b.BeganAt<=TotalHours && double.IsFinite(b.LastChange) &&
                (b.Active || b.Finish*24+b.FinishHour>=b.BeganAt && b.Finish*24+b.FinishHour<=TotalHours) &&
                b.Begin>=0 && b.Begin<=b.Last && b.Last<=D && Fraction(b.Progress) && Fraction(b.Forecast) &&
                (b.Landing || Map[b.From].Adjacent.Contains(b.To)) && b.Assault!=null && b.Garrison!=null &&
                b.LandingDeparture>=0 && b.LandingDeparture<=b.Begin && Useful(b.LandingTonnage) &&
                Useful(b.LandingLost) && b.LandingLost<=b.LandingTonnage+.00001 &&
                b.Embarked>=0 && b.Embarked<=b.Withdrawal && b.Hulls>=0 &&
                b.Width>=0 && b.Assault.Width<=b.Width && b.Garrison.Width<=b.Width,"交战位置和正面");
            Need(b.RoadColumns>=0 && b.RoadDelay is >=0 and <=.55 && b.Rearguard>=0 && b.RearDelay is >=0 and <=.55 && b.Retreats.All(r=>Withdrawal(r) && r.From==b.To && r.Start>=b.Begin &&
                r.Tag!=b.Attacker) && b.Retreats.DistinctBy(r=>(r.Unit,r.StartedAt)).Count()==b.Retreats.Count,"撤退战报");
            foreach(var side in new[]{b.Assault,b.Garrison})
                Need(Useful(side.Expended) && Useful(side.RequestedRounds) && Useful(side.AvailableRounds) &&
                    side.Expended<=side.AvailableRounds+.001 && side.AvailableRounds<=side.RequestedRounds+.001,"参战弹药");
            Need(Aviation(b.Assault.Aviation) && Aviation(b.Garrison.Aviation) &&
                Gear(b.Assault.Materiel) && Gear(b.Garrison.Materiel),"航空支援与装备损失");
            if(b.Pending is {} open)
                Need(b.Active && open.Hours is >0 and <=23 && open.Hours<=S.Hour &&
                    open.FrictionA is >=.90 and <=1.10 && open.FrictionB is >=.90 and <=1.10 &&
                    Useful(open.PreviousA) && Useful(open.PreviousB) && open.PreviousA<=b.LossA &&
                    open.PreviousB<=b.LossB && open.PreviousPrisoners>=0 && open.PreviousPrisoners<=b.Prisoners &&
                    Useful(open.SpentA) && Useful(open.SpentB) && open.SpentA<=open.NeedA+.001 &&
                    open.SpentB<=open.NeedB+.001 && Gear(open.GearA) && Gear(open.GearB),"未结算的交火记录");
            int previous=b.BeganAt-1;
            foreach(var sample in b.DailyLog)
            {
                int stamp=sample.Day*24+sample.Hour;
                Need(Clock(sample.Hour) && sample.Hours is >=0 and <=24 && stamp>previous && stamp<=TotalHours && sample.Day<=b.Last && Fraction(sample.Advance) &&
                    Fraction(sample.AttackerOrg) && Fraction(sample.DefenderOrg) && Fraction(sample.AttackerStock) &&
                    Fraction(sample.DefenderStock) && Useful(sample.Attack) && Useful(sample.Defense) &&
                    Useful(sample.LostA) && Useful(sample.LostB) && sample.Prisoners>=0 &&
                    Useful(sample.FireA) && Useful(sample.FireB) && Useful(sample.NeedA) && Useful(sample.NeedB) &&
                    sample.FireA<=sample.NeedA+.001 && sample.FireB<=sample.NeedB+.001 &&
                    Gear(sample.GearA) && Gear(sample.GearB) && Sorties(sample.AirA,sample.LostB) &&
                    Sorties(sample.AirB,sample.LostA) && sample.CommittedA>=0 && sample.CommittedB>=0 &&
                    (sample.AttackOrder=="" || FieldMethods.TryGetValue(sample.AttackOrder,out var atk) && atk.Attack) &&
                    (sample.DefenseOrder=="" || FieldMethods.TryGetValue(sample.DefenseOrder,out var def) && !def.Attack),
                    "逐日战况");
                previous=stamp;
            }
            Need(b.Instructions.Count<=200 && b.Instructions.All(v=>
                (v.Tag==b.Attacker || v.Tag==b.Defender) && FieldMethods.TryGetValue(v.Code,out var method) &&
                method.Attack==(b.Attacker==v.Tag) && v.Day>=b.Begin && v.Day<=b.Last && Clock(v.Hour) && v.StartsAt-1<=TotalHours &&
                v.Through==v.Day+method.Days && v.Cost==method.Cost && Useful(v.Cargo)) &&
                (b.Assault.Tactic=="" || FieldMethods.ContainsKey(b.Assault.Tactic)) &&
                (b.Garrison.Tactic=="" || FieldMethods.ContainsKey(b.Garrison.Tactic)),"战术命令");
            Need(b.Troops.All(t=>t.Unit>0 && Tag(t.Tag) && Land(t.At) && UnitKinds.Contains(t.Type) &&
                t.Role is "defend" or "attack" or "lead" or "support" && t.Leader>=0 && t.Leader<=12 &&
                t.Committed>=0 && t.Committed<=t.Divisions && t.Divisions>0 && Fraction(t.Org) &&
                Fraction(t.Strength) && Useful(t.Loss) && Clock(t.JoinedHour) && t.Joined>=b.Begin && t.Joined<=D &&
                (t.Left<0 || t.Left>=t.Joined && t.Left<=D)),"参战编组");
            foreach(var t in b.Troops)
            {
                Need(Useful(t.Expended) && Useful(t.Loaded) && Useful(t.RequestedRounds) && t.Loaded<=t.RequestedRounds+.001,
                    "部队耗弹");
                Need(Gear(t.Materiel) && t.Line!=null && t.Rotation is "auto" or "priority" or "reserve" && t.Swap>=0 && t.Swap<=t.Line.Length &&
                    t.LastRelief<=D && t.Reliefs>=0,"轮换指令");
                // Earlier saves have only corps averages. The first muster
                // after loading builds their roster from those averages.
                if(t.Line.Length==0)continue;
                Need(t.Line.Length==t.Divisions && t.PerDivision>=8 && t.PerDivision*t.Committed==t.Width &&
                    t.Line.All(p=>p!=null && Fraction(p.Strength) && Fraction(p.Org) && Useful(p.LastShock) &&
                        Useful(p.Loss) && Useful(p.LastLoss) && p.LastLoss<=p.Loss+.01 &&
                        p.Entered<=D && p.LastOut<=D && p.Days>=0 && p.Hours>=0 && Clock(p.ReadyHour) && p.ReadyOn>=0 && p.ReadyOn<=D+4) &&
                    t.Line.Count(p=>p.OnLine)==t.Committed &&
                    Math.Abs(t.Line.Average(p=>p.Org)-t.Org)<1e-6 &&
                    Math.Abs(t.Line.Average(p=>p.Strength)-t.Strength)<1e-6 &&
                    Math.Abs(t.Line.Sum(p=>p.Loss)-t.Loss)<.01,"师级战损与投入正面");
            }
        }
        Need(S.Movements.All(m=>Clock(m.StartHour) && Land(m.From) && Land(m.To) && Tag(m.Side)) &&
            S.Strikes.All(s=>Land(s.At) && Index(s.From) && Tag(s.Side) && Tag(s.Target) && Useful(s.Attack) &&
                Useful(s.Defense) && Useful(s.Lost) && Useful(s.Intercepted) && Fraction(s.Damage)),"军队位置");
        Need(S.Orders.All(o=>Tag(o.Side) && Tag(o.Target)),"外交指令");
        Need(S.PriorNotes.All(n=>!n.Pending && n.Notice==0) &&
            S.Notes.Concat(S.PriorNotes).All(n=>Negotiations.TryGetValue(n.Key,out var t) && Land(n.At) && n.Parcels.All(Land) &&
            n.Parcels.Distinct().Count()==n.Parcels.Length && n.Opened>=0 && n.Opened<=D && n.Due>=n.Opened &&
            Clock(n.OpenedHour) && Clock(n.SentHour) && Clock(n.DueHour) && Clock(n.ClosedHour) && n.Due<=1001000 &&
            n.Opened*24+n.OpenedHour<=TotalHours && n.Sent*24+n.SentHour<=TotalHours && n.Closed*24+n.ClosedHour<=TotalHours &&
            Enum.IsDefined(n.State) && n.Sent>=-1 && n.Sent<=D && (n.Pending?n.Closed==-1:n.Closed>=n.Opened && n.Closed<=D) &&
            (n.Notice==0 || n.Pending && S.Choices.Any(q=>q.Id==n.Notice && q.Brief==n.Key && t.Includes(q.Tag)))) &&
            S.Notes.Select(n=>n.Key).Distinct().Count()==S.Notes.Count,"外交照会");
        Need(S.Choices.All(q=>Clock(q.ExpireHour) && q.Expire is >=0 and <=1001000 && Dilemmas.ContainsKey(q.Key) && Tag(q.Tag) && Optional(q.Other) &&
            (q.Key!="negotiation" || Note(q.Brief) is {Pending:true} n && n.Notice==q.Id) &&
            Optional(q.Requester) && (q.Key is "call" or "joint" or "joinfront" or "ultimatum"?Tag(q.Other):true) &&
            Land(q.At)),"内阁议题");
        static bool Same(double x,double y)=>Math.Abs(x-y)<.00001;
        bool SafePath(Waybill f)
        {
            if(!Index(f.Origin) || !Index(f.Destination) || !Useful(f.RoadKm) || f.RoadKm>f.Km ||
                f.RelayTrack.Length>4096 || f.RelayStops.Length>32 || !f.RelayTrack.All(Land) ||
                !f.RelayStops.All(Land))return false;
            if(f.RelayTrack.Length>0)
            {
                if(f.RelayStops.Length<2 || f.Stations.Length!=2 || f.RelayTrack[0]!=f.RelayStops[0] ||
                    f.RelayTrack[^1]!=f.RelayStops[^1] || f.Stations[f.Waters.Length>0?1:0]!=f.RelayStops[0])return false;
                for(int j=1;j<f.RelayTrack.Length;j++)
                    if(!Map[f.RelayTrack[j-1]].Adjacent.Contains(f.RelayTrack[j]))return false;
            }
            else if(f.RelayStops.Length!=0 || f.RoadKm!=0)return false;
            if(f.Route is not ("海运" or "绕航"))
                return f.Waters.Length==0 && f.Hulls==0 && f.Stations.Length%2==0;
            if(f.Waters.Length<1 || f.Stations.Length!=2 || f.Stations[0]==f.Stations[1] ||
                Oceans.Harbor[f.Stations[0]]!=f.Waters[0] || Oceans.Harbor[f.Stations[1]]!=f.Waters[^1])return false;
            for(int i=1;i<f.Waters.Length;i++)
            {
                int a=f.Waters[i-1],b=f.Waters[i];
                if(!Oceans.Lanes.Any(link=>link.From==a && link.To==b || link.To==a && link.From==b))return false;
            }
            return true;
        }
        bool ConsistentFreight(Relation deal)
        {
            if(deal.Freight is not {} f)return true;
            return deal.Kind is "trade" or "aid" && f.Day>=deal.Start && f.Day<=D &&
                f.Route==deal.Route && f.Route is "中断" or "陆运" or "海运" or "绕航" &&
                f.Stations is {Length:<=1024} && f.Stations.All(Land) && f.Waters.Length<=Oceans.Waters.Length &&
                f.Waters.All(i=>i>=0 && i<Oceans.Waters.Length) && Index(f.At) &&
                SafePath(f) &&
                Fraction(f.Efficiency) && Useful(f.Km) && Useful(f.Loaded) && Useful(f.ExporterHulls) && Useful(f.ImporterHulls) &&
                f.Loaded<=deal.Amount+.00001 && Same(f.Loaded,deal.Shipped) && Same(f.Received,deal.Delivered) &&
                Same(f.Received,f.Loaded*f.Efficiency) && Same(f.Payment,deal.Kind=="trade"?deal.Delivered*ImportPrice:0) &&
                Same(f.Hulls,f.Waters.Length>0?VoyageCycles(f.Km-f.RoadKm)*.58*f.Loaded*CargoWeight(deal.Goods):0);
        }
        Need(S.Agreements.All(r=>ConsistentFreight(r) && Tag(r.A) && Tag(r.B) && r.A!=r.B && Useful(r.Amount) &&
            (!r.Relief || r.Kind=="aid" && Products.Contains(r.Goods)) &&
            (r.Relay=="" || r.Kind=="aid" && r.Relay.Length<=40) &&
            (r.Kind switch { "trade"=>Raw.Contains(r.Goods),
                "aid"=>r.Goods is "guns" or "planes" or "trucks" or "tanks" or "oil",
                "pact" or "truce" or "access"=>true,"base"=>Optional(r.Goods) && r.A!=r.Goods && r.B!=r.Goods &&
                    (r.Stations.Length==0 || r.Stations.All(i=>Land(i) && Map[i].IsHub) &&
                        r.Stations.Distinct().Count()==r.Stations.Length),_=>false })),"外交协议");
        Need(S.Resistance!=null && S.Resistance.All(row=>row.Value is {} m && Tag(row.Key) &&
            m.Home==row.Key && Tag(m.Invader) && m.Home!=m.Invader && Optional(m.Sponsor) &&
            m.Participants is {Length:>0} && m.Participants.Length<=Nations.Count &&
            m.Participants.All(t=>Tag(t) && t!=m.Home) && m.Participants.Contains(m.Invader) &&
            m.Participants.Distinct().Count()==m.Participants.Length && m.Formed>=0 && m.Formed<=D &&
            m.People is >=0 and <=160000 && m.Weapons is >=0 and <=1000000 && m.Received>=0 &&
            m.Organization is >=0 and <=100 && m.Actions>=0 && m.LastAction>=-1 && m.LastAction<=D &&
            m.LastDrop>=-1 && m.LastDrop<=D && Index(m.Hideout) && Index(m.LastAt) &&
            (m.Hideout==0 || Map[m.Hideout].Tag==m.Home) &&
            (m.Actions==0?m.LastAt==0 && m.LastAction<0:m.LastAction>=m.Formed && m.LastAt>0 && Map[m.LastAt].Tag==m.Home)),
            "占领区抵抗记录");
        Need(S.MerchantLosses!=null && S.MerchantLosses.All(r=>r.Zone>=0 && r.Zone<Oceans.Waters.Length &&
            Tag(r.Raider) && Tag(r.Flag) && r.Flag!=r.Raider && r.Day>=0 && r.Day<=D && Useful(r.Sunk)),"运输船损失记录");
        Need(S.Hour is >=0 and <24 && S.Journal!=null,"时钟或日志");
        var issues=S.News.Concat(S.Journal).Select(a=>a.Id).ToHashSet();
        Need(issues.Count==S.News.Count+S.Journal.Count && S.Clippings.All(issues.Contains) &&
            S.Clippings.Distinct().Count()==S.Clippings.Count,"收藏夹");
        Need(S.News.Count>0 && S.NextNotice>0 && S.News.Concat(S.Journal).All(n=>n.Id>0 && n.Id<S.NextNotice && Index(n.At) &&
            n.Zone>=-1 && n.Zone<Oceans.Waters.Length && (n.Zone<0 || n.At==0) && n.Battle>=0 && n.Battle<S.NextBattle && n.Conflict>=0 && n.Conflict<S.NextWar && n.Captured>=0 && n.ShipsLost>=0 && n.AircraftLost>=0 && n.Evidence!=null &&
            n.Day>=0 && n.Day<=D && n.Hour is >=0 and <24 && (n.Day<D || n.Hour<=S.Hour) && Optional(n.Actor) && Optional(n.Other) && n.Photo>=0 && n.Photo<PhotoCount),"新闻索引");
    }
}
