using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

// Run via ./play --smoke --no-save in a graphical session. Drive the same
// hit-testing and controls as the player and keep all saves in a private slot.
public partial class IronFront
{
    private Queue<(string Name,Action Step)>? _testSteps;
    private string _testSave="";
    private int _testWait;
    private void DriveGui()
    {
        if(!Has("smoke"))return;
        if(_testSteps==null)PlanPlaytest();
        if(_testWait-->0)return;
        if(_testSteps!.Count==0)
        {
            if(File.Exists(_testSave))File.Delete(_testSave);
            GD.Print("UI_CHECK_OK");Shutdown();return;
        }
        var (name,step)=_testSteps.Dequeue();
        try
        {
            step();
            GD.Print("UI_PASS "+name);
            RequestRedraw();_testWait=2;
        }
        catch(Exception e)
        {
            if(File.Exists(_testSave))File.Delete(_testSave);
            GD.PrintErr($"UI_FAIL {name}: {e.Message}   screen={_screen} panel={_panel} modal={_modal}\n"+
                string.Join(" | ",_hits.Select(h=>h.Label).Where(s=>s!="")));
            Shutdown(2);
        }
    }
    private void PlanPlaytest()
    {
        _testSteps=new();_testWait=3;
        string slot="smoke_"+Guid.NewGuid().ToString("N");
        _testSave=_desk.PathFor(slot);
        void Step(string label,Action act)=>_testSteps.Enqueue((label,act));
        void Check(bool good,string fail="Assertion failed"){if(!good)throw new InvalidOperationException(fail);}
        void Press(Key key,bool alt=false,bool ctrl=false,bool shift=false)=>_Input(new InputEventKey{
            Keycode=key,Pressed=true,AltPressed=alt,CtrlPressed=ctrl,ShiftPressed=shift
        });
        void Click(Vector2 position,MouseButton button=MouseButton.Left)
        {
            _Input(new InputEventMouseButton{Position=position,ButtonIndex=button,Pressed=true});
            _Input(new InputEventMouseButton{Position=position,ButtonIndex=button,Pressed=false});
        }
        void Tap(string name,int nth=0)
        {
            var hit=_hits.Where(h=>h.Left!=null && h.Label==name).Skip(nth).LastOrDefault()??
                throw new Exception("No active button "+name);
            Click(hit.Rect.GetCenter());
        }
        void TapHint(string keyword)
        {
            var hit=_hits.FirstOrDefault(h=>h.Left!=null && h.Hint.Contains(keyword))??
                throw new Exception("No button with hint "+keyword);
            Click(hit.Rect.GetCenter());
        }
        void ConsoleLine(string text)
        {
            Check(_modal=="console","Console missing");
            _input.EmitSignal(LineEdit.SignalName.TextSubmitted,text);
        }
        Step("open lobby",()=>Tap("新建战局"));
        Step("choose China",()=>Tap("中国"));
        Step("choose Germany",()=>{Check(_pickedTag=="CHI");Tap("德国");});
        Step("start",()=>Tap("开始战役"));
        bool previousLanguage=false;
        Step("classic offices",()=>
        {
            Check(CabinetKeys);
            foreach(var (key,panel,tab) in new (Key,string,int)[]{
                (Key.Q,"nation",0),(Key.W,"research",0),(Key.E,"diplomacy",0),(Key.R,"industry",1),
                (Key.T,"build",0),(Key.Y,"industry",0),(Key.U,"military",1),(Key.I,"industry",3),
                (Key.O,"military",0),(Key.P,"fleet",1),(Key.L,"fleet",0)})
            {
                Press(key);Check(_panel==panel && _tab==tab,"Classic office shortcut "+key);
            }
            Press(Key.Escape);
        });
        Step("classic overlays",()=>
        {
            foreach(var (key,mode) in new (Key,int)[]{(Key.F2,8),(Key.F3,6),(Key.F4,3),(Key.F5,1),(Key.F10,2),(Key.F1,0)})
            {
                Press(key);Check(_map.Mode==mode,"Classic map shortcut "+key);
            }
            _classicKeys=false;
            Press(Key.F2);Check(_panel=="nation");Press(Key.Escape);
            Press(Key.T);Check(_panel=="industry" && _tab==1);Press(Key.Escape);
            _classicKeys=true;
        });
        Step("country titles",()=>
        {
            Check(AtlasHeadings.Length==Nations.Count && AtlasHeadings.Select(x=>x.Tag).ToHashSet().SetEquals(Nations.Keys),
                "Missing atlas titles");
            previousLanguage=_englishMap;
            Press(Key.L,alt:true);
        });
        Step("switch language",()=>
        {
            Check(_englishMap!=previousLanguage);
            Press(Key.L,alt:true);Press(Key.F9,ctrl:true);
        });
        Step("political atlas",()=>
        {
            Check(_englishMap==previousLanguage && _atlasOnly && !_hits.Any(h=>h.Label=="陆军"));
            Check(_map.Camera.IsCurrent() && _map.VisibleTiles>0,"Atlas lost the 3D surface");
            Press(Key.Escape);
        });
        Vector2 EmptyPoint(int id)
        {
            var center=_map.Project(id);
            for(int y=-2;y<=2;y++)
            for(int x=-2;x<=2;x++)
            {
                var p=center+new Vector2(x,y);
                if(HitAt(p)<0 && _map.Pick(p)==id)return p;
            }
            throw new Exception("Field is covered by controls "+id);
        }
        void Drag(Vector2 from,Vector2 to,bool shift=false,MouseButton button=MouseButton.Left,bool ctrl=false)
        {
            _Input(new InputEventMouseButton{Position=from,ButtonIndex=button,Pressed=true,ShiftPressed=shift,CtrlPressed=ctrl});
            _Input(new InputEventMouseMotion{Position=to,Relative=to-from,ShiftPressed=shift});
            _Input(new InputEventMouseButton{Position=to,ButtonIndex=button,Pressed=false,ShiftPressed=shift,CtrlPressed=ctrl});
        }
        Step("box selection",()=>
        {
            var from=new Vector2(505,244);
            while(HitAt(from)>=0 && from.X<603)from.X+=5;
            Drag(from,new(1105,658),true);
            Check(_team.Count>=2 && _panel=="army","Missing rectangle selection");
        });
        Step("remember troops",()=>
        {
            _Input(new InputEventKey{Keycode=Key.Key6,Pressed=true,CtrlPressed=true});
            Check(_savedTeams.TryGetValue(6,out var saved) && saved.Length==_team.Count);
            Press(Key.Escape);
        });
        Step("restore troops",()=>
        {
            Press(Key.Key6);
            Check(_savedTeams[6].ToHashSet().SetEquals(_team));
            int before=_team.Count;
            Press(Key.S);Check(_team.Count==(before+1)/2);
            Press(Key.Z);Check(_order=="border");
            Press(Key.C);Check(_order=="line");
            Press(Key.V);Check(_order=="guard");
            Press(Key.X,shift:true);Check(_order=="thrust");
            Press(Key.Escape);
            SelectForces(Side.Armies.Take(2).Select(u=>u.Id));
            _map.Focus(Find("柏林"),2.1f,new(794,407));
        });
        int frontier=0,limit=0,rivalCell=0;
        Vector2 FieldPoint(int tile,bool onGround=false)
        {
            var center=_map.Project(tile);
            for(int r=0;r<=54;r+=2)
            for(int y=-r;y<=r;y+=2)
            for(int x=-r;x<=r;x+=2)
            {
                if(Math.Max(Math.Abs(x),Math.Abs(y))!=r)continue;
                var pt=center+new Vector2(x,y);
                int hit=HitAt(pt);
                if(hit>=0 && _hits[hit].Tile<=0)continue;
                if((hit>=0 && !onGround?_hits[hit].Tile:_map.Pick(pt))==tile)return pt;
            }
            throw new Exception("No uncovered cell "+tile+" near "+center);
        }
        Step("field command strip",()=>
        {
            var rival=Game.C("POL");
            var sector=Game.Lands(Side.Tag).Where(i=>Map[i].Adjacent.Any(n=>Game.Controller(n)==rival))
                .Select(i=>Game.FrontSector(Side,rival,i)).MaxBy(line=>line.Length)!;
            frontier=sector.First(i=>Game.FrontOpponent(Side,i)==rival && Map[i].Adjacent.Any(sector.Contains));
            limit=Map[frontier].Adjacent.First(sector.Contains);
            rivalCell=Map[frontier].Adjacent.First(n=>Game.Controller(n)==rival);
            _map.Focus(frontier,5.3f,new(854,410));
            Tap("前线");Check(_order=="border");
        });
        Step("one click connected front",()=>
        {
            Press(Key.Key7,ctrl:true);
            int total=Chosen.Sum(u=>u.Divisions);
            Click(FieldPoint(rivalCell));
            Check(ActivePlan() is {Kind:"border",Line.Length:>2} spread && !Side.AtWar &&
                _team.Count==Math.Min(total,spread.Line.Length) && _team.Count>2 &&
                _team.SetEquals(_savedTeams[7]) && Chosen.Sum(u=>u.Divisions)==total);
            Press(Key.Delete);
            SelectForces(Side.Armies.Take(2).Select(u=>u.Id));
        });
        Step("right drag restricted front",()=>
        {
            Tap("前线");
            var from=FieldPoint(frontier,true);var to=FieldPoint(limit,true);
            _Input(new InputEventMouseButton{Position=from,ButtonIndex=MouseButton.Right,Pressed=true});
            _Input(new InputEventMouseMotion{Position=to,Relative=to-from});
            _Input(new InputEventMouseButton{Position=to,ButtonIndex=MouseButton.Right,Pressed=false});
            Check(ActivePlan() is {Kind:"border",Line.Length:2} span &&
                span.Line[0]==frontier && span.Line[^1]==limit);
        });
        Vector2 PickStroke()
        {
            foreach(var trace in _planTraces)
            foreach(var vertex in trace.Path)
            {
                var pos=vertex+(UseChart?_chartOffset-_startOffset:Vector2.Zero);
                if(!Full.HasPoint(pos) || HitAt(pos)>=0 || PlanUnder(pos)!=trace.Plan)continue;
                return pos;
            }
            throw new Exception("No visible line segment is selectable");
        }
        Step("front follows the shared cell edges",()=>
        {
            Check(_planTraces.Count>0 && _planTraces.Any(t=>t.Path.Length>2));
            var prior=ActivePlan()!.Id;
            Click(PickStroke());
            Check(_team.Count==2 && ActivePlan()?.Id==prior && _tab==1);
        });
        Step("right drag across the frontier",()=>
        {
            var prior=ActivePlan()!.Line.ToArray();
            Press(Key.X,shift:true);
            Drag(FieldPoint(frontier,true),FieldPoint(rivalCell,true),button:MouseButton.Right);
            Check(ActivePlan() is {Kind:"thrust",Running:false} strike && strike.Line.SequenceEqual(prior) && strike.Pivot==frontier && strike.Origin==frontier &&
                strike.Goals.SequenceEqual([rivalCell]) && _order=="" && !Side.AtWar);
        });
        Step("right drag an objective line",()=>
        {
            int other=Map[rivalCell].Adjacent.First(t=>Game.Controller(t).Tag=="POL");
            Press(Key.X);
            Drag(FieldPoint(rivalCell,true),FieldPoint(other,true),button:MouseButton.Right);
            Check(ActivePlan() is {Kind:"advance",Running:false} advance &&
                advance.Goals.Contains(rivalCell) && advance.Goals.Contains(other) && advance.Line.Length==2);
            Press(Key.Enter,shift:true);
            Check(ActivePlan() is {Running:true,ExecuteAt:>0} && !Side.AtWar);
            Press(Key.Enter);
            Check(ActivePlan() is {Running:false,ExecuteAt:0});
        });
        Step("add a follow-on",()=>
        {
            Tap("追加目标");Check(_order=="phase");
            _map.Focus(Find("华沙"),3.2f,new(847,395));
        });
        Step("a second phase preserves the first",()=>
        {
            var p=ActivePlan()!;int at=p.Goals[0];
            Click(FieldPoint(Find("华沙")),MouseButton.Right);
            Check(ActivePlan()==p && p.Goals[0]==at && p.Following.Single().Goals[0]==Find("华沙"));
        });
        Step("remove only the last objective",()=>
        {
            var p=ActivePlan()!;
            Press(Key.Backspace);Check(ActivePlan()==p && p.Following.Count==0);
            _map.Focus(frontier,5.3f,new(854,410));
        });
        Step("detach one formation",()=>
        {
            var id=Chosen[0].Id;
            SelectArmy(id);Press(Key.H);
            Check(Unit?.ReturnPlan>0 && Unit.Order=="hold" && _team.Count==1);
        });
        Step("attach by clicking the drawn line",()=>
        {
            var pos=PickStroke();
            _Input(new InputEventMouseButton{Position=pos,ButtonIndex=MouseButton.Left,Pressed=true,CtrlPressed=true});
            _Input(new InputEventMouseButton{Position=pos,ButtonIndex=MouseButton.Left,Pressed=false,CtrlPressed=true});
            Check(ActivePlan() is {} current && Game.Inspect(current).Units.Length==2 && Unit?.ReturnPlan==0);
            Click(pos);
            Check(_team.Count==2 && ActivePlan()!=null);
        });
        Step("abort an incomplete stroke",()=>
        {
            int old=ActivePlan()!.Id;
            Press(Key.Z);
            var from=FieldPoint(frontier,true);
            _Input(new InputEventMouseButton{Position=from,ButtonIndex=MouseButton.Right,Pressed=true});
            Press(Key.Escape);
            _Input(new InputEventMouseButton{Position=from,ButtonIndex=MouseButton.Right,Pressed=false});
            Check(!_drawingLine && _borderStart==0 && _order=="" && ActivePlan()?.Id==old);
            _map.Focus(Find("柏林"),3.5f,new(853,410));
        });
        Step("area defense sites",()=>
        {
            Tap("区域防卫");Click(FieldPoint(Find("柏林")));
            Check(ActivePlan() is {Kind:"guard",Anchors.Length:1});
        });
        Step("extend defense area",()=>
        {
            Tap("追加守备区");Click(FieldPoint(Find("马格德堡")));
            Check(ActivePlan() is {Kind:"guard",Anchors.Length:2} &&
                Chosen.Select(u=>Map[u.Station].District).Distinct().Count()==2);
            Tap("停止");
        });
        Step("right click movement",()=>
        {
            int goal=Find("德累斯顿");
            Click(FieldPoint(goal),MouseButton.Right);
            Check(ActivePlan()==null && Chosen.All(u=>u.At==goal || u.Route.Last()==goal));
            Tap("停止");
            Check(Chosen.All(u=>u.ReturnPlan>0 && u.Order=="hold"));
            Press(Key.Enter,ctrl:true);
            Check(ActivePlan() is {Kind:"guard",Anchors.Length:2});
            Press(Key.Delete);
            _map.Focus(Find("柏林"),2.1f,new(794,407));
        });
        Step("defensive line tool",()=>{Tap("布置防线");Check(_order=="line");});
        Step("draw deployment",()=>
        {
            int west=Find("马格德堡"),east=Find("德累斯顿");
            Drag(EmptyPoint(west),EmptyPoint(east),ctrl:true);
            Check(Chosen.All(a=>a.Order=="front") && Chosen.Select(a=>a.Front).ToHashSet().SetEquals([west,east]),"Orders did not follow the line");
        });
        Step("choose a line of advance",()=>
        {
            var order=ActivePlan();
            Check(order?.Kind=="line" && order.Line.Length>=2 && _tab==1);
            _map.Focus(Find("华沙"),4.7f,new(883,398));
            Press(Key.X);Check(_order=="plan");
        });
        Step("draw the objective",()=>
        {
            Click(_hits.First(h=>h.Tile==Find("华沙") && h.Label.StartsWith("地名")).Rect.GetCenter());
            Check(ActivePlan() is {Kind:"advance",Running:false} && _order=="" && _tab==1);
        });
        Step("activate without a declaration",()=>
        {
            Press(Key.Enter);
            Check(ActivePlan() is {Running:true} && !Side.AtWar);
            Check(Game.Inspect(ActivePlan()!).Phase=="等待开战");
        });
        Step("pause drawn order",()=>{Tap("暂停推进");Check(ActivePlan() is {Running:false});});
        Step("delete drawn order",()=>{Press(Key.Delete);Check(ActivePlan()==null && Chosen.All(a=>a.Order=="hold"));});
        Step("stand down",()=>{Press(Key.H);Check(Chosen.All(a=>a.Order=="hold"));Press(Key.J);});
        Step("field staff",()=>
        {
            Check(_panel=="command" && _team.Count==2);
            Tap("编入 2 支");
        });
        Step("command action",()=>
        {
            Check(Chosen.All(a=>a.Leader==_leader));
            Tap("强行军   15 点");
        });
        Step("commander portrait",()=>
        {
            var o=Side.Officers[_leader-1];
            Check(o.Using("march",Game.D) && Side.CommandPower==27,"Officer order missing");
            Press(Key.Escape);Tap("选中 "+o.Name);
        });
        Step("command selection",()=>
        {
            Check(_team.Count>=2 && _team.SetEquals(Side.Armies.Where(a=>a.Leader==_leader).Select(a=>a.Id)));
            SelectForces([Side.Armies.First(Game.MayDivide).Id]);
        });
        Step("split off a single division",()=>
        {
            int next=S.NextArmy;
            Tap("抽调 1 师");
            Check(_team.SetEquals([next]) && Unit is {Divisions:1,Order:"hold"});
            Press(Key.Escape);ResetSurvey();_map.Focus(Side.Capital,1.8f,new(745,430));
        });
        Step("view",()=>
        {
            Check(S.Player=="GER" && _paused);
            Check(_map.Camera.IsCurrent() && _map.VisibleTiles>0 && _models.Count>0,"3D assets missing");
            foreach(string place in new[]{"巴黎","柏林","阿姆斯特丹","华沙"})
            {
                int id=Find(place);
                Check(_map.Pick(_map.Project(id))==id,"Wrong ray hit "+place);
            }
            Tap("科研");
        });
        Step("research",()=>Tap("铁路运输处"));
        Step("cabinet",()=>{Check(Side.Studies.Any(t=>t.Id=="logistics"));Tap("内阁");});
        Step("domestic assessment",()=>Tap("局势"));
        Step("select a real department",()=>{Check(CouncilNotes(Side).Any(n=>n.Key=="works"));Tap("选择 施工队空闲");});
        Step("check suggested works",()=>{Check(_councilKey=="works");Tap("另选建设地点");});
        Step("industry",()=>{Check(_panel=="build" && Side.Building.Count==0);Tap("生产");});
        Step("protect aircraft share",()=>Tap("锁定"));
        Step("redistribute",()=>{Check(_lockedLine[3]);TapHint("增加 5 个百分点");});
        Step("adjust civilian shipping",()=>
        {
            Check(_mix[0]==38 && _mix[3]==19 && _mix.Sum()==100 && Side.Production[0]==33);
            Tap("调至 65%");
        });
        Step("fine tune contract",()=>
        {
            Check(_shipping==65 && Side.MerchantShare==50);
            Click(new Vector2(410,664),MouseButton.WheelDown);
        });
        Step("inspect rubber trade",()=>{Check(_shipping==64);Tap("橡胶进口");});
        Step("open domestic balance",()=>{Check(_tab==1 && _goods=="rubber");Tap("查看国内产出");});
        Step("trace the stock of vehicles",()=>{Check(_tab==3);Tap("卡车库存");});
        Step("inspect the aircraft register",()=>{Check(_tab==5 && _ledgerRow==2);Tap("战机收支");});
        Step("preserve workshops while reading",()=>{Check(_ledgerRow==3 && _shipping==64);Tap("军需建议");});
        Step("preview recommendations",()=>{Check(_tab==6 && _shipping==64);Tap("卡车需求");});
        Step("inspect kit reports",()=>{Check(_tab==5 && _ledgerRow==2);Tap("查看库存");});
        Step("inspect the coal market",()=>{Check(_tab==3);Tap("采购煤炭");});
        Step("restore the materials view",()=>{Check(_tab==1 && _goods=="coal");Tap("查看国内产出");});
        Step("order fuel",()=>{Check(_tab==3);Tap("采购燃料");});
        Step("quote a contract",()=>{Check(_tab==1 && _goods=="oil" && _supplier!=null);Tap("填至上限");});
        Step("confirm the import",()=>
        {
            Check(_quantity==Simulation.MaxPurchase(Side,_supplier!,_goods));
            Tap("从"+Name(_source)+"进口燃料");
        });
        Step("read the invoice",()=>
        {
            Check(_tab==2 && _agreement is {Kind:"trade",Goods:"oil"} && Side.TradeSlots>0);Tap("查阅货单");
        });
        Step("inspect projected freight",()=>
        {
            Check(WaybillOpen && _futureFreight && _mappedBill!=null && _cargoPath.Length>1);Tap("重新定位全程");
        });
        Step("return to the contract",()=>{Check(_shipping==64);Tap("返回合同");});
        Step("cancel the import",()=>Tap("终止"));
        Step("return to the draft",()=>{Check(Side.TradeSlots==0 && _agreement==null);Tap("生产线");});
        Step("apply",()=>{Check(_mix[0]==38 && _mix[3]==19 && _shipping==64);Tap("确认生产配比");});
        Step("open ordnance",()=>Tap("弹药"));
        Step("choose allotment",()=>{Check(_tab==4 && Side.Ordnance.Automatic);Tap("弹药 25%");});
        Step("sign allotment",()=>{Check(_shellDraft==25 && Side.Ordnance.Automatic);Tap("固定为 25%");});
        Step("delegate replenishment",()=>{Check(Side.Ordnance is {Automatic:false,Share:25});Tap("恢复自动");});
        Step("view lines again",()=>{Check(Side.Ordnance.Automatic);Tap("生产线");});
        Step("construction",()=>
        {
            Check(Side.Production[0]==38 && Side.Tooling[0]<1 && Side.Tooling[3]==1 && Side.MerchantShare==64);
            Tap("建设");
        });
        Step("add line",()=>Tap("在柏林开工"));
        Step("queue",()=>{Check(Side.Building.Count==1);Tap("查看施工队列");});
        Step("inspect the time allocation",()=>
        {
            Check(Game.ConstructionSchedule(Side).Single() is {Daily:>0,Days:>0});
            Tap("仓库选址");
        });
        Step("choose a custom rail yard",()=>{Check(_tab==2);Tap("手动选择地点");});
        Step("inspect depot costs",()=>{Check(_build=="depot");Tap("施工队列");});
        Step("land command",()=>Tap("陆军"));
        Step("sort the army by readiness",()=>{Check(ArmyOpen);Tap("按军号");});
        Step("filter needs",()=>{Check(_rosterSort==1);Tap("整补");});
        Step("enlist",()=>{Check(_rosterFilter==3);Tap("组建");});
        Step("choose a deployment area",()=>TapHint("从地图选择部署地点"));
        Step("set Dresden",()=>{Check(_order=="rallypoint");Select(Find("德累斯顿"));});
        Step("schedule",()=>{Check(DraftSite==Find("德累斯顿"));Tap("开始训练");});
        Step("select service",()=>{Check(_tab==2 && Side.Recruits.Count==1 && Side.Recruits[0].At==Find("德累斯顿"));Tap("空军");});
        Step("air mission",()=>Tap("争夺制空"));
        Step("fleet orders",()=>{Check(Side.AirMission=="superiority");Tap("舰队任务");});
        Step("naval mission",()=>Tap("护航"));
        Step("diplomacy",()=>{Check(Side.SeaMission=="escort");Tap("外交");});
        Step("relations",()=>Tap("改善关系"));
        Step("news",()=>{Check(Selected.Opinion("GER")>0);Tap("电讯");});
        Step("read",()=>Tap(S.News[0].Title));
        Step("clip article",()=>{Check(_modal=="article");Tap("收藏");});
        Step("archive back",()=>{Check(S.Clippings.Contains(S.News[0].Id));Tap("已阅");});
        Step("saved articles",()=>Tap("收藏"));
        Step("press search",()=>{Check(_tab==4);Tap("检索新闻");});
        Step("search entry",()=>{Check(_modal=="archive");_input.Text="1936 埃塞俄比亚";});
        Step("search apply",()=>Tap("筛选本栏"));
        Step("search results",()=>{Check(_archiveQuery=="1936 埃塞俄比亚");Tap(S.News[0].Title);});
        Step("reopen article",()=>{Check(_modal=="article");Tap("已阅");});
        Step("map",()=>Press(Key.Escape));
        Vector2 originalBerlin=default;
        Vector2 longPan=new(340,-81);
        int panRender=0;
        void VerifyLens()
        {
            int id=Find("柏林");
            var place=Map[id];
            var position=new Vector3(place.X,_map.Ground(place.X,place.Y),place.Y);
            var source=_map.Source;
            var screen=(_map.Camera.UnprojectPosition(position)-source.Position)/source.Size*Full.Size;
            Check(screen.DistanceTo(_map.Project(id))<1,"Visible terrain moved away from the projected capital");
            var unit=Side.Armies.First(a=>a.At==id);
            var marker=_hits.Single(h=>h.Units?.Contains(unit.Id)==true);
            var drawing=_stacks.Single(m=>m.Troops.Contains(unit));
            var shift=UseChart?_chartOffset-_startOffset:Vector2.Zero;
            Check((drawing.Point+shift).DistanceTo(_map.Project(drawing.Tile))<1.3 &&
                (drawing.Box.GetCenter()+shift).DistanceTo(marker.Rect.GetCenter())<1.3 &&
                marker.Tile==drawing.Tile,"Pan cache moved a selectable counter");
            if(drawing.Places==1)
                Check((drawing.Point+shift).DistanceTo(screen)<1.3,"Solo counter anchor left the garrison");
        }
        Step("move beyond cached terrain",()=>_map.Pan(longPan));
        Step("3D camera alignment",()=>
        {
            VerifyLens();panRender=_map.DrawCount;
            _map.Pan(new Vector2(55,0));
        });
        Step("continued camera alignment",()=>
        {
            VerifyLens();
            if(_map.Software)Check(panRender==_map.DrawCount,"Unnecessary 3D refresh");
            _map.Pan(-longPan-new Vector2(55,0));
        });
        Vector2 oldCenter=default;
        Vector2I stationaryRaster=default;
        Vector3 barrel=default;int priorParts=0,retained=0;
        Step("switch to perspective",()=>
        {
            oldCenter=_map.Center;stationaryRaster=_map.View.Size;
            _map.Tilt=34;_map.Yaw=-27;_map.Focus(Find("柏林"),8.6f);
        });
        Step("perspective picking and depth",()=>
        {
            VerifyLens();
            Check(_map.Camera.Projection==Camera3D.ProjectionType.Perspective,"No perspective");
            var axis=Vector2.Down.Rotated(-Mathf.DegToRad(_map.Yaw));
            var cross=axis.Orthogonal()*7;
            float Span(Vector2 mid)=>_map.Project(mid.X-cross.X,mid.Y-cross.Y,0)
                .DistanceTo(_map.Project(mid.X+cross.X,mid.Y+cross.Y,0));
            Check(Span(_map.Center+axis*44)>1.35f*Span(_map.Center-axis*44),"Perspective has no foreshortening");
            int valid=0;
            foreach(var p in Map.Skip(1))
            {
                var s=_map.Project(p.Id);
                if(!Full.HasPoint(s))continue;
                var v=new Vector3(p.X,_map.Ground(p.X,p.Y),p.Y);
                var src=_map.Source;
                var gpu=(_map.Camera.UnprojectPosition(v)-src.Position)/src.Size*Full.Size;
                Check(gpu.DistanceTo(s)<1,$"3D marker detached at {p.Name}");
                if(_map.Pick(s)==p.Id)valid++;
            }
            Check(valid>40,"Too few successful map picks");
            Vector2 grab=new(722,517),drop=new(844,378);
            var point=_map.Unproject(grab);_map.Drag(grab,drop);
            Check(_map.Unproject(drop).DistanceTo(point)<.08f,"Drag moved off anchor");
            Orbit(78,9);
            Check(_field.Formations>0 && _field.Lens.IsCurrent(),"Moving 3D pass hidden");
            foreach(var unit in Side.Armies)
            {
                var berth=_field.Berth(unit.At);
                Check(_map.Id((int)berth.X,(int)berth.Y)==unit.At,"Miniature outside the commanded cell");
            }
        });
        Step("camera after orbit",()=>
        {
            Check(_map.Yaw==51 && _map.Tilt==43);
            int id=Find("柏林");
            Check(_map.Pick(_map.Project(id))==id);
            if(_map.Software && !Has("fixed-raster"))
                Check(_map.View.Size.X<stationaryRaster.X,"Moving perspective must reduce the terrain raster");
        });
        Step("restore full resolution after orbit",()=>
        {
            Check(_map.View.Size==stationaryRaster,"Camera stopped without restoring the terrain raster");
            barrel=_field.Inspector;priorParts=_field.Frames;retained=_map.DrawCount;
        });
        Step("idle motion while paused",()=>
        {
            Check(_paused && _field.Frames>priorParts && barrel.DistanceTo(_field.Inspector)>.001f,"Articulation stopped");
            Check(_map.DrawCount==retained,"Idle animation redrew the terrain");
            ResetSurvey();_map.Center=oldCenter;_map.Orient();
        });
        var movement=new Vector2(83,48);
        Step("drag 3D camera",()=>
        {
            originalBerlin=_map.Project(Find("柏林"));
            _Input(new InputEventMouseButton {Position=originalBerlin,ButtonIndex=MouseButton.Middle,Pressed=true});
            _Input(new InputEventMouseMotion {Position=originalBerlin+movement,Relative=movement});
            _Input(new InputEventMouseButton {Position=originalBerlin+movement,ButtonIndex=MouseButton.Middle,Pressed=false});
        });
        Step("pan marker alignment",()=>
        {
            var berlin=_map.Project(Find("柏林"));
            Check(berlin.DistanceTo(originalBerlin+movement)<.2,"Camera did not pan");
            VerifyLens();
            Click(berlin,MouseButton.WheelUp);
        });
        Step("zoom anchor",()=>
        {
            var berlin=_map.Project(Find("柏林"));
            Check(_map.Pick(berlin)==Find("柏林") && berlin.DistanceTo(originalBerlin+movement)<1,
                "Zoom moved anchor");
            Click(berlin,MouseButton.WheelDown);
        });
        Step("city pick",()=>Click(_map.Project(Find("柏林"))));
        Step("local troops",()=>{Check(_area==Find("柏林"));Tap("驻军");});
        Step("move",()=>{Check(Unit!=null);Tap("移动");});
        Step("movement order",()=>Click(_map.Project(Find("马格德堡"))));
        Step("route",()=>{Check(Unit?.Objective==Find("马格德堡"),"Route not assigned");Press(Key.Escape);});
        Step("accelerate",()=>Press(Key.Key3));
        Step("pause",()=>Press(Key.Space));
        int atHour=0;
        Step("single hour",()=>{Check(_paused);atHour=Game.TotalHours;Press(Key.Period,shift:true);});
        Step("one-hour button",()=>{Check(_paused && Game.TotalHours==atHour+1);Tap("+1时");});
        Step("single day",()=>{Check(_paused && Game.TotalHours==atHour+2);Press(Key.Period);});
        Step("map layers",()=>{Check(S.Day>=1);Tap("补给");});
        Step("3D controls",()=>{Check(_map.Mode==3);float old=_map.Tilt;Press(Key.Q,alt:true);Check(_map.Tilt<old);});
        Step("sea map",()=>Tap("海区"));
        Step("north sea",()=>
        {
            Check(_map.Mode==WarTable.NavalMode);
            Tap("北海");
        });
        Step("patrol",()=>
        {
            Check(_panel=="waters" && Oceans.Waters[_sea].Code=="NS");
            Tap("争夺制海");
        });
        Step("sea lanes",()=>
        {
            Check(Side.Patrol==_sea && Side.SeaMission=="supremacy");
            Tap("交通线");
        });
        Step("Danish straits",()=>Tap("波罗的海"));
        Step("contacts",()=>{Check(Oceans.Waters[_sea].Code=="BAL");Tap("海战记录");});
        Step("naval log",()=>{Check(_tab==2);Press(Key.Escape);});
        Step("land map",()=>Tap("政区"));
        Step("console",()=>Press(Key.Quoteleft));
        Step("check minimal console",()=>
        {
            Check(_modal=="console" && !_library && !_hits.Any(h=>h.Label=="研判"));
            EditLine("tag CH");Press(Key.Asciitilde);Check(_modal=="");
            Press(Key.Quoteleft);Check(_input.Text=="tag CH");EditLine("");Press(Key.F1);
        });
        Step("browse command library",()=>{Check(_modal=="console" && _library);Tap("研判");});
        Step("click a suggestion",()=>
        {
            Tap("补全 forecast");
            Check(_input.Text=="forecast ");
            Press(Key.F1);Check(!_library);EditLine("tag CH");Press(Key.Tab);
            Check(_input.Text=="tag CHI","First candidate");
        });
        Step("cycle command parameters",()=>
        {
            Press(Key.Tab);Check(_input.Text=="tag CHL","Tab did not cycle");
            EditLine("search 补给");ConsoleLine(_input.Text);
            Check(_transcript.Any(s=>s.Contains("supply")));
            Press(Key.Up);Check(_input.Text=="search 补给");
            Press(Key.Down);Check(_input.Text=="");
        });
        Step("game console preview",()=>
        {
            int prior=S.Day;
            ConsoleLine("preview step 5");
            Check(S.Day==prior && _transcript.Any(s=>s.Contains("保持原状")));
            ConsoleLine("tdebug on");Check(S.DebugMap);
            ConsoleLine("tdebug off");Check(!S.DebugMap);
        });
        Step("camera from console",()=>
        {
            ConsoleLine("goto 南京");Check(_area==Find("南京"));
            ConsoleLine("mapmode 工业");Check(_map.Mode==4);
            ConsoleLine("mapmode 0");ConsoleLine("rotate 35");
            ConsoleLine("resetview");Check(_map.Mode==0 && _map.Yaw==0);
            ConsoleLine("cls");Check(_transcript.Count==0);
        });
        Step("save",()=>ConsoleLine("save "+slot));
        Step("observer",()=>{Check(File.Exists(_testSave));ConsoleLine("observe");});
        Step("restore",()=>{Check(S.Player=="");Check(Send("load "+slot).Ok);});
        Step("open a two-axis battle",()=>
        {
            Check(Send("new 1936 CHI",false).Ok);
            S.GlobalAI=false;
            Check(Send("declarewar CHI EHB",false).Ok && Send("tp 64 南苑",false).Ok);
            _seen=S.NextNotice-1;
            _map.Focus(Find("通县"),8f,new(891,423));
            _map.Recolor(Game);RequestRedraw();
        });
        Step("formation hit boxes",()=>
        {
            Check(_map.FrontVisible("CHI","EHB") && !_map.FrontVisible("CHI","ENG"));
            var units=_hits.Where(h=>h.Units is {Length:>0}).ToArray();
            Check(units.Length>=2 && units.All(a=>units.All(b=>a==b || !a.Rect.Intersects(b.Rect))),"Overlapping selectable markers");
            var target=units.First(h=>h.Units!.Contains(61));
            Click(target.Rect.GetCenter());
            Check(_team.SetEquals([61]) && _panel=="army");
        });
        Step("check target",()=>
        {
            var site=_hits.FirstOrDefault(h=>h.Tile==Find("通县") && h.Label.StartsWith("地名")) ??
                _hits.First(h=>h.Tile==Find("通县"));
            Click(site.Rect.GetCenter());
        });
        Step("forecast without committing",()=>
        {
            Check(_panel=="forecast" && _paused && _projection?.To==Find("通县") && !S.Battles.Any(b=>b.Attacker=="CHI"));
            Tap("下令进攻");
        });
        Step("click outside the origin stack",()=>
        {
            Check(Side.Armies.Single(u=>u.Id==61).Order=="attack");
            var tile=_hits.First(h=>h.Units?.Contains(64)==true);
            Click(tile.Rect.GetCenter());
            Check(_team.SetEquals([64]));
            var mark=_hits.First(h=>h.Tile==Find("通县"));
            _Input(new InputEventMouseButton{Position=mark.Rect.GetCenter(),ButtonIndex=MouseButton.Right,Pressed=true,CtrlPressed=true});
            Check(Side.Armies.Single(u=>u.Id==64).Order=="support");
            _paused=false;_stopAttack=true;
            int issued=Game.TotalHours;Jump(16);
            Check(_paused && _panel=="battle" && Game.TotalHours==issued+1 && CurrentContact?.BeganAt==Game.TotalHours &&
                CurrentContact?.To==Find("通县"),
                "Fast-forward passed a player-ordered first contact");
            Press(Key.Escape);
            Check(_panel=="army" && _team.SetEquals([64]),"Contact inspection lost the previous selection");
            Press(Key.Escape);RequestRedraw();
        });
        Step("open war room",()=>Press(Key.U,alt:true));
        Step("active theatre map",()=>
        {
            Check(_modal=="war" && _mappedWar?.Involves("EHB")==true && _contactAreas.Contains(Find("通县")));
            Tap("主攻方向");
        });
        Step("check the staff overlay",()=>
        {
            Check(_warObjectives && _warDeskTag==S.Player);
            Tap("近期战况");
        });
        Step("return to the active theatre",()=>
        {
            Check(!_warObjectives);
            Tap("战区战报 通县");
        });
        Step("war room contact drilldown",()=>
        {
            Check(_modal=="" && _panel=="battle" && CurrentContact?.To==Find("通县"));
            Press(Key.Escape);
        });
        Step("battle ticker",()=>Tap("交战 通县"));
        Step("assault panel",()=>
        {
            Check(_panel=="battle" && CurrentContact is {Directions:2,Active:true});
            Tap("展开梯队");
        });
        Step("count front and reserve divisions",()=>
        {
            Check(_showLine && _viewCorps is {Unit:61,Committed:>0,Reserve:>0});
            Tap("优先展开");
        });
        Step("give a division relief",()=>
        {
            Check(_viewCorps?.Rotation=="priority");
            Tap("换下最疲惫的师");
        });
        Step("inspect a reserve order",()=>
        {
            Check(_viewCorps is {Swap:>0} && CurrentContact?.Troops.Find(t=>t.Unit==61)==_viewCorps);
            Press(Key.Escape);
            Check(!_showLine && _panel=="battle");
            Tap("攻防因素");
        });
        Step("damage breakdown",()=>{Check(_tab==1);Tap("空中支援");});
        Step("ground air mission log",()=>{Check(_showSupport && _supportTab==0);Tap("装备损耗");});
        Step("field materiel audit",()=>{Check(_supportTab==1 && CurrentContact?.Pending is {Hours:1,GearA.Guns:>0});Tap("指派联队");});
        Step("choose local air support",()=>{Check(_supportTab==2);Tap("近距支援");});
        Step("order support wing",()=>Tap("建立联队并派出"));
        Step("inspect a deployment",()=>
        {
            Check(Side.Wings.Any(w=>w.Mission=="support" && w.Target==Find("通县") && w.Ready==S.Day+2));
            Press(Key.Escape);
            Check(!_showSupport && _panel=="battle");Tap("战术命令");
        });
        Step("order a coordinated attack",()=>{Check(_tab==4);Tap("侧翼包抄");});
        Step("paid tactical order",()=>
        {
            Check(CurrentContact?.CurrentOrder(S.Player,S.Day,S.Hour)?.Code=="flank");
            Tap("调集增援");
        });
        double beforeAttack=0;
        Step("field actions",()=>{Check(_tab==2);beforeAttack=Side.CommandPower;Tap("集中突击");});
        Step("call off attack",()=>{Check(Math.Abs(beforeAttack-Side.CommandPower-30)<.0001 && Side.Officers.Any(o=>o.Using("assault",S.Day)));Tap("停止进攻");});
        Step("field record",()=>
        {
            Check(CurrentContact?.Outcome=="cancel" && Game.Controller(Find("通县")).Tag=="EHB");
            Tap("战斗记录");
        });
        Step("read previous battle",()=>{Check(_tab==3);Tap("通县战报");});
        Step("inspect a daily record",()=>Tap("逐日战况"));
        Step("plot milestones",()=>
        {
            Check(_tab==5 && CurrentContact?.DailyLog is [{Hours:1,Hour:1,GearA.Guns:>0}]);
            Tap("逐日曲线");
        });
        Step("battle hotkey",()=>{Press(Key.Escape);Press(Key.K);Check(_panel=="battle");});
        int breakout=0,withdrawTo=0,retiredArmy=0;
        Step("prepare a contested road",()=>
        {
            Check(Send("new 1936 GER",false).Ok);
            Close();S.GlobalAI=false;
            var defenders=Side;var enemy=Game.C("POL");
            int seat=defenders.Capital;
            withdrawTo=Map[seat].Adjacent.First(i=>Map[i].Adjacent.Length>=5 && !Map[i].Port);
            breakout=Map[withdrawTo].Adjacent.First(i=>i!=seat && !Map[seat].Adjacent.Contains(i) &&
                !Map[i].Port && Map[i].Adjacent.Length>=4);
            int start=Map[breakout].Adjacent.First(i=>i!=withdrawTo && !Map[withdrawTo].Adjacent.Contains(i));
            Game.RemoveUnits(defenders,0,false);Game.RemoveUnits(enemy,0,false);
            Check(Game.Declare(enemy,defenders,true).Ok &&
                Game.Reassign(enemy,Map[breakout].Adjacent.Where(i=>i!=withdrawTo).ToArray(),false).Ok &&
                Game.Spawn(defenders,"infantry",breakout,3).Ok && Game.Spawn(enemy,"armor",start,5).Ok);
            var guard=defenders.Armies.Single();guard.Org=.93;guard.Stocks=6;retiredArmy=guard.Id;
            Game.R(withdrawTo).Damage=.88;Game.R(withdrawTo).Rail=1;
            Check(Game.Direct(enemy,enemy.Armies.Single().Id,"attack",breakout).Ok);
            Game.Advance(1);_seen=S.NextNotice-1;_map.Recolor(Game);
            BattleView(S.Battles.Single(b=>b.To==breakout).Id);
        });
        Step("open the withdrawal staff map",()=>Tap("撤出守军"));
        Step("choose a covered route",()=>
        {
            Check(_showSupport && _supportTab==3 && Side.Armies.Single().Retreat==null);
            Tap("撤往 "+AtName(withdrawTo));
        });
        Step("issue an organized retreat",()=>{Check(_supportChoice==withdrawTo);Tap("确认撤出 3 师");});
        Step("inspect the marching report",()=>
        {
            var unit=Side.Armies.Single();
            Check(unit.At==breakout && unit.Retreat?.To==withdrawTo && unit.Arrive>S.Day &&
                CurrentContact?.Retreats.Single().Unit==retiredArmy);
            Tap("撤退记录 "+retiredArmy);
        });
        Step("track survivors",()=>{Check(_panel=="army" && Unit?.Retreat!=null);Game.Validate();});
        Step("restore original world",()=>{Check(Send("load "+slot,false).Ok);});
        Step("validate",()=>{Check(S.Player=="GER" && S.Clippings.Contains(S.News[0].Id));Game.Validate();Press(Key.Escape);});
        Step("menu",()=>{Check(_modal=="pause");Tap("世界局势");});
        Step("industrial graph",()=>Tap("工业曲线"));
        Step("back",()=>{Check(_yearIndex==3);Back();});
        Step("return",()=>Tap("返回战局"));
        GameState? world=null;
        Step("leave campaign",()=>{Check(_screen==Screen.Campaign && _modal=="");world=S;Press(Key.Escape);});
        Step("title",()=>Tap("返回主菜单"));
        Step("keep progress",()=>Tap("直接返回"));
        Step("try setup",()=>Tap("新建战局"));
        Step("cancel setup",()=>{Check(_screen==Screen.Setup && S!=world);Press(Key.Escape);});
        Step("resume",()=>{Check(S==world);Tap("返回当前战局    "+Game.Today);});
        Step("return to training menu",()=>{Check(_screen==Screen.Campaign && _modal=="" && S==world);Title();});
        Step("select exercise",()=>Tap("战术演练"));
        Step("start short assault",()=>Tap("开始协同进攻"));
        Step("select northern column from training hint",()=>
        {
            Check(_screen==Screen.Campaign && S.Exercise?.Key=="assault" && _paused);
            Tap("北平支队进攻 · 右键通县");
        });
        Step("attack from northern column",()=>
        {
            Check(_order=="attack");
            Click(_hits.First(h=>h.Tile==S.Exercise!.Goal).Rect.GetCenter());
        });
        Step("select the second direction",()=>Tap("南苑支队 · 支援进攻"));
        Step("support from south",()=>
        {
            Check(_order=="support");
            Click(_hits.First(h=>h.Tile==S.Exercise!.Goal).Rect.GetCenter());
            Check(Side.Armies.Any(u=>u.Order=="attack") && Side.Armies.Any(u=>u.Order=="support"));
        });
        Step("resolve lesson",()=>{Jump(18);Check(S.Exercise is {Passed:true,Bonus:true});});
        Step("finish lesson",()=>{Check(_modal=="score");Tap("退出演练");});
        Step("return from training",()=>{Check(_screen==Screen.Campaign && _modal=="" && S==world);Game.Validate();});
        Step("start a port exercise",()=>PracticeStart("channel"));
        Step("escort the evacuation",()=>Tap("派舰队护航"));
        Step("see the port fight",()=>Tap("接敌后查看调集增援"));
        Step("execute withdrawal",()=>
        {
            Check(S.Day==1 && _panel=="battle" && _tab==2 && Side.SeaMission=="escort");
            Tap("登船撤离");
        });
        Step("follow the withdrawing vessels",()=>
        {
            Check(PassageOpen && _trip is {Evacuating:true} && Side.Armies.Count(u=>u.Afloat)==2);
            Jump(5);
        });
        Step("verify the crossing",()=>{Check(S.Exercise is {Passed:true,Bonus:true} && _modal=="score");Tap("退出演练");});
        Step("coalition setup",()=>
        {
            Check(Send("new 1936 CHI",false).Ok && Send("declarewar JAP CHI",false).Ok);
            Tap("外交");
        });
        Step("open joint council",()=>Tap("协防"));
        Step("opt into joint defence",()=>Tap("成立统一战线"));
        Step("inspect allied troops",()=>
        {
            Check(Selected.Armies.Any(u=>u.Host==Side.Tag));
            Tap("派出部队");
        });
        Step("switch to incoming troops",()=>Tap("请求援军"));
        Step("inspect civil defence",()=>Tap("内阁"));
        Step("wartime administration",()=>Tap("战时"));
        Step("select a wartime seat",()=>
        {
            Check(_refuges.Length>0);
            Tap("驻地 "+_refuges[0].Name);
        });
        Step("move wartime government",()=>Tap("转往"+AtName(_selectedSeat)));
        Step("check convoy",()=>{Check(Side.Column?.Goal==_selectedSeat && Side.Column.At==Side.Capital);Tap("科研");});
        Step("open technology chart",()=>Tap("打开科技树"));
        Step("change research branch",()=>{Check(_modal=="programs");Press(Key.Right);});
        Step("inspect dependency",()=>{Check(_treeBranch=="电子");Tap("机电计算装置");});
        Step("queue a research route",()=>{Check(_project=="computing");Tap("规划至此");});
        Step("research calendar",()=>{Check(Side.ResearchTargets.Contains("computing"));Press(Key.Tab);});
        Step("calendar entry",()=>{Check(_seeSchedule);Tap("排期 机电计算装置");});
        Step("back to laboratories",()=>Tap("科研总览"));
        Step("open live advice",()=>{Check(_panel=="research");Tap("内阁");});
        Step("inspect priorities",()=>Tap("局势"));
        Step("check cabinet facts",()=>{Check(CouncilNotes(Side).Length>0 && _tab==1);Press(Key.Escape);});
        Step("choose air branch",()=>{Check(_modal=="");Tap("空军");});
        Step("open airbase desk",()=>Tap("管理航空联队   ·   0"));
        Step("inspect airport",()=>
        {
            Check(AirDeskOpen && _map.Mode==6 && _homeField==Side.Capital);
            Tap("机场 "+AtName(Side.Capital));
        });
        Step("set air superiority",()=>Tap("制空"));
        Step("stand up a wing",()=>Tap("组建并部署"));
        Step("select wing goal",()=>
        {
            Check(Side.Wings.Count==1 && _wingNumber==1 && Side.Wings[0].Mission=="superiority");
            TapHint("默认在航程内自动分配");
        });
        Step("air objective",()=>
        {
            Check(_order=="airgoal");
            Tap("机场 "+AtName(Side.Capital));
            Check(_sortieTarget==Side.Capital);
        });
        Step("issue to air wing",()=>Tap("下达联队任务"));
        Step("release an air wing",()=>{Check(Side.Wings[0].Target==Side.Capital);Tap("撤销编制");});
        Step("back to service",()=>{Check(Side.Wings.Count==0);Tap("返回空军任务");});
        Step("surface operations",()=>Tap("封锁"));
        Step("naval planning",()=>{Check(_tab==3);Tap("登陆");});
        Step("military administration",()=>{Check(_modal=="" && _tab==4);Tap("陆军");});
        Step("training roster",()=>Tap("组建"));
        Step("open division editor",()=>Tap("师编制设计"));
        Step("set draft name",()=>
        {
            Check(_modal=="designer" && _input.Visible);
            _input.Text="战地教导师";
            TapHint("移除步兵营");
        });
        Step("save edited pattern",()=>
        {
            Check(DraftDivision() is {Infantry:8,Name:"战地教导师",Width:16});
            TapHint("保存后不会更改");
        });
        Step("use pattern",()=>{Check(Side.Designs.Count==1);Tap("选用此编制");});
        Step("train an edited formation",()=>
        {
            Check(_modal=="" && _panel=="military" && _tab==1 && _recruit=="d1");
            Tap("开始训练");
        });
        Step("inspect supply priorities",()=>
        {
            Check(Side.Recruits.Any(r=>r.Design?.Id=="d1"));
            SelectArmy(Side.Armies[0].Id);
        });
        Step("read equipment",()=>Tap("补充"));
        Step("reserve stock",()=>Tap("优先补充"));
        Step("open refit page",()=>{Check(Unit?.Replacement=="first");Tap("编制与姿态");});
        Step("edit a serving formation",()=>Tap("改编"));
        Step("return to corps",()=>{Check(_converting && _modal=="designer");Press(Key.Escape);});
        Step("trace the corps supply route",()=>Tap("补给"));
        Step("inspect capacity",()=>
        {
            Check(_panel=="supply" && _map.Mode==3 && _tab==1 && Game.TraceSupply(Side,_area).Linked);
            Tap("全国运力");
        });
        Step("forecast the peak rail load",()=>{Check(_tab==0);Tap("试算战时满载");});
        Step("inspect normal dispatches",()=>{Check(_fullFreight);Tap("返回今日运量");});
        Step("back to same roster",()=>{Check(!_fullFreight && _tab==0);Tap("返回部队");});
        Step("move supplies onto the map",()=>
        {
            Check(Unit?.Replacement=="first" && _panel=="army");
            Send("spawn infantry 卢沟桥 18",false);
            Tap("陆军补给");
        });
        Step("inspect truck shortage",()=>
        {
            Check(_panel=="supply" && _tab==0 && Game.TraceSupply(Side,Find("卢沟桥")).Share<1);
            OpenSupplies(Find("卢沟桥"),true);
        });
        Step("motor transport desk",()=>{Send("add_equipment 500 trucks",false);Tap("汽车运输");});
        Step("assign a truck company",()=>{Check(_tab==2);Tap("派出 1 连");});
        Step("column in transit",()=>
        {
            Check(Game.PostStatus(Side,_area) is {Companies:1,Days:>0,Capacity:0});
            Tap("撤回车队");
        });
        Step("return to station",()=>{Check(Side.Columns[_area].Returning);Tap("查看本站线路");});
        Step("order track",()=>Tap("铺轨"));
        Step("open rail work list",()=>
        {
            Check(Side.Building.Any(b=>b.At==Find("卢沟桥") && b.Kind=="rail"));
            Tap("施工队列");
        });
        Step("construction order is visible",()=>{Check(_panel=="build" && _tab==1);SelectArmy(Side.Armies[0].Id);});
        Step("open a narrow salient",()=>
        {
            Check(_modal=="" && Unit!=null);Game.Validate();
            Check(Send("new 1936 GER",false).Ok);
            Check(Send("declarewar GER POL",false).Ok && Send("tp 1 2061",false).Ok);
            foreach(int site in Map[2061].Adjacent.Where(i=>i!=2108))
                Check(Send($"setcontroller POL {site}",false).Ok);
            Close();
        });
        Step("open pocket warning",()=>Tap("退路告急"));
        Step("choose the field to evacuate",()=>{Check(_panel=="pockets");InspectPocket(2061);});
        Step("issue a staged fallback",()=>
        {
            Check(Warnings.Any(r=>r.At==2061 && !r.Isolated && r.Route[0]==2108));
            TapHint("编组下达撤退命令");
        });
        Step("display the planned withdrawal",()=>
        {
            Check(_panel=="army" && Unit is {At:2061,Order:"move"} && Unit.Route[0]==2108);
            Check(Send("setcontroller POL 2108",false).Ok);
            Press(Key.O,alt:true);
        });
        Step("open the relief preview",()=>
        {
            Check(_panel=="pockets" && Warnings.Any(r=>r.At==2061 && r.Isolated));
            var report=Warnings.First(r=>r.At==2061);
            Check(report.Breach!=0);Tap("评估解围 · "+AtName(report.Breach));
        });
        Step("check forecast",()=>{Check(_modal=="" && _panel=="forecast" && Unit!=null);Game.Validate();});
        Step("order an aerial survey",()=>
        {
            Check(Send("new 1936 GER",false).Ok && Send("ai off",false).Ok);
            Check(Send("declarewar GER POL",false).Ok && Send("spawn armor 华沙 4 POL",false).Ok);
            Close();OpenAirDesk(Side.Capital);
        });
        Step("select reconnaissance",()=>Tap("侦察"));
        Step("set photo objective",()=>{Check(_mission=="recon");TapHint("侦察敌方控制地块");});
        Step("choose Warsaw for reconnaissance",()=>{Check(_order=="airgoal");Select(Find("华沙"));});
        Step("deploy reconnaissance aircraft",()=>Tap("组建并部署"));
        Step("await photographs",()=>
        {
            Check(Side.Wings.Single().Mission=="recon" && Side.Wings.Single().Target==Find("华沙"));
            Check(Send("step 8",false).Ok);Close();
        });
        Step("open the photo ledger",()=>{Check(Side.Reports.Count==2);Tap("航报 2");});
        Step("select a dated sighting",()=>{Check(_panel=="fleet" && _tab==6);Tap("侦察 华沙");});
        Step("inspect an earlier flight",()=>{Check(_sighting==Find("华沙"));TapHint("前一份航报");});
        Step("return to squadrons",()=>{Check(CurrentPhoto()?.Day==4);Tap("返回联队");});
        Step("open foreign affairs",()=>{Check(_modal=="" && AirDeskOpen);_foreign="POL";Press(Key.E);});
        Step("compare military reports",()=>
        {
            Check(ForeignOpen && _intelligence is {Shared:false,Photos:2} && _staging is {Staging:>0});
            Tap("研判");
        });
        Step("classified plans remain hidden",()=>
        {
            Check(_tab==2 && _hits.All(x=>x.Hint!="显示作战地区"));
            TapHint("未下达进攻");
        });
        Step("survey a front without issuing orders",()=>
        {
            Check(_studyPath && _hits.Any(h=>h.Label.StartsWith("测绘目标 ")));
            Tap("各国");
        });
        Step("filter belligerents",()=>Tap("交战"));
        Step("inspect current opponent",()=>{Check(_countrySet==3);Tap(Selected.Name);});
        Step("link the photo archive",()=>{Check(_tab==0 && Selected.Tag=="POL");Tap("航报  2");});
        Step("check latest report",()=>
        {
            Check(_modal=="" && _panel=="fleet" && CurrentPhoto()?.Day==8);Game.Validate();
            Check(Send("new 1936 GER",false).Ok);Close();_foreign="POL";Panel("diplomacy");
        });
        Step("relationship restrictions",()=>
        {
            Check(_hits.Any(h=>h.Label=="缔结同盟" && h.Left==null && h.Hint.Contains("+45")));
            Tap("准备战争理由");
        });
        Step("review pending justification",()=>
        {
            Check(S.Orders.Any(o=>o.Target=="POL") && !Side.Hostile("POL"));Tap("取消战争准备");
        });
        Step("enable free diplomacy",()=>{Check(S.Orders.Count==0 && Send("allowdiplo on",false).Ok);});
        Step("preview declaration",()=>Tap("宣战"));
        Step("review the warning",()=>{Check(!Side.Hostile("POL"));Tap("暂缓");});
        Step("revisit declaration",()=>{Check(!Side.Hostile("POL"));Tap("宣战");});
        Step("sign declaration",()=>Tap("确认宣战"));
        Step("check declared war",()=>{Check(Side.Hostile("POL"));Game.Validate();});
        int convoyArmy=0;
        Step("book Atlantic transport",()=>
        {
            Check(Send("new 1936 USA",false).Ok && Send("ai off",false).Ok && Send("allowdiplo on",false).Ok);
            Check(Send("ally ENG",false).Ok);
            convoyArmy=Side.Armies[0].Id;
            Check(Send($"tp {convoyArmy} 纽约",false).Ok && Send($"move {convoyArmy} 利物浦",false).Ok);
            Check(Send("step 9",false).Ok);Close();Panel("fleet");
        });
        Step("find the fleet desk",()=>Tap("舰队任务"));
        Step("open troop transport",()=>Tap("部队海运   ·   1"));
        Step("confirm the Atlantic route",()=>
        {
            Check(PassageOpen && _trip?.Id==convoyArmy && _trip.AtSea && _course is {Length:>4000});
            Tap("海运部队 "+convoyArmy);
        });
        Step("inspect moving ships",()=>Tap("定位船队"));
        Step("assign an escort",()=>
        {
            Check(_followVessel && _map.Perspective && _field.Ships>0);
            Tap("派舰护航");
        });
        Step("verify local patrol assignment",()=>
        {
            Check(_trip!=null && Side.Patrol==_trip.Weakest && Side.SeaMission=="escort");
            Tap("航线全览");
        });
        Step("return from the sea chart",()=>{Check(!_followVessel && _map.Zoom<1);Tap("返回舰队");});
        Step("end the sea inspection",()=>
        {
            Check(_tab==1 && _panel=="fleet" && !PassageOpen);Game.Validate();
            Check(Send("new 1936 GER",false).Ok);Close();Press(Key.Q);
        });
        Step("inspect party support",()=>{Check(NationOpen);Tap("议会派");});
        Step("launch a political campaign",()=>Tap("争取支持    ·    22 政治点"));
        Step("jump to laws",()=>
        {
            Check(S.Timers.ContainsKey("canvass/"+Side.Tag) && _partyIndex==0);
            Tap("后备人力");
        });
        Step("read service restrictions",()=>{Check(_tab==2);Tap("全民动员");});
        Step("preview service law",()=>
        {
            Check(_hits.Any(h=>h.Label=="签署全民动员" && h.Left==null));Tap("战时征召");
        });
        Step("sign the selected law",()=>{Check(Side.Conscription==2 && _billLevel==3);Tap("签署战时征召");});
        Step("wait for recruits",()=>
        {
            Check(Side.DraftBalance>0 && Side.Conscription==3 && Send("step 35",false).Ok);Close();
        });
        Step("mobilization and cabinet reports",()=>
        {
            Check(Side.Reporting>0 && Side.DraftBalance<Side.DraftBatch);Tap("内阁");
        });
        Step("inspect home service",()=>{Check(_tab==3);Tap("后方");});
        Step("inspect recovery schedule",()=>{Check(_tab==5);Tap("查看兵役法令");});
        Step("cabinet ledger",()=>{Check(_tab==2);Tap("内阁");});
        Step("inspect a monthly series",()=>{Check(_tab==3);Tap("燃料");});
        Step("map overview",()=>
        {
            Check(_ledgerMeasure==3 && _panel=="nation");Game.Validate();Panel("");
            Check(Send("tp 1 柏林",false).Ok && Send("tp 2 马格德堡",false).Ok);
            _map.Focus(Find("柏林"),1.22f,new(737,439));
        });
        Step("toggle counter filter",()=>{Press(Key.M);Check(UnitFilter==2);});
        Step("restore visible counters",()=>{Check(!_hits.Any(h=>h.Units is {Length:>0}));Press(Key.M);});
        Step("group nearby counters",()=>
        {
            var marker=_hits.First(h=>h.Label=="展开驻军" && h.Units?.Contains(1)==true);
            Check(marker.Units is {} troops && troops.Contains(2) && troops.All(id=>Side.Armies.Any(a=>a.Id==id)));
            Click(marker.Rect.GetCenter());
            Check(_flight!=null && _team.Count==0);
            MoveLens(1);
        });
        Step("choose the correct tile after zoom",()=>
        {
            var one=_hits.First(h=>h.Units?.Contains(1)==true);
            Check(_map.Zoom>=6.85f && !one.Units!.Contains(2));
            Click(one.Rect.GetCenter());
        });
        Step("final state",()=>
        {
            Check(_panel=="army" && _team.Contains(1) && !_team.Contains(2));Game.Validate();
        });

        // Short, independent runs for software rendering and input debugging.
        // Enter through the real lobby and retain the same mouse events.
        var part=Opt("smoke-part");
        if(part=="lens")
        {
            _testSteps=new(_testSteps.Take(4));
            string standing="";
            Step("focus the camera on one field formation",()=>
            {
                SelectForces([1,2]);_flight=null;_map.Focus(Unit!.At,10.5f,new(800,420));
                _map.Tilt=44;
                standing=Game.Serialize();
                Press(Key.F11);
            });
            Step("see only the table and live pieces",()=>
            {
                Check(_fieldView && _atlasOnly && _field.Formations>0 && _hits.Count==0 && _team.SetEquals([1,2]));
                Click(new(710,418));Drag(new(764,451),new(772,451));
                Check(standing==Game.Serialize() && _fieldView);
                Click(new(831,462),MouseButton.Right);
                Check(!_fieldView && !_atlasOnly && _panel=="army" && _team.SetEquals([1,2]) && standing==Game.Serialize());
            });
            Step("restore command without issuing an invisible order",()=>
            {
                Check(_hits.Any(h=>h.Label=="移动"));
                Click(new(1576,786),MouseButton.Right);
                Check(_fieldView);Press(Key.H);
                Check(!_atlasOnly && _team.SetEquals([1,2]) && standing==Game.Serialize());
                Press(Key.F11);Press(Key.Escape);
                Check(!_atlasOnly && _team.SetEquals([1,2]));
                Game.Validate();
            });
            return;
        }
        if(part=="sector")
        {
            _testSteps=new(_testSteps.Take(4));
            int departure=0;
            Step("mark an advance and a later objective",()=>
            {
                Check(Send("offensive 1,2 波兹南",false).Ok && Send("phase 1 罗兹",false).Ok &&
                    Send("operation 1 dawn",false).Ok);
                SelectForces([1,2]);departure=ActivePlan()!.ExecuteAt;_flight=null;
                _map.Focus(2115,6,new(846,389));
            });
            Step("adjust the starting edge from the map",()=>
            {
                Press(Key.Z);Check(_order=="border" && SelectedAdvance()?.Id==1);
                Drag(FieldPoint(2115,true),FieldPoint(2158,true),button:MouseButton.Right);
                Check(ActivePlan() is {Id:1,Running:true} op && op.ExecuteAt==departure && _order=="" &&
                    op.Line.SequenceEqual([2115,2158]) && op.Goals.SequenceEqual([Find("波兹南")]) &&
                    op.Following.Single().Goals.SequenceEqual([Find("罗兹")]));
                Game.Validate();
            });
            Step("order only the detached wing to screen",()=>
            {
                SelectForces([2]);Press(Key.Z);Check(SelectedAdvance()==null);
                Drag(FieldPoint(2115,true),FieldPoint(2115,true),button:MouseButton.Right);
                Check(ActivePlan() is {Kind:"border"} && S.FieldPlans.Any(p=>p.Id==1 && p.Running));
                Game.Validate();
            });
            return;
        }
        if(part=="approach")
        {
            _testSteps=new(_testSteps.Take(4));
            int approaching=0;
            Step("enter a vacant field",()=>
            {
                Check(Send("new 1936 CHI",false).Ok);S.GlobalAI=false;
                Check(Send("declarewar CHI EHB",false).Ok);
                Game.RemoveUnits(Game.C("EHB"),0,false);
                Check(Send("attack 61 通县",false).Ok);
                Game.AdvanceHours(1);
                var b=Game.Encounter(61)!;
                Check(b.Unopposed && Game.ApproachHours(b)>0);
                approaching=b.Id;SelectForces([61]);_flight=null;
                _map.Focus(Find("通县"),7.5f,new(875,404));
            });
            Step("read an arrival estimate on the map",()=>
            {
                Check(_hits.Any(h=>h.Battle==approaching && h.Hint.Contains("未遇守军") && h.Hint.Contains("抵达")));
                Check(UnitTask(Unit!)=="推进中" && _hits.Any(h=>h.Label.StartsWith("查看推进")));
                BattleView(approaching);
            });
            Step("move fresh defenders into the same field",()=>
            {
                Check(_hits.Any(h=>h.Label=="抵达时间"));
                var b=CurrentContact!;
                Game.Raise(Game.C("EHB"),"infantry",3,b.To);
                b.Reassemble=true;Game.AdvanceHours(1);_map.Invalidate();
            });
            Step("replace the road marker with fire balance on contact",()=>
            {
                Check(UnitTask(Side.Armies.Single(u=>u.Id==61))=="主攻" && CurrentContact is {Unopposed:false} b && b.Id==approaching && b.Garrison.Divisions>0 &&
                    _hits.Any(h=>h.Label=="有效火力") && !_hits.Any(h=>h.Label=="抵达时间"));
                Game.Validate();
            });
            return;
        }
        if(part=="newarmy")
        {
            _testSteps=new(_testSteps.Take(4));
            int leader=0;
            Step("prepare a field army",()=>
            {
                Check(Send("offensive 1,2 华沙",false).Ok);
                SelectForces([1,2]);leader=Game.VacantCommand(Side,Chosen)!.Id;
            });
            Step("appoint an idle general",()=>
            {
                Tap("新军团");
                Check(_leader==leader && _team.SetEquals([1,2]) && ActivePlan()?.Id==1 &&
                    Chosen.All(u=>u.Leader==leader));
            });
            Step("operate via the new portrait",()=>
            {
                Tap("执行 "+Side.Officers[leader-1].Name+" 的计划");
                Check(ActivePlan() is {Running:true});
                SelectForces([1]);
                Press(Key.J,shift:true);
                Check(_leader!=leader && Unit!.Leader==_leader && ActivePlan() is {Id:1,Running:true});
                Game.Validate();
            });
            return;
        }
        if(part=="mixed")
        {
            _testSteps=new(_testSteps.Take(4));
            int action=0;
            Step("commit the first column",()=>
            {
                Check(Send("new 1936 CHI",false).Ok);S.GlobalAI=false;
                Check(Send("declarewar CHI EHB",false).Ok && Send("tp 64 南苑",false).Ok);
                Check(Send("attack 61 通县",false).Ok);
                Game.AdvanceHours(1);
                action=Game.Encounter(61)!.Id;
                SelectForces([60,61,64]);_flight=null;
                _map.Focus(Find("通县"),7,new(888,386));
            });
            Step("support only with the adjacent free force",()=>
            {
                Drag(FieldPoint(Find("通县")),FieldPoint(Find("通县")),button:MouseButton.Right,ctrl:true);
                Check(_team.SetEquals([60,61,64]) && _retainedOrders.Keys.ToHashSet().SetEquals([60,61]));
                Check(Chosen.Single(u=>u.Id==64).Order=="support" && Chosen.Single(u=>u.Id==61).Order=="attack");
                Game.AdvanceHours(1);
                Check(Game.Encounter(61)?.Id==action && Game.Encounter(64)?.Id==action);
            });
            Step("keep the reasons on the original roster",()=>
            {
                Check(_hits.Any(hit=>hit.Hint.Contains("本次保留原令") && hit.Hint.Contains("未与目标相邻")));
                Game.Validate();
            });
            return;
        }
        if(part=="amend")
        {
            _testSteps=new(_testSteps.Take(4));
            int when=0;
            Vector2 Grip(int number)
            {
                var target=_hits.LastOrDefault(h=>h.Stage?.Number==number);
                Check(target!=null,"Missing map objective #"+number);
                return target!.Rect.GetCenter();
            }
            Step("post a two-stage order",()=>
            {
                Check(Send("offensive 1,2 波兹南",false).Ok && Send("phase 1 华沙",false).Ok &&
                    Send("operation 1 dawn",false).Ok);
                SelectForces([1,2]);_tab=1;_flight=null;
                when=ActivePlan()!.ExecuteAt;
                _map.Focus(Find("罗兹"),3.3f,new(866,385));
            });
            Step("move a numbered target",()=>
            {
                Drag(Grip(2),FieldPoint(Find("罗兹")));
                Check(ActivePlan() is {Running:true} op && op.ExecuteAt==when && when>0 &&
                    op.Goals[0]==Find("波兹南") && op.Following.Single().Goals[0]==Find("罗兹"));
            });
            Step("stretch a target into a line",()=>
            {
                Drag(Grip(2),FieldPoint(Find("华沙")),true);
                Check(ActivePlan()!.Following.Single().Goals is [var origin,..,var goal] &&
                    origin==Find("罗兹") && goal==Find("华沙"));
            });
            Step("cancel a live edit",()=>
            {
                var p=Grip(1);
                _Input(new InputEventMouseButton{Position=p,ButtonIndex=MouseButton.Left,Pressed=true});
                Check(_stageMove!=null);
                Press(Key.Escape);
                _Input(new InputEventMouseButton{Position=p,ButtonIndex=MouseButton.Left,Pressed=false});
                Check(_stageMove==null && ActivePlan()?.Goals[0]==Find("波兹南") && _panel=="army");
                Game.Validate();
            });
            return;
        }
        if(part=="coverage")
        {
            _testSteps.Clear();
            int before=0,divisions=0,gaps=0;
            int[] reserve=[];
            Step("bring up the north China front",()=>Tap("立即参战"));
            Step("select the contested sector",()=>Tap("平津战局"));
            Step("take the defending army",()=>Tap("接管 中国"));
            Step("enter at the first midnight",()=>Tap("以中国参战"));
            Step("draw one outpost back if the entire line is manned",()=>
            {
                var coverage=Game.Coverage(ActivePlan()!);
                if(coverage.Vacant.Length!=0)return;
                Check(!_hits.Any(h=>h.Label=="补齐防线"),"Already occupied posts should not request new divisions");
                var guard=Chosen.First(u=>coverage.Held.Contains(u.At) && u.Route.Count==0 &&
                    Side.Armies.Count(a=>a.Route.LastOrDefault(a.At)==u.At)==1 && Game.Encounter(u.Id)==null);
                Check(Send($"move {guard.Id} 保定",false).Ok);
                SelectForces(Game.OpeningStatus()!.Units);_tab=1;
            });
            Step("send troops to the vacant posts",()=>
            {
                var entry=Game.OpeningStatus()!;
                var plan=ActivePlan()!;
                var coverage=Game.Coverage(plan);
                Check(_paused && S.Player=="CHI" && coverage.CanFill);
                before=Chosen.Length;divisions=Chosen.Sum(u=>u.Divisions);gaps=coverage.Vacant.Length;
                reserve=entry.Reserve;
                TapHint("保留原部队的驻地");
            });
            Step("inspect new road orders and untouched reserves",()=>
            {
                var entry=Game.OpeningStatus()!;
                var coverage=Game.Coverage(ActivePlan()!);
                Check(_paused && _tab==1 && Chosen.Length>before && Chosen.Sum(u=>u.Divisions)==divisions &&
                    coverage.Vacant.Length<gaps && _team.SetEquals(entry.Units) && reserve.SequenceEqual(entry.Reserve));
                Check(Chosen.All(u=>u.Station==u.At || u.Route.LastOrDefault()==u.Station));
                Game.Validate();
            });
            return;
        }
        if(part=="openings")
        {
            _testSteps.Clear();
            Step("open the campaign book",()=>Tap("立即参战"));
            Step("choose the Polish front",()=>Tap("波兰战役"));
            Step("choose an attacking side",()=>Tap("接管 德国"));
            Step("open the live world",()=>Tap("以德国参战"));
            Step("inspect the opening line",()=>
            {
                Check(_screen==Screen.Campaign && _paused && S.Entry?.Tag=="GER" && _briefExpanded && _team.Count>=2);
                Check(Game.Conflict("GER","POL")!=null && S.Exercise==null);
                Tap("发起攻势");
                Check(S.FieldPlans.All(p=>p.Running));
            });
            Step("dispatch the unassigned reserve",()=>
            {
                Tap("预备队");
                Check(Chosen.All(u=>u.FieldPlan==0) && _team.Count>0);
                int[] reserve=[.._team];
                Tap("查看 华沙");
                Check(_map.Project(Find("华沙")).DistanceTo(new Vector2(889,454))<2 &&
                    _team.SetEquals(reserve),"Locating an objective changed the reserve selection or missed the city");
            });
            Step("rally the opening group",()=>{Tap("主力");Check(_team.SetEquals(Game.OpeningStatus()!.Units));});
            Step("pause the coordinated offensive",()=>{Tap("暂停攻势");Check(S.FieldPlans.All(p=>!p.Running));TapHint("收起任务");});
            Step("restore ordinary theatre list",()=>{Check(!_briefExpanded);Tap("战役简报");Check(_briefExpanded);Game.Validate();});
            return;
        }
        if(part=="relief")
        {
            _testSteps=new(_testSteps.Take(4));
            int battle=0,lead=0,other=0;
            Step("open two assault axes",()=>
            {
                Check(Send("new 1936 CHI",false).Ok);S.GlobalAI=false;
                Check(Send("declarewar CHI EHB",false).Ok && Send("tp 64 南苑",false).Ok);
                Check(Send("order 61,64 attack 通县",false).Ok);
                Game.AdvanceHours(2);
                var fight=S.Battles.Single(b=>b.To==Find("通县"));
                battle=fight.Id;lead=fight.Lead;
                var line=fight.Troops.Single(t=>t.Role=="attack");
                other=line.Unit;
                BattleView(battle);InspectLine(fight,line);
            });
            Step("handover through the division panel",()=>
            {
                Tap("接替主攻");
                Check(CurrentContact is {Handovers:1} b && b.Lead==other && b.FormerLead==lead && b.Id==battle);
                Check(ContactHint(CurrentContact!).Contains("主攻换手"));
            });
            Step("the next hour keeps the original battle",()=>
            {
                Game.AdvanceHours(1);
                Check(CurrentContact is {Active:true,Handovers:1} b && b.Lead==other && b.Attacking(lead));
                Game.Validate();
            });
            return;
        }
        if(part=="armygroups")
        {
            _testSteps=new(_testSteps.Take(4));
            int officer=0;
            Step("select second column and draw independent lines",()=>
            {
                Close();officer=Side.Armies[0].Leader;
                Check(Send("offensive 1 华沙").Ok && Send("axis 2 2115 波兹南").Ok);
                SelectForces([2]);
            });
            Step("reassign via the command strip",()=>
            {
                var post=_hits.Single(h=>h.Label=="选中 "+Side.Officers[officer-1].Name);
                Click(post.Rect.GetCenter(),MouseButton.Right);
                Check(Unit?.Leader==officer && _team.SetEquals([2]) && S.FieldPlans.Count==2);
            });
            Step("signal both plans without moving the camera",()=>
            {
                var at=_map.Center;
                Tap("执行 "+Side.Officers[officer-1].Name+" 的计划");
                Check(S.FieldPlans.All(p=>p.Running) && _map.Center==at && _team.SetEquals([2]));
                Tap("选中 "+Side.Officers[officer-1].Name);
            });
            Step("pause all from the toolbar",()=>
            {
                Check(_team.Contains(1) && _team.Contains(2));Tap("暂停 2");
                Check(S.FieldPlans.All(p=>!p.Running));Press(Key.Enter,shift:true);
                Check(S.FieldPlans.All(p=>p.Running && p.ExecuteAt>0));Game.Validate();
            });
            return;
        }
        if(part=="contactcards")
        {
            _testSteps.Clear();
            Step("send both wings on a busy front",()=>
            {
                LaunchOpening("poland","GER",true);
                Check(Send("operation 1,2 run",false).Ok && Send("step 18h",false).Ok);
                if(_modal=="article")Close();
                _flight=null;_map.Tilt=56;
                _map.Focus(Find("波兹南"),4.5f,new(745,430));_map.Invalidate();
            });
            Step("inspect the full command map at first contact",()=>
            {
                ReportCounters();
                var cards=_stacks.Where(m=>Full.HasPoint(m.Point) && m.Column==m.Box && m.Places==1 &&
                    OnPaper(new Rect2(m.Point-Vector2.One*10,Vector2.One*20))).ToArray();
                Check(cards.Length>=14 && _flares.Count>0,"Missing operational cards or battle markers");
                Check(cards.Count(m=>m.Box.Grow(14).HasPoint(m.Point))>cards.Length/2,
                    "Most visible counters should cover or closely track their assigned ground");
                foreach(var m in cards)
                {
                    Check(!_stacks.Any(other=>m!=other && other.Box.Intersects(m.Box)) &&
                        !_flares.Any(f=>f.Box.Intersects(m.Box)),"A formation covers another counter or a battle");
                    var shift=UseChart?_chartOffset-_startOffset:Vector2.Zero;
                    int index=HitAt(m.Box.GetCenter()+shift);
                    Check(index>=0 && _hits[index].Units!=null,"The counter centre must be clickable");
                    var hit=_hits[index];
                    Check((m.Troops[0].Retreat!=null || hit.Tile==m.Tile) &&
                        (m.Country==Player?hit.Units!.Contains(m.Troops[0].Id):hit.Units!.Length==0),
                        "Counter hit area changes the post or discloses enemy unit IDs");
                }
                Game.Validate();
            });
            return;
        }
        if(part=="counters")
        {
            _testSteps=new(_testSteps.Take(4));
            Vector2 prior=default;
            Step("ground the counters on rural posts",()=>
            {
                Close();
                Check(Game.MoveNow(Side,Side.Armies[0],2115).Ok);
                _map.Focus(2115,3.8f,new(880,410));
                Press(Key.A,ctrl:true);
            });
            Step("render and hit test agree on the post",()=>
            {
                int leader=Side.Armies[0].Id;
                var m=_stacks.Single(b=>b.Troops.Any(a=>a.Id==leader));
                var h=_hits.Single(h=>h.Units?.Contains(leader)==true);
                Check(m.Box.HasPoint(m.Point) && m.Tile==2115 && h.Tile==2115,"Counter drifted off a free post");
                prior=h.Rect.GetCenter();Click(prior);
                Check(_team.SetEquals([leader]));
            });
            Step("selection leaves the counter in place",()=>
            {
                var h=_hits.Single(h=>h.Units?.Contains(Side.Armies[0].Id)==true);
                Check(h.Rect.GetCenter().DistanceTo(prior)<2,"The card jumped when selected");
                for(int i=0;i<_stacks.Count;i++)
                    for(int j=0;j<i;j++)Check(!_stacks[i].Box.Intersects(_stacks[j].Box),"Counters overlap");
                ReportCounters();Game.Validate();
            });
            return;
        }
        if(part=="")return;
        if(part=="chronicle")
        {
            _testSteps=new(_testSteps.Take(4));
            int objective=Find("马格德堡"),sailing=Oceans.Zone("NS")!.Id;
            int depart=0;
            Step("issue a ground movement",()=>
            {
                Close();Check(Send("ai off",false).Ok);
                SelectForces([Side.Armies[0].Id]);
                Check(Send($"move {Ids} {objective}",false).Ok && _panel=="army");
            });
            Step("synchronize in six hours",()=>Tap("+6 小时"));
            Step("increase H-hour",()=>{Check(Unit!.ExecuteAt==Game.TotalHours+6);TapHint("推迟一小时");});
            Step("decrease H-hour",()=>{Check(Unit!.ExecuteAt==Game.TotalHours+7);Tap("−1时");});
            Step("remove the wait",()=>{Check(Unit!.ExecuteAt==Game.TotalHours+6);Tap("立即");});
            Step("request local dawn",()=>
            {
                Check(Unit!.Executing && Unit.ExecuteAt==0);
                depart=Game.TotalHours+Game.ToDawn(objective);
                Tap("拂晓 "+Simulation.AtHour(depart)[11..]);
            });
            Step("reach the final hour before dawn",()=>
            {
                Check(Unit!.ExecuteAt==depart);
                Check(Send("hour "+(depart-Game.TotalHours-1),false).Ok && Unit.To==0);
            });
            Step("depart with the hourly key",()=>Press(Key.Period,shift:true));
            Step("inspect the departing troops",()=>
            {
                Check(Unit!.To!=0 && Unit.DepartedAt==depart && Game.LocalHour(objective)==6);
                Panel("");Check(Send("journal",false).Ok);
                S.MerchantLosses.AddRange([new(0,sailing,"GER","ENG",8),new(12,sailing,"GER","ENG",9)]);
                Check(Send("until 1936-01-13T00:00",false).Ok);
                Close();OpenArticle(S.News.Single(n=>n.Topic=="convoyloss").Id);
            });
            Step("follow a dispatch to sea",()=>{Check(_modal=="article");Tap("查看海区");});
            Step("verify naval contacts",()=>
            {
                Check(_panel=="waters" && _sea==sailing && _tab==2 && _map.Mode==WarTable.NavalMode);
                Check(Game.LossesAtSea(sailing).Sum(m=>m.Sunk)==17);
                Check(_marks!=null && _markRegions.Count>2*Nations.Count);
                Game.Validate();
            });
            Step("two declarations on the same watch",()=>
            {
                Panel("");_stopMajor=true;_seen=S.NextNotice-1;
                Check(Game.Declare(Side,Game.C("POL"),true).Ok && Game.Declare(Side,Game.C("DEN"),true).Ok);
                AfterTurn();
                Check(_modal=="article" && _bulletinSet && _editions.Length==2 && _article==_editions[0]);
            });
            Step("open a theatre from its declaration",()=>Tap("查看战区"));
            Step("retain selected edition across the theatre",()=>
            {
                Check(_modal=="war" && _mappedWar?.Id==Game.Article(_article)?.Conflict);
                Press(Key.Escape);
            });
            Step("continue to the other bulletin",()=>
            {
                Check(_modal=="article" && _article==_editions[0]);
                Tap("下一则要闻");
            });
            Step("finish the combined edition without replaying it",()=>
            {
                Check(_article==_editions[1]);Press(Key.Space);AfterTurn();
                Check(_modal=="");Game.Validate();
            });
            return;
        }
        if(part=="resistance")
        {
            _testSteps=new(_testSteps.Take(4));
            Step("start an occupation",()=>
            {
                Close();Check(Send("ai off",false).Ok);
                Check(Game.Declare(Game.C("GER"),Game.C("YUG"),true).Ok);
                Check(Game.Annex(Game.C("GER"),Game.C("YUG"),"defeat").Ok);
                foreach(int i in Origins["YUG"])Game.R(i).Resistance=46;
                Check(Send("step 7",false).Ok);Close();Panel("military");
            });
            Step("open security",()=>Tap("守备"));
            Step("read activity",()=>Tap("敌后联络"));
            Step("check occupier intelligence",()=>
            {
                Check(_tab==5 && _districtReports is [{Arms:null,Occupier:true,EnRoute:null}]);
                Tap("检查守备任务");
            });
            Step("change to Britain",()=>
            {
                Check(_tab==4 && Send("tag ENG",false).Ok);
                Check(Game.Declare(Side,Game.C("GER"),true).Ok);
                Side.Guns=15000;Side.Power=180;Side.Fuel=9000;Game.R(48).Airfield=3;
                Close();Panel("military");_tab=4;
            });
            Step("make contact",()=>Tap("敌后联络"));
            Step("supply the movement",()=>Tap("安排空运    −12 政治点"));
            Step("inspect the departure field",()=>{Check(Side.Drop!=null && Side.Guns==14760);Tap("定位起飞机场");});
            Step("secure Belgrade",()=>
            {
                Check(_area==Side.Drop!.From && Send("step 5",false).Ok);Close();
                var band=S.Resistance["YUG"];Check(band.Received>0);
                band.Organization=62;
                Check(Game.Reassign(Side,Origins["YUG"],false).Ok && Game.MoveNow(Side,Side.Armies[0],989).Ok);
                Panel("military");_tab=5;
            });
            Step("review terms of transfer",()=>Tap("恢复政府    −24 政治点"));
            Step("hand over the capital",()=>{Check(_paused && !Game.C("YUG").Active);Tap("确认交还 · "+Name("YUG"));});
            Step("check new authority",()=>{Check(Game.C("YUG").Active && Game.R(989).Control=="YUG");Game.Validate();});
            return;
        }
        if(part=="aid")
        {
            _testSteps=new(_testSteps.Take(4));
            Step("obtain a transit permit",()=>
            {
                Close();
                foreach(string cmd in new[]{"ai off","tag CHI","declarewar JAP CHI","allowdiplo on","ally YUN",
                    "negotiate yunnanrail","tag FRA","step 1"})
                {
                    var reply=Send(cmd,false);Check(reply.Ok,cmd+" "+reply.Message);
                }
                var vote=S.Choices.Single(q=>q.Brief=="yunnanrail");
                Check(Send("decide "+vote.Id+" a",false).Ok && Game.Signed("yunnanrail"));
                Close();_foreign="CHI";_quantity=1;Panel("diplomacy");
            });
            Step("open aid",()=>Tap("援助"));
            Step("choose trucks",()=>Tap("卡车"));
            Step("choose rail",()=>{Check(_tab==3 && _aidOffers.Length==2);Tap("滇越铁路");});
            Step("dispatch one truck",()=>
            {
                Check(_aidChoice=="yunnanrail" && _aidOffers[1].Forecast is {Received:>0});
                Tap("确认援助 中国");
            });
            Step("open the bill",()=>Tap("查看现有援助货单"));
            Step("focus the transfer port",()=>
            {
                Check(WaybillOpen && _mappedBill is {RelayName:"滇越铁路",Received:>0} &&
                    _seaEnd>0 && _seaEnd<_cargoPath.Length-2);
                Tap("海防");
            });
            Step("verify exact port",()=>{Check(_map.Selected==162);Tap("返回合同");});
            Step("check aid contract",()=>{Check(_tab==2 && _agreement is {Relay:"yunnanrail",Goods:"trucks"});Game.Validate();});
            return;
        }
        if(part=="negotiations")
        {
            _testSteps=new(_testSteps.Take(4));
            Step("create an allied corridor",()=>
            {
                Close();
                foreach(string cmd in new[]{"annex AUS","allowdiplo on","ally ITA","ally ROM","declarewar ITA GRE"})
                    Check(Send(cmd,false).Ok,cmd);
                Close();Press(Key.E);
            });
            Step("open conference registry",()=>Tap("谈判"));
            Step("select an offer",()=>{Check(_tab==5);Tap("索非亚的借道条件");});
            Step("read the terms",()=>{Check(_noteKey=="sofia");Tap("定位 索非亚");});
            Step("prepare a note",()=>{Check(_area==985);Tap("拟发照会");});
            Step("return to the file",()=>{Check(S.Notes.Count==0);Tap("取消");});
            Step("read again",()=>{Check(S.Notes.Count==0);Tap("拟发照会");});
            Step("send the diplomatic note",()=>Tap("确认发出   −26"));
            Step("change to the addressee",()=>
            {
                Check(S.Notes.Single(n=>n.Key=="sofia").State==NoteStatus.Sent);
                Check(!Game.Friendly(Side,985));Check(Send("tag BUL",false).Ok);
                Check(Send("step 1",false).Ok);
            });
            Step("read the cabinet decision",()=>
            {
                Check(S.Choices.Any(q=>q.Brief=="sofia"));Close();Press(Key.E);
            });
            Step("open Sofia file",()=>Tap("谈判"));
            Step("answer through the registry",()=>Tap("答复照会"));
            Step("inspect the proposed location",()=>{Check(_modal=="decision" && CurrentQuestion()?.Brief=="sofia");Tap("查看地图");});
            Step("the map does not answer a diplomatic note",()=>
            {
                Check(_modal=="" && _area==985 && _paused && !Game.Signed("sofia") && S.Choices.Any(q=>q.Brief=="sofia"));
                Tap("内阁待议");
            });
            Step("approve transit",()=>{Check(_modal=="decision" && CurrentQuestion()?.Brief=="sofia");Press(Key.A);});
            Step("check independent command",()=>
            {
                Check(Game.Signed("sofia") && Game.LaunchRight(Game.C("GER"),Side,Game.C("GRE")) && !Side.AtWar);
                Close();Panel("diplomacy");_tab=5;
            });
            Step("open the archive",()=>Tap("已归档"));
            Step("verify the signed record",()=>{Check(_negotiations.Any(v=>v.Terms.Key=="sofia" &&
                v.Note?.State==NoteStatus.Signed));Game.Validate();});
            return;
        }
        if(part=="directory")
        {
            _testSteps=new(_testSteps.Take(3));
            Step("all opening flags",()=>
            {
                Check(_colours!=null && _stamps.Count==Nations.Count && _stamps.Keys.All(Nations.ContainsKey));
                Tap("全部政权");
            });
            Step("open full directory",()=>
            {
                Check(_modal=="countries" && DirectoryEntries().Length==86 && DirectoryEntries()[_navigated].Tag==_pickedTag);
                Tap("东亚");
            });
            Step("filter for regional divisions",()=>
            {
                Check(DirectoryEntries().Length==16);Tap("川军");
            });
            Step("focus regional command",()=>
            {
                Check(_modal=="" && _pickedTag=="SIC" && _countryPage>0);Press(Key.F);
            });
            Step("find by abbreviation",()=>
            {
                _input.Text="lux";LineEdited("lux");Press(Key.Enter);Check(_pickedTag=="LUX");
            });
            Step("find by capital",()=>
            {
                Press(Key.F);_input.Text="南京";Press(Key.Enter);Check(_pickedTag=="CHI");
            });
            Step("cancel directory without selecting",()=>
            {
                Press(Key.F);Press(Key.Down);Press(Key.Escape);Check(_pickedTag=="CHI");Tap("开始战役");
            });
            Step("switch to diplomacy",()=>{Close();Press(Key.E);});
            Step("same key from diplomacy",()=>{Check(_panel=="diplomacy");Press(Key.F);});
            Step("inspect another command",()=>
            {
                Check(_modal=="countries");_input.Text="shx";Press(Key.Enter);
                Check(Selected.Tag=="SHX" && Side.Tag=="CHI");
            });
            Step("validate section",()=>{Check(_modal=="" && ForeignOpen);Game.Validate();});
            return;
        }
        if(part=="home")
        {
            _testSteps=new(_testSteps.Take(4));
            Step("open national administration",()=>{Close();Press(Key.Q);});
            Step("inspect scheduled matters",()=>{Check(_panel=="nation");Tap("内阁");});
            Step("ask for a staff exercise",()=>{Check(_tab==3);Tap("参谋部提请合练");});
            Step("defer without deciding",()=>{Check(_modal=="decision");Press(Key.Escape);});
            Step("change reserve after proposal",()=>{Check(S.Choices.Count==1);Check(Send("fuel -100000",false).Ok);});
            Step("reopen from the alert bar",()=>Tap("内阁待议"));
            Step("blocked keyboard order",()=>
            {
                Check(_modal=="decision" && _hits.Any(h=>h.Label.Contains("天合练") && h.Left==null));
                Press(Key.A);Check(_modal=="decision" && S.Choices.Count==1);
            });
            Step("keep ammunition in store",()=>Press(Key.B));
            Step("open the medical department",()=>
            {
                Check(S.Choices.Count==0 && _modal=="" && Side.Home.Minutes.Last().Answer=="b");
                Tap("后方与战伤报告");
            });
            Step("check the law shortcut",()=>{Check(_tab==5);Tap("查看兵役法令");});
            Step("check the hospital roster",()=>{Check(_tab==2);Tap("战时");});
            Step("follow war report to hospital",()=>Tap("战伤后送"));
            Step("return from ward",()=>{Check(_tab==5);Tap("返回战时报告");});
            Step("validate section",()=>{Check(_tab==4);Game.Validate();});
            return;
        }
        (string start,string stop)=part switch
        {
            "orders"=>("country titles","view"),
            "keys"=>("classic offices","open a two-axis battle"),
            "industry"=>("protect aircraft share","add line"),
            "battle"=>("open a two-axis battle","restore original world"),
            "coalition"=>("coalition setup",""),
            _=>throw new ArgumentException("Unknown smoke section "+part)
        };
        var all=_testSteps.ToArray();
        int begin=Array.FindIndex(all,x=>x.Name==start);
        int end=stop==""?all.Length:Array.FindIndex(all,x=>x.Name==stop);
        if(begin<4 || end<=begin)throw new InvalidOperationException("Smoke section lost its boundaries");
        _testSteps=new(all.Take(4));
        if(part=="industry")Step("open production",()=>{Close();Tap("生产");});
        foreach(var button in all[begin..end])_testSteps.Enqueue(button);
        if(part=="orders")
        {
            Step("select every formation from the map",()=>
            {
                Press(Key.A,ctrl:true);
                Check(_team.Count==Side.Armies.Count && Chosen.Sum(u=>u.Divisions)==37);
            });
            Step("filter armored and motor formations",()=>
            {
                Tap("机动 12");
                Check(Chosen.All(FastFormation) && Chosen.Sum(u=>u.Divisions)==12 && _rosterPool.Length==Side.Armies.Count);
            });
            Step("only selected formations receive a stance",()=>
            {
                var old=Side.Armies.Where(u=>!FastFormation(u)).Select(u=>u.Stance).ToArray();
                Tap("突进");
                Check(Chosen.All(u=>u.Stance=="rapid") && Side.Armies.Where(u=>!FastFormation(u)).Select(u=>u.Stance).SequenceEqual(old));
                Tap("全部 37");Check(_team.Count==Side.Armies.Count);
            });
            Step("pick a single formation without losing its roster",()=>
            {
                Tap(Side.Armies[0].Name);
                Check(_army==Side.Armies[0].Id && _team.Count==1 && _rosterPool.Length==Side.Armies.Count);
            });
            Step("deploy a column on the frontier",()=>
            {
                Close();
                Game.S.GlobalAI=false;
                Check(Game.Declare(Side,Game.C("POL"),true).Ok);
                Check(Game.MoveNow(Side,Side.Armies[0],2115).Ok);
                SelectForces([Side.Armies[0].Id]);
                _map.Focus(Find("华沙"),3.2f,new(897,380));
            });
            Step("right-click into depth",()=>
            {
                int city=Find("华沙");
                var path=Game.CommandRoute(Side,Unit!.At,city);
                Check(path.Count>=3 && path[^1]==city);
                Click(FieldPoint(city),MouseButton.Right);
                Check(Unit.Order=="attack" && Unit.Route.SequenceEqual(path) && Unit.Objective!=city && _team.Count==1);
                Press(Key.H);Check(Unit.Order=="hold" && Unit.Route.Count==0);
            });
        }
        Step("validate section",()=>Game.Validate());
    }
}

