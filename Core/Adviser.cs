using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed record Candidate(string Command,string Topic,string Reason);
public sealed record TripLeg(int From,int To,string Name,double Km,int Days,string Travel,double Supply,bool Enemy,int Hours,string Crossing);
public sealed partial class Desk
{
    private static readonly string[] Stores=["guns","tanks","trucks","planes","ships","convoys","fuel","steel","rubber","coal"];
    private Reply Forecast(Army unit,int goal)
    {
        var c=Me;
        int start=unit.At;
        var route=Game.Route(c,start,goal,true);
        if(goal!=start && route.Count==0)return Reply.No("现有通行权和运输条件下没有连续路线");
        var result=new List<TripLeg>();
        GearLoss wear=default;
        int total=0;
        foreach(int next in route)
        {
            bool enemy=!Game.Friendly(c,next),sea=!Map[start].Adjacent.Contains(next);
            double km=sea?Game.SailingKm(c,start,next):Distance(start,next);
            if(!double.IsFinite(km))return Reply.No("无法通过目标航道");
            int hours=enemy?0:Game.LegHours(c,unit,start,next);
            if(!sea && !enemy)wear+=Game.MarchAttrition(c,unit,start,next,incurred:wear);
            total+=hours;
            result.Add(new(start,next,Map[next].Name,Math.Round(km,1),(hours+23)/24,enemy?"接敌":sea?"海运":"行军",
                enemy?0:Math.Round(Game.SupplyAt(c,next),3),enemy,hours,Rivers.Crossing(start,next)?.Name??""));
            start=next;
        }
        int arrival=Game.TotalHours+total+(route.Count>0?1:0);
        string date=Format(arrival/24,arrival%24);
        double risk=result.Where(r=>!r.Enemy).Select(r=>r.Supply).DefaultIfEmpty(1).Min();
        bool hostile=result.Any(r=>r.Enemy);
        double distance=result.Sum(s=>s.Km);
        return Reply.Yes($"{unit.Name} · {route.Count} 段 · {distance:N0} 公里 · 最低补给 {risk:P0}\n"+
            (hostile?"预计接敌 ":"预计抵达 ")+date+"，按当前补给与速度估算，战斗另计\n"+
            $"按当前天气和配发状况估算沿途折损  {wear.Text}\n"+
            string.Join(" → ",result.Select(s=>s.Name+(s.Crossing==""?"":" 渡"+s.Crossing)+(s.Enemy?" 接敌":" "+Elapsed(s.Hours)))),
            new{unit.Id,unit.At,goal,date,hours=total,days=(total+23)/24,km=distance,hostile,weakestSupply=risk,wear,legs=result});
    }

    private Reply Trial()
    {
        if(_args.Length<2)return Reply.No("请附上试算的命令");
        string command=string.Join(' ',_args.Skip(1));
        var name=Canonical(Tokens(command).FirstOrDefault()??"");
        if(name is "preview" or "load" or "save" or "new" or "state" or "saves")
            return Reply.No("试算只接受单条战局命令，不包含存档或嵌套试算");
        var copy=new Desk(Simulation.Deserialize(Game.Serialize()));
        var result=copy.Run(command);
        if(!result.Ok)return result;
        var now=copy.Game.Player;
        var details=now==null?null:copy.Facts(now);
        return Reply.Yes("试算 · "+result.Message+"\n现有战局保持原状",
            new{command,before=Game.Today,after=copy.Game.Today,beforeTime=Game.Timestamp,afterTime=copy.Game.Timestamp,player=copy.S.Player,
                details,result=result.Data,orders=now?.Armies.Where(a=>a.Order!="auto").ToArray()});
    }
    private Reply ToCondition()
    {
        string reason=One(1,"decision","battle","war","peace","tech","event","end");
        int maxHours=Duration(2,365);
        var player=Game.Player;
        bool local=player!=null;
        if(!local && reason is "decision" or "tech")return Reply.No("这个条件需要先接管政权");
        bool Involved(War w)=>player==null || w.Involves(player.Tag);
        int first=S.NextNotice,tech=player?.Technologies.Count??0;
        int ended=S.Wars.Count(w=>!w.Active && Involved(w)),wars=S.NextWar;
        bool Bulletin()
        {
            for(int j=S.News.Count-1;j>=0 && S.News[j].Id>=first;j--)
                if(local?ClockPolicy.Bulletin(S.News[j],S.Player):S.News[j].Severity>=3)return true;
            return false;
        }
        bool Trigger(Simulation game)=>reason switch
        {
            "decision"=>S.Choices.Any(q=>q.Tag==S.Player),
            "battle"=>S.Battles.Any(b=>!local || b.Attacker==S.Player || b.Defender==S.Player),
            "war"=>S.Wars.Any(w=>w.Id>=wars && Involved(w)),
            "peace"=>S.Wars.Count(w=>!w.Active && Involved(w))>ended,
            "tech"=>player!.Technologies.Count>tech,
            "event"=>Bulletin(),
            _=>S.EndDay>=0
        };
        bool Stop(Simulation game)=>Trigger(game) || player?.Defeated==true || S.EndDay>=0 ||
            local && S.Choices.Any(q=>q.Tag==S.Player);
        int elapsedHours=Stop(Game)?0:Game.AdvanceHours(maxHours,Stop);
        int elapsed=elapsedHours/24;
        string status=Trigger(Game)?reason:player?.Defeated==true?"defeat":S.EndDay>=0?"end":S.Exercise?.Finished==true?"exercise":elapsedHours>=maxHours?"limit":"decision";
        return Reply.Yes($"推进 {Elapsed(elapsedHours)} · {Game.Timestamp} · 停止条件 {status}",
            new{requested=reason,stopped=status,elapsed,elapsedHours,Game.Timestamp,agenda=S.Choices.Where(q=>q.Tag==S.Player).ToArray(),
                recent=S.News.Where(n=>n.Id>=first && n.Severity>=2).TakeLast(10).ToArray()});
    }

    private IEnumerable<Candidate> Proposals()
    {
        if(Game.Player is not {Active:true} c)
        {
            foreach(var nation in Game.Active.Where(n=>n.Def.GreatPower))yield return new("tag "+nation.Tag,"入门","接管"+nation.Name);
            yield return new("step 30","时间","继续观察各国内阁的选择");yield break;
        }
        foreach(var choice in S.Choices.Where(q=>q.Tag==c.Tag))
        {
            var review=Game.Examine(choice);
            if(review.FirstAllowed)yield return new($"decide {choice.Id} a","内政",review.Decision.First);
            if(review.SecondAllowed)yield return new($"decide {choice.Id} b","内政",review.Decision.Second);
        }
        if(c.Studies.Count<c.ResearchSlots)
            foreach(var t in Simulation.Techs.Values.Where(t=>t.Available(c) && !c.Studies.Any(p=>p.Id==t.Id)))
                yield return new("research "+t.Id,"内政",t.Name+" · "+t.Effect);
        if(c.Building.Count<6)
        {
            var locations=Game.Lands(c.Tag).Where(id=>Map[id].IsHub).OrderByDescending(i=>Map[i].Value).Take(6).ToArray();
            foreach(var kind in new[]{"arms","civil","rail","fort","refinery","airfield"})
            {
                int at=locations.FirstOrDefault(i=>Simulation.Level(Game.R(i),kind)+c.Building.Count(b=>b.At==i && b.Kind==kind)<Simulation.Buildings[kind].Max);
                if(at>0)yield return new($"build {kind} {at}","内政",Map[at].Name+" · "+Simulation.Buildings[kind].Hint);
            }
        }
        if(c.Recruits.Count<20 && Game.R(c.Capital).Control==c.Tag)
            foreach(var (kind,model) in Simulation.Divisions)
                if((model.Requires=="" || c.Has(model.Requires)) && c.Reserves>=Army.Size(kind) &&
                    c.Guns>=model.Guns && c.Tanks>=model.Tanks && c.Trucks>=model.Trucks)
                    yield return new("train "+kind+" 1","军事",$"训练一个{Simulation.UnitName(kind)}师，{model.Days} 天");
        foreach(var army in c.Armies)
        {
            if(army.Order!="auto")yield return new("auto "+army.Id,"指挥",army.Name+" 恢复参谋部调度");
            if(army.Order is "plan" or "front" && !army.Executing)
                yield return new("execute "+army.Id,"军事",army.Name+" 开始执行计划");
            if(c.AtWar && army.To==0)
                foreach(int tile in Map[army.At].Adjacent.Where(i=>c.Hostile(Game.R(i).Control)).Take(3))
                    yield return new($"attack {army.Id} {tile}","军事",army.Name+" 可进攻 "+Map[tile].Name);
        }
        if(c.AtWar && !c.Decisions.Contains("delegate"))yield return new("delegate on","军事","委托自动进攻，同时保留手动命令");
        foreach(var o in c.Officers.Where(o=>o.Cooldown<=S.Day && Simulation.Assigned(c,o.Id)>0))
        {
            if(o.Rank<5 && o.Merit>=o.Required && c.CommandPower>=20)yield return new($"promote {o.Id}","指挥",o.Name+" 达到晋升条件");
            foreach(var (action,d) in Simulation.Directives)
                if(c.CommandPower>=d.Cost && (c.AtWar || action=="march" && c.Armies.Any(a=>a.Leader==o.Id && a.Route.Count>0)))
                    yield return new($"ability {o.Id} {action}","指挥",o.Name+" · "+d.Name+" · "+d.Effect);
        }
        foreach(var motion in S.Orders.Where(m=>m.Side==c.Tag && m.Due<=Game.D && m.Kind=="justify"))
            if(Game.MayFight(c,Game.C(motion.Target)))yield return new("declare "+motion.Target,"外交","对"+Name(motion.Target)+"的战争理由已准备完成");
        yield return new("rununtil decision 30","时间","推进至待选议题或 30 天后");
    }

    private string BattleText(Engagement b)
    {
        string title=$"#{b.Id} · {Map[b.From].Name} → {Map[b.To].Name}   {b.Attacker} {b.Attack:0.0} / {b.Defender} {b.Defense:0.0}   推进 {b.Progress:P0}";
        if(b.Unopposed)title+="   未遇守军"+(Game.ApproachHours(b) is {} hours?$"   预计 {Simulation.AtHour(Game.TotalHours+hours)} 抵达":"");
        string line=$"{b.Ground} · {b.Weather} · {b.Directions} 个方向 · 正面 {b.Assault.Width}/{b.Width} 对 {b.Garrison.Width}/{b.Width}";
        line+=$"   弹药 {b.Assault.Ammo:P0} / {b.Garrison.Ammo:P0}";
        var units=b.Troops.Where(t=>t.Left<0).Select(t=>
            $"{t.Tag} #{t.Unit} {t.Name} {t.Committed}/{t.Divisions} 师  组织 {t.Org:P0}  兵力 {t.Strength:P0}  装备 {t.Kit:P0}  补给 {t.Supply:P0}  损失 {t.Loss:0}");
        var orders=b.Instructions.TakeLast(4).Select(i=>
            $"{i.Tag}  {Simulation.FieldMethods[i.Code].Name}  {Simulation.AtHour(i.StartsAt)} 至 {Simulation.AtHour(i.EndsAt)}");
        return title+"\n"+line+"\n"+string.Join("\n",orders.Concat(units));
    }

    private static string StationText(Simulation.SupplyStop stop)=>
        (stop.At==0?"":$"#{stop.At} ")+$"{stop.Name} · {stop.Role}  需求 {stop.Demand:0.0} / 运力 {stop.Capacity:0.0}  通过 {stop.Share:P0}"+
        (stop.MotorCapacity>0?$"  其中车队 {stop.MotorCapacity:0.0}":"");
    private Reply AnalysisDesk(string verb)
    {
        switch(verb)
        {
            case "date":return Reply.Yes($"{Game.Timestamp}  第 {Game.D} 天 · 种子 {S.Seed}",new{date=Game.Today,S.Day,Game.Hour,Game.Timestamp,Game.TotalHours,S.Seed});
            case "preview":return Trial();
            case "rununtil":return ToCondition();
            case "actions":
                var entries=Proposals().Where(i=>Arg(1)=="" || i.Topic==Arg(1)).ToArray();
                return Reply.Yes(entries.Length==0?"当前没有符合条件的建议":string.Join("\n",entries.Select(i=>i.Command+"   "+i.Reason)),entries);
            case "forecast":
                int id=Number(1,1);
                return Me.Armies.Find(u=>u.Id==id) is {} army?Forecast(army,Loc(2)):Reply.No("军号不属于当前政权");
            case "odds":
                var estimate=Game.Estimate(Me,ListOfUnits(1),Loc(2),out var estimateData);
                return estimate.Ok?Reply.Yes(estimate.Message+"\n"+BattleText(estimateData!),estimateData):estimate;
            case "portexit":
                var lift=Game.SeaExit(Me,Loc(1),Arg(2)==""?0:Loc(2));
                return Reply.Yes(lift.Summary,lift);
            case "retreats":return RetreatDesk();
            case "breakoff":return Game.BreakOff(Me,Loc(1),Arg(2)==""?0:Loc(2));
            case "combatlog":
                string side=Key(1)=="all"?"":Arg(1)==""?S.Player:NationAt(1).Tag;
                int count=Number(2,1,144,12);
                var reports=S.BattleReports.AsEnumerable().Reverse().Where(e=>Game.GroundBattleShared(e) && (side=="" || e.Involves(side))).Take(count).ToArray();
                return Reply.Yes(reports.Length==0?"暂无战报":string.Join("\n",reports.Select(e=>
                    $"#{e.Id} {Format(e.Finish,e.FinishHour)}  {e.Attacker} → {Map[e.To].Name}  {e.Defender}  {e.Reason}  双方损失 {e.LossA:0}/{e.LossB:0}  被俘 {e.Prisoners}")),reports);
            case "combatstats":
                var armyOwner=Arg(2)==""?Me:NationAt(2);
                var design=armyOwner.Designs.Find(d=>d.Id==Key(1));
                var type=design?.Type??One(1,Simulation.UnitKinds);
                var stats=Game.Characteristics(armyOwner,type,design);
                return Reply.Yes($"{armyOwner.Tag} · {design?.Name??Simulation.UnitName(type)+"师"}  正面 {stats.Width}  对软 {stats.Soft:0.0}  对硬 {stats.Hard:0.0}  突破 {stats.Breakthrough:0.0}  防御 {stats.Guard:0.0}  装甲 {stats.Armor:0}  穿甲 {stats.Piercing:0}",stats);
            case "rotation":return Game.DeployLine(Me,Number(1,1),Key(2),Number(3,1,10000,0));
            case "intel":
                var watched=NationAt(1);
                var viewer=NationAt(2,Game.Player);
                var intel=Game.Intelligence(viewer,watched,!S.Fog || Game.Player==null);
                return Reply.Yes($"{viewer.Name} 对 {watched.Name} 的研判   信息覆盖 {intel.Confidence:P0}   {intel.Evidence}\n"+
                    $"陆军 {intel.Divisions.Display} 师   目视 {intel.Visible} 师   军工 {intel.Mills.Display}   战机 {intel.Airframes.Display}   舰艇 {intel.Fleet.Display}",intel);
            case "recon":
                var airDesk=NationAt(1,Game.Player);
                var reportsIn=airDesk.Reports.AsEnumerable().Reverse().ToArray();
                return Reply.Yes(reportsIn.Length==0?"近两周暂无航报":string.Join("\n",reportsIn.Select(r=>
                    $"{Format(r.Day)}  第 {r.Wing} 联队  {Map[r.Home].Name} → {Map[r.At].Name}  {r.Weather}  损失 {r.Lost:0.0} 架\n"+
                    string.Join("  ",r.Positions.Select(p=>$"{Map[p.At].Name} {p.Divisions} 师")))),reportsIn);
            case "staging":
                var against=NationAt(1);
                var planner=Arg(2)==""?Me:NationAt(2);
                if(planner==against)return Reply.No("请选择其他目标政权");
                var study=Game.StudyCampaign(planner,against);
                return Reply.Yes(study.Summary+(study.Staging==0?"":$"\n当前道路 {study.Roads:P0}   预计日需 {study.FuelDemand:N1}   可靠来源 {study.AssuredOil:N1}"+
                    "\n"+(study.Available?"具备展开条件，仍需独立判断外交局势":study.Wait)),study);
            case "forceplan":
                var subject=Arg(1)==""?Me:NationAt(1);
                var plan=Game.ForcePlan(subject);
                string training=plan.Batch>0?$"train {plan.Kind} {plan.Batch} {plan.At}":"暂无新训建议";
                return Reply.Yes($"{subject.Name} · 现役和在训 {plan.Existing} 师   建议 {plan.Target} 师   补员预留 {plan.ManpowerFloor:N0} 人\n"+
                    string.Join("\n",plan.Arms.Select(r=>$"{r.Name}  现役 {r.Active}    在训 {r.InTraining}    目标 {r.Goal}"))+
                    $"\n{plan.Training}\n{plan.Reason}\n{training}",plan);
            case "fueluse":
                var consumer=Arg(1)==""?Me:NationAt(1);
                var burn=Simulation.FuelUse(consumer);
                return Reply.Yes($"{consumer.Name} · 日需 {burn.Total:N2}  坦克 {burn.Tanks:N0} 辆  军用卡车 {burn.Trucks:N0} 辆\n"+
                    $"野战 {burn.Ground:N2}   空军 {burn.Air:N2}   舰队 {burn.Fleet:N2}   补给车队 {burn.Columns:N2}   民用 {burn.Civil:N2}   限行余 {consumer.RationDays} 天",burn);
            case "lineup":
                int rosterPoint=Loc(1),occurrence=Number(2,1,145,1);
                var roster=S.Battles.Concat(S.BattleReports.AsEnumerable().Reverse()).Where(Game.GroundBattleShared)
                    .Where(b=>b.To==rosterPoint).Skip(occurrence-1).FirstOrDefault();
                if(roster==null)return Reply.No("没有找到对应的交战梯队");
                int logged=roster.Active?Game.TotalHours:roster.Finish*24+roster.FinishHour;
                var lineup=new List<string>();
                foreach(var t in roster.Troops)
                {
                    lineup.Add($"{t.Tag} #{t.Unit} {t.Name}  投入 {t.Committed}/{t.Divisions} 师   "+
                        (t.Left>=0?"已离场":Simulation.DutyName(t.Rotation))+(t.Swap==0?"":$"  待换 第 {t.Swap} 师"));
                    for(int n=0;n<t.Line.Length;n++)
                    {
                        var p=t.Line[n];
                        string wait=p.ReadyAt>logged?" 至 "+Simulation.AtHour(p.ReadyAt):"";
                        lineup.Add($"  第 {n+1} 师  {p.StateAt(logged/24,logged%24)}{wait}   组织 {p.Org:P0}  兵力 {p.Strength:P0}  交火 {p.Hours} 时  损失 {p.Loss:0} 人");
                    }
                }
                return Reply.Yes(string.Join("\n",lineup),new{roster.Id,roster.To,roster.Last,roster.Width,roster.Troops});
            case "battleair":
                int airTile=Loc(1),which=Number(2,1,145,1);
                var airBattle=S.Battles.Concat(S.BattleReports.AsEnumerable().Reverse()).Where(Game.GroundBattleShared)
                    .Where(b=>b.To==airTile).Skip(which-1).FirstOrDefault();
                if(airBattle==null)return Reply.No("没有找到对应场次的战斗记录");
                var red=airBattle.Assault.Aviation;var blue=airBattle.Garrison.Aviation;
                static string ReportOf(string tag,AirAction air)
                {
                    string title=$"{tag}   出动 {air.Sorties:0.0} 架次   对地 {air.OnTarget:0.0}   损失 {air.Airframes:0.00} 架   "+
                        $"油料 {air.Fuel:0.00}   造成伤亡 {air.GroundLoss:0} 人";
                    var groups=air.Flights.Select(f=>$"  {(f.Base==0?"航母":Map[f.Base].Name)}  "+
                        (f.Wing==0?"统调":$"联队 #{f.Wing}")+$"  {f.Mission}  {f.Sorties:0.0} 架次   损失 {f.Lost:0.00}");
                    return title+"\n"+string.Join("\n",groups);
                }
                return Reply.Yes($"{Format(airBattle.Last)}    {Map[airTile].Name}\n"+
                    ReportOf(airBattle.Attacker,red)+"\n"+ReportOf(airBattle.Defender,blue),
                    new{airBattle.Id,airBattle.To,airBattle.Last,airBattle.Attacker,airBattle.Defender,assault=red,garrison=blue});
            case "combatdays":
                int point=Loc(1);
                int index=Number(2,1,145,1);
                var item=S.Battles.Concat(S.BattleReports.AsEnumerable().Reverse()).Where(Game.GroundBattleShared)
                    .Where(b=>b.To==point).Skip(index-1).FirstOrDefault();
                if(item==null)return Reply.No("没有找到对应场次的战斗记录");
                var exchanges=Game.FireReports(item);
                var logs=exchanges.Select(d=>
                    $"{Format(d.Day,d.Hour)}  {d.Weather}  交火 {d.Hours} 小时  进度 {d.Advance:P0}  火力 {d.Attack:0.0}/{d.Defense:0.0}  "+
                    $"投入 {d.CommittedA}/{d.CommittedB} 师  当日损失 {d.LostA:0}/{d.LostB:0} 人  架次 {d.AirA?.Sorties??0:0}/{d.AirB?.Sorties??0:0}\n"+
                    $"  攻方损失 {d.GearA.Text}    守方损失 {d.GearB.Text}    耗弹 {d.FireA:0.0}/{d.FireB:0.0} 份");
                return Reply.Yes(exchanges.Count==0?"这场战斗尚无交火记录":string.Join("\n",logs),
                    new{item.Id,item.Attacker,item.Defender,item.To,item.Outcome,dailyLog=exchanges,pending=item.Pending!=null});
            case "tactics":
                if(Arg(1)=="")
                    return Reply.Yes(string.Join("\n",Simulation.FieldMethods.Values.Select(m=>
                        $"{(m.Attack?"攻":"守")} {m.Code} · {m.Name} · {m.Cost} 指挥点，{m.Days} 天   {m.Effect}")),
                        Simulation.FieldMethods.Values);
                int battleAt=Loc(1);
                var action=S.Battles.FirstOrDefault(x=>x.To==battleAt && Game.GroundBattleShared(x));
                if(action==null)return Reply.No("该地块没有正在进行的战斗");
                var choices=Game.Tactics(Me,action);
                string headline=BattleText(action);
                return Reply.Yes(headline+"\n"+string.Join("\n",choices.Select(o=>
                    $"{o.Method.Code} · {o.Method.Name}   "+(o.Available?$"{o.Method.Cost} 指挥点，{o.Method.Days} 天":o.Block))),
                    new{action.Id,action.To,action.Attacker,action.Defender,action.Instructions,choices});
            case "tactic":
                int contactAt=Loc(1);
                var activeBattle=S.Battles.FirstOrDefault(x=>x.To==contactAt && Game.GroundBattleShared(x));
                return activeBattle==null?Reply.No("该地块没有正在进行的战斗"):Game.OrderTactic(Me,activeBattle,Key(2));
            case "battle":
                int tile=Loc(1);
                var at=S.Battles.Where(b=>(b.To==tile || b.From==tile) && Game.GroundBattleVisible(b)).ToArray();
                return Reply.Yes(at.Length==0?"该地块没有交战记录":string.Join("\n",at.Select(b=>
                    Game.GroundBattleShared(b)?BattleText(b):ContactText(b))),at.Select(VisibleEngagement).ToArray());
            case "depots":
                var railOwner=Arg(1)==""?Me:NationAt(1);
                var stops=Game.Lands(railOwner.Tag).Select(p=>Game.Junction(railOwner,p))
                    .OfType<Simulation.Railhead>().OrderBy(s=>s.Cost.HasValue).ThenBy(s=>s.Wait).ThenBy(s=>s.At).ToArray();
                return Reply.Yes(stops.Length==0?"尚无占领区铁路枢纽":string.Join("\n",stops.Take(36).Select(s=>
                    $"#{s.At} {s.Location} · 铁路 {s.Rail} · {s.Status}")),stops);
            case "bottlenecks":
                bool rush=Key(1)=="peak" || Key(2)=="peak";
                var carrier=Arg(1)=="" || Key(1)=="peak"?Me:NationAt(1);
                var nodes=Game.BusyStations(carrier,rush);
                return Reply.Yes(nodes.Length==0?"没有使用中的补给线":$"{carrier.Name} · {(rush?"满负荷预计":"今日")} {nodes.Count(n=>n.Share<1)} 处超载 · 运量折合步兵师/日\n"+
                    string.Join("\n",nodes.Take(36).Select(StationText)),nodes);
            case "supplyline":
                int site=Loc(1);var serving=NationAt(2,Game.Controller(site));
                var flow=Game.TraceSupply(serving,site);
                string heading=$"{serving.Name} → {Map[site].Name} · 补给 {flow.Delivery:P0}"+
                    (flow.ExtraKm>.01?$" · 避开拥堵，绕行 {flow.ExtraKm:0.#} km":"");
                return Reply.Yes(!flow.Linked?heading+" · 补给网不通":
                    heading+$" · 线路通过率 {flow.Share:P0} · 运量折合步兵师/日\n"+
                    string.Join("\n",flow.Stations.Select(StationText)),flow);
            case "supply" or "weather":
                int place=Loc(1);var owner=NationAt(2,Game.Controller(place));
                double km=Game.TransitKm(owner,place),ratio=Game.SupplyAt(owner,place);
                var sky=Game.Weather(place);double factor=Game.WeatherFactor(owner,place);
                var depot=Game.Junction(owner,place);
                var limited=Game.TraceSupply(owner,place).Bottleneck;
                return Reply.Yes($"{Map[place].Name} · {Map[place].Terrain} · {sky} · 行动 {factor:P0}\n"+
                    $"{owner.Name} 补给 {ratio:P0} · "+(double.IsFinite(km)?$"折算距离 {km:0} 公里":"补给网不通")+
                    (depot==null?"":" · "+depot.Status)+(limited==null?"":$" · {limited.Name}超载，通过率 {limited.Share:P0}"),
                    new{place,Map[place].Terrain,weather=sky,factor,owner.Tag,depot,bottleneck=limited,connected=double.IsFinite(km),
                        distance=double.IsFinite(km)?(double?)km:null,supply=ratio,reach=Game.SupplyReach(owner)});
            case "rank":
                string metric=Arg(1)==""?"divisions":One(1,"divisions","industry","fuel","ships","aircraft","losses");
                var ranking=Game.Active.Select(s=>new{s.Tag,s.Name,value=metric switch
                    {"industry"=>s.TotalFactories,"fuel"=>s.Fuel,"ships"=>s.Ships,"aircraft"=>s.Aircraft,"losses"=>s.Losses,_=>s.Divisions}})
                    .OrderByDescending(e=>e.value).ToArray();
                return Reply.Yes(string.Join("\n",ranking.Take(20).Select((r,i)=>$"{i+1}. {r.Name} {r.Tag}   {r.value:N0}")),ranking);
            case "templates":
                var models=Simulation.Divisions.Select(pair=>new{type=pair.Key,name=Simulation.UnitName(pair.Key),
                    men=Army.Size(pair.Key),equipment=pair.Value}).Concat(Game.Player?.Designs.Select(d=>
                    new{type=d.Id,name=d.Name,men=d.Men,equipment=d.Model})??[]).ToArray();
                return Reply.Yes(string.Join("\n",models.Select(m=>$"{m.type} {m.name}  {m.men:N0} 人 · {m.equipment.Days} 天")),models);
            case "buildings":
                int where=_args.Length>1?Loc(1):0;
                var buildings=Simulation.Buildings.Values.Select(b=>new{b.Id,b.Name,b.Cost,b.Max,b.Hint,
                    level=where>0?Simulation.Level(Game.R(where),b.Id):0}).ToArray();
                return Reply.Yes(string.Join("\n",buildings.Select(b=>$"{b.Id} {b.Name}   {b.level}/{b.Max}   造价 {b.Cost}")),buildings);
            case "factions":
                var groups=Game.Active.Where(y=>y.Bloc!="").GroupBy(y=>y.Bloc)
                    .Select(g=>new{name=g.Key,divisions=g.Sum(y=>y.Divisions),industry=g.Sum(y=>y.TotalFactories),tags=g.Select(y=>y.Tag).ToArray()}).ToArray();
                return Reply.Yes(string.Join("\n",groups.Select(g=>$"{g.name}  {g.divisions} 师  {string.Join(' ',g.tags)}")),groups);
        }
        return Readiness(NationAt(1,Game.Player),verb);
    }
    private Reply Readiness(Country c,string verb)
    {
        switch(verb)
        {
            case "inventory":
                var ledger=Simulation.Statements(c);
                return Reply.Yes(string.Join("\n",ledger.Select(r=>$"{Simulation.Goods(r.Item)}  库存 {r.Current:N1}  生产 {r.Made:N2}  "+
                    $"援入 {r.Inward:N1}  援外 {r.Outward:N1}  补充 {r.Replacements:N1}  征训 {r.Recruits:N1}  "+
                    $"战损 {r.Combat:N1}  折损 {r.Wear:N1}  日结 {r.Net:+0.0;-0.0;0}  待补 {r.Missing:N0}")),ledger);
            case "stockpile":
                var stores=Stores.Select(key=>new{id=key,name=Simulation.Goods(key),quantity=c.Stock(key)}).ToArray();
                return Reply.Yes(string.Join("\n",stores.Select(r=>$"{r.id} · {r.name}   {r.quantity:N0}")),stores);
            case "resources":
                var resources=Simulation.Raw.Select(key=>new{id=key,supply=Simulation.Extraction(c,key),need=Simulation.Demand(c,key),stock=c.Stock(key)}).ToArray();
                return Reply.Yes(string.Join("\n",resources.Select(r=>$"{r.id}   日产 {r.supply:0.0}   日需 {r.need:0.0}   现存 {r.stock:N0}")),resources);
            case "construction":
                var jobs=c.Building.Select((b,n)=>new{index=n+1,b.Kind,b.At,b.Done,cost=Simulation.BuildCost(b)}).ToArray();
                return Reply.Yes($"{c.Name} · 工程 {jobs.Length}\n"+string.Join("\n",jobs.Select(b=>
                    $"{b.index}  {Simulation.Buildings[b.Kind].Name} · {Map[b.At].Name} · {b.Done:0}/{b.cost:0}")),jobs);
            case "training":
                var recruits=c.Recruits.Select((r,n)=>new{index=n+1,r.Kind,r.Count,r.At,r.Days,r.Design,finish=Format(Game.D+r.Days)}).ToArray();
                return Reply.Yes($"{c.Name} · 训练 {recruits.Length}\n"+string.Join("\n",recruits.Select(r=>
                    $"{r.index}  {r.Design?.Name??Simulation.UnitName(r.Kind)} ×{r.Count} · {Map[r.At].Name} · {r.finish}")),recruits);
            case "laws":
                var bills=Game.LawOptions(c);
                return Reply.Yes($"征兵法 {c.Conscription} · {Simulation.DraftNames[c.Conscription]}\n经济法 {c.Economy} · {Simulation.EconomyNames[c.Economy]}"+
                    string.Concat(bills.Select(b=>$"\n{(b.Draft?"draft":"economy")} {b.Level}  {b.Name}   "+
                        (b.Available?b.Cost+" 政治点":b.Restriction)+$"   稳定 {b.Stability:0.#}   民工 {b.Civil:N1}  军工 {b.Military:N1}"+
                        (b.Draft?$"   待报到 {b.Pending:N0}  约 {b.Days} 天":""))),
                    new{c.Economy,c.Conscription,Simulation.DraftNames,Simulation.DraftRates,Simulation.EconomyNames,options=bills});
            case "peaceoffers":
                var options=c.Rivals.Select(tag=>Game.C(tag)).Select(x=>new{x.Tag,x.Name,x.Fatigue,x.VictoryLoss,
                    accepts=S.FreeDiplomacy || x.Fatigue+x.VictoryLoss*65>=35}).ToArray();
                return Reply.Yes(options.Length==0?"未处于战争状态":string.Join("\n",options.Select(o=>
                    $"{o.Name} · {(o.accepts?"可以议和":"仍有战意")}   疲劳 {o.Fatigue:0.0}  失地 {o.VictoryLoss:P0}")),options);
            case "losses":
                return Reply.Yes($"{c.Name}   陆军损失 {c.Losses:N0} 人  船只 {c.NavalLosses:0.0}  飞机 {c.AirLosses:N0}",
                    new{c.Losses,c.NavalLosses,c.AirLosses,c.Displaced,c.Fatigue,wars=S.Wars.Where(w=>w.Involves(c.Tag)).Select(w=>
                        new{w.Id,enemy=w.Other(c.Tag),w.Active,lost=c.Tag==w.A?w.LossA:w.LossB})});
            case "frontorders":
                if(!Game.SharesGround(c))return Reply.No("无法取得对方的内部调令");
                var fronts=Game.Fighting.Where(w=>w.Involves(c.Tag)).SelectMany(w=>
                    w.For(c.Tag).Fronts.Select(f=>new{war=w.Id,enemy=w.Other(c.Tag),phase=Game.FrontPhase(f),front=f,
                        states=f.Orders.Select(o=>new{o.Lead,o.Battle,phase=Game.OrderState(o)}).ToArray()})).ToArray();
                return Reply.Yes(fronts.Length==0?"尚无参谋部绘制的战线":string.Join("\n",fronts.Select(item=>
                    $"{c.Tag} / {item.enemy}   "+Game.DescribeFront(item.front))),fronts);
            case "fronts":
                var lines=c.Rivals.Select(enemy=>
                {
                    var sites=Game.Lands(c.Tag).Where(i=>Map[i].Adjacent.Any(j=>Game.R(j).Control==enemy)).ToArray();
                    var war=Game.Conflict(c.Tag,enemy)!;
                    return new{enemy,sites,losses=war.A==c.Tag?war.LossA:war.LossB,
                        divisions=c.Armies.Where(a=>a.Theatre==enemy).Sum(a=>a.Divisions),
                        battles=S.Battles.Count(b=>b.War==war.Id),posture=Game.InspectSector(c,enemy)};
                }).ToArray();
                return Reply.Yes(lines.Length==0?"暂无战线":string.Join("\n",lines.Select(g=>
                    $"{g.enemy} · 接壤 {g.sites.Length} 块   分配 {g.divisions} 师   交战 {g.battles} 处\n"+
                    $"  {g.posture.Assessment}  抵达前沿 {g.posture.OnLine} 师  可机动 {g.posture.Fit} 师  断供 {g.posture.CutOff} 师  轮换 {g.posture.Reorganizing} 师")),lines);
            case "brief":
                var neighbors=Game.Neighbors(c.Tag).ToArray();
                var risks=c.Armies.Where(a=>a.Supply<.5 || a.Org<.36 || a.Strength<.7).Select(a=>new{a.Id,a.At,a.Supply,a.Org,a.Strength}).ToArray();
                var demands=Simulation.Raw.Where(x=>Simulation.Extraction(c,x)<Simulation.Demand(c,x)).ToArray();
                var pending=S.Choices.Where(q=>q.Tag==c.Tag).ToArray();
                return Reply.Yes($"{c.Name} · {Game.Timestamp} · {c.Divisions} 师 · {c.Rivals.Count} 个敌国\n"+
                    $"需要整补 {risks.Length} 支 · 原料缺口 {string.Join(' ',demands)} · 待决 {pending.Length} 项\n{c.Plan}   {c.PlanReason}",
                    new{country=Facts(c),pending,risks,demands,neighbors,threats=S.Orders.Where(o=>o.Target==c.Tag),gameOver=S.Ending});
        }
        return Reply.No("未知研判请求");
    }
}
