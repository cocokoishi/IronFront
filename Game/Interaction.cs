using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;
public partial class IronFront
{
    private void CenterOn(int id){_followVessel=false;_flight=null;_map.Focus(id,Math.Max(_map.Zoom,1.72f),new Vector2(WideDesk?1064:_panel!=""?889:706,454));}
    private void SetMode(int mode)
    {
        _map.Mode=Math.Clamp(mode,0,WarTable.Modes.Length-1);
        if(_panel=="waters" && _map.Mode!=WarTable.NavalMode || _panel=="supply" && _map.Mode!=3)Panel("");
        _map.Recolor(Game);RequestRedraw();
    }
    private void TogglePause()
    {
        if(!_paused)InterruptPlayback();
        _paused=!_paused;
        Sound("tick");RequestRedraw();
    }
    private void Speed(int slot)
    {
        if(slot!=_clockSpeed)InterruptPlayback();
        _clockSpeed=Math.Clamp(slot,0,4);
        _paused=false;RequestRedraw();
    }
    // Freeze the current reading list so removing a bookmark does not move
    // the reader to an unrelated item in the middle of a search.
    private int[] _editions=[];
    private bool _bulletinSet;
    private void ShowBulletins()
    {
        var notices=S.News.AsEnumerable().Reverse().TakeWhile(n=>n.Id>_seen)
            .Where(n=>ClockPolicy.Bulletin(n,S.Player))
            .OrderByDescending(n=>n.Severity).ThenBy(n=>n.Id).Select(n=>n.Id).ToArray();
        if(notices.Length==0)return;
        if(notices.Length==1)OpenArticle(notices[0]);
        else
        {
            // A single modal for e.g. a declaration and its wider response.
            // Esc returns to the map even with more dispatches in the set.
            _editions=notices;_article=notices[0];_bulletinSet=true;Modal("article");
        }
        Sound("wire");
    }
    private void ReadBulletin()
    {
        if(_bulletinSet && _article!=_editions[^1])TurnEdition(1);
        else Close();
    }
    private void OpenArticle(int id,bool filtered=false)
    {
        _bulletinSet=false;
        _editions=filtered?Game.Archive(_archiveQuery,_tab,Side.Tag).Select(n=>n.Id).Reverse().ToArray():
            S.News.Select(n=>n.Id).ToArray();
        if(!_editions.Contains(id))_editions=[id];
        _article=id;Modal("article");
    }
    private void TurnEdition(int delta)
    {
        int i=Array.IndexOf(_editions,_article)+delta;
        if(i<0 || i>=_editions.Length)return;
        _article=_editions[i];
        Sound("wire");RequestRedraw();
    }
    private void SelectArmy(int id,bool focus=false)
    {
        if(Player==null){Notify("观察模式下请先接管政权");return;}
        if(_extend && _team.Contains(id)){SelectForces(_team.Where(army=>army!=id));return;}
        SelectForces([id],focus && !_extend,_extend);
    }
    private void Select(int i)
    {
        if(DrawsFront && _order is not ("guard" or "border") && Unit!=null){LinePoint(i);return;}
        if(i==0)
        {
            if(_screen==Screen.Campaign && (_order=="navy" || _order=="" && _map.Mode==WarTable.NavalMode))
            {
                InspectSea(_map.SeaAt(_pointer));return;
            }
            if(_order!=""){_order="";RequestRedraw();}
            else if(_screen==Screen.Campaign)Panel("");
            return;
        }
        string country=Game.R(i).Control;
        if(_screen==Screen.Setup){Pick(country);return;}
        if(_panel=="supply" && _order=="")
        {
            if(Game.Friendly(Side,i))
            {
                if(_tab==2)OpenTransport(i);
                else OpenSupplies(i);
            }
            else Notify("这里没有本国的通行权。请选己方或盟军地块。",true);
            return;
        }
        _area=i;
        if(_order!="")
        {
            var pending=_order;
            if(pending=="border" && Unit!=null){AssignFront(i);return;}
            if(pending=="guard" && Unit!=null){AssignDistrict(i);return;}
            if(pending is "wingbase" or "airgoal" or "rebasewing"){AviationPoint(i);return;}
            if(pending=="relief"){ReliefTarget(i);return;}
            if(pending=="rallypoint")
            {
                if(country!=Side.Tag){Notify("请选择本国控制的陆地",true);return;}
                _depotTile=i;_order="";_map.Selected=i;_map.Dirty=true;RequestRedraw();return;
            }
            if(pending=="build")RunFor($"build {_build} {i}");
            else if(pending=="air")RunFor($"air {Side.AirMission} {i}");
            else if(pending=="navy")RunFor($"navy {Side.SeaMission} {i}");
            else if(pending=="priority")RunFor("priority "+i);
            else if(Unit!=null){GroupOrder(pending,i);return;}
            _order="";_map.Selected=i;_map.Dirty=true;
            RequestRedraw();return;
        }
        if(_panel=="army" && _team.Count>0 && Side.Hostile(country)){InspectTarget(i);return;}
        if(country!=Side.Tag)_foreign=country;
        if(_panel=="diplomacy" && country!=Side.Tag){_tab=_page=0;RequestRedraw();return;}
        if(_panel=="build" && country==Side.Tag){_map.Selected=i;_map.Dirty=true;RequestRedraw();return;}
        Panel("area");
    }
    private void Alternate(int i)
    {
        if(_screen==Screen.Setup)return;
        if(i<=0){if(_panel is "army" or "forecast" && Unit!=null)Notify("请指定陆地或港口，原命令已保留",true);else Panel("");return;}
        if(_panel is "army" or "forecast" && Unit!=null)
        {
            if(_instantMove)
            {
                if(Player==null || !Game.Friendly(Player,i)){Notify("瞬移要求友方地块",true);return;}
                foreach(var a in Chosen)RunFor($"tp {a.Id} {i}");
            }
            else if(_extend)SendFieldOrder($"waypoint {Ids} {i}","waypoint",i);
            else if(_singleClick && Side.Hostile(Game.R(i).Control))GroupOrder("support",i);
            else GroupOrder(_order is "attack" or "support" or "land"?_order:"move",i);
            if(_panel=="forecast")Panel("army");
            return;
        }
        _area=i;_foreign=Game.R(i).Control;
        if(_foreign!=Side.Tag)Panel("diplomacy");else Select(i);
    }
    private void Order(string command)
    {
        if(command=="plan" && ActivePlan() is {Offensive:true,Finished:<0} &&
            Chosen.Any(u=>Game.Encounter(u.Id)!=null))command="phase";
        if(command!="phase" && !(command=="border" && SelectedAdvance()!=null) && Unit!=null && _panel=="army" && Chosen.Any(u=>!CanRetask(u)))
        {
            var free=Chosen.Where(CanRetask).ToArray();
            if(free.Length==0){Notify("所选部队还在海运或撤退整编",true);return;}
            if(command is not ("move" or "attack" or "support"))
            {
                int held=_team.Count-free.Length;
                SelectForces(free.Select(a=>a.Id));
                Notify($"保留 {held} 军原令，选中可调动的 {free.Length} 军");
            }
        }
        bool clear=_order==command;
        ClearArmyTool();
        if(!clear)_order=command;
        RequestRedraw();
    }

    public override void _Input(InputEvent ev)
    {
        if(_closing || _screen==Screen.Preparing)return;
        if(ev is InputEventKey {Pressed:true} key)
        {
            if(key.Keycode==Key.Escape && !key.Echo)
            {
                if(_modal=="console" && _library)OpenLibrary();else Back();
                GetViewport().SetInputAsHandled();return;
            }
            if(_modal=="" && _screen==Screen.Campaign && ConsoleToggle(key))
            {
                if(!key.Echo)Modal("console");
                GetViewport().SetInputAsHandled();return;
            }
            if(_modal=="countries")
            {
                int shift=key.Keycode switch
                {
                    Key.Up=>-8,Key.Down=>8,Key.Left when _input.Text==""=>-1,
                    Key.Right when _input.Text==""=>1,Key.Enter or Key.KpEnter=>0,_=>-999
                };
                if(shift!=-999)
                {
                    if(shift!=0 || !key.Echo)BrowseCountry(shift);
                    GetViewport().SetInputAsHandled();
                }
                return;
            }
            if(_modal is "console" or "search" or "archive")
            {
                if(_modal=="console" && ConsoleKey(key))GetViewport().SetInputAsHandled();
                return;
            }
            if(key.Echo && key.Keycode is not (Key.Q or Key.E))return;
            if(_modal!="")
            {
                if(_modal=="decision" && key.Keycode is Key.A or Key.B && !key.CtrlPressed && !key.AltPressed && !key.MetaPressed)
                {
                    AnswerQuestion(key.Keycode==Key.A?"a":"b");GetViewport().SetInputAsHandled();return;
                }
                if(_modal=="programs")TreeKey(key.Keycode);
                if(_modal=="war" && key.Keycode is Key.Left or Key.Right)ChangeTheatre(key.Keycode==Key.Left?-1:1);
                if(key.Keycode is Key.Space or Key.Enter && _modal=="article")ReadBulletin();
                if(key.Keycode is Key.Left or Key.Right && _modal=="article")TurnEdition(key.Keycode==Key.Left?-1:1);
                return;
            }
            if(key.CtrlPressed && key.Keycode==Key.F && _screen==Screen.Campaign)
            {
                if(_panel!="wire")Panel("wire");
                Modal("archive");GetViewport().SetInputAsHandled();return;
            }
            if(key.Keycode==Key.F && (_screen==Screen.Setup || ForeignOpen))
            {
                Modal("countries");GetViewport().SetInputAsHandled();return;
            }
            if(_screen==Screen.Campaign && key.Keycode==Key.F11)
            {
                ToggleFieldView();GetViewport().SetInputAsHandled();return;
            }
            if(_fieldView && _screen==Screen.Campaign)
            {
                if(key.Keycode is Key.Shift or Key.Ctrl or Key.Alt or Key.Left or Key.Right or Key.Up or Key.Down)return;
                bool camera=(key.AltPressed || !CabinetKeys) && key.Keycode is Key.Z or Key.C or Key.Q or Key.E or Key.R;
                bool time=!key.AltPressed && key.Keycode is Key.Space or Key.Period or Key.Minus or Key.KpSubtract
                    or Key.Plus or Key.Equal or Key.KpAdd;
                if(key.CtrlPressed || !camera && !time && key.Keycode is not (Key.G or Key.Home))
                {
                    // First return to the command view. Never pass this press
                    // to an invisible selection, even if it was a hotkey.
                    ToggleFieldView();GetViewport().SetInputAsHandled();return;
                }
            }
            if(key.CtrlPressed && key.Keycode==Key.A && _screen==Screen.Campaign && Player!=null && !_atlasOnly)
            {
                SelectForces(Side.Armies.Select(u=>u.Id));
                GetViewport().SetInputAsHandled();return;
            }
            if(HandleCampaignKey(key))
            {
                RequestRedraw();GetViewport().SetInputAsHandled();return;
            }
            if(key.Keycode is Key.F1 or Key.F12){Modal("help");return;}
            if(!HasMap)
            {
                if(key.Keycode==Key.Enter)Setup();
                return;
            }
            switch(key.Keycode)
            {
                case Key.Q:case Key.E:Orbit(0,key.Keycode==Key.Q?-5:5);break;
                case Key.G:ToggleGround();break;
                case Key.Home:CenterOn(Side.Capital);break;
                case Key.R:ResetSurvey();break;
                case Key.F:Modal("search");break;
            }
            if(_screen==Screen.Setup)
            {
                if(key.Keycode==Key.Enter)Prepare(_pickedTag,Eras[_era]);
                return;
            }
            if(TeamKey(key)){GetViewport().SetInputAsHandled();return;}
            if(key.CtrlPressed && key.Keycode==Key.S){SaveSlot("quick");return;}
            switch(key.Keycode)
            {
                case Key.Space:TogglePause();break;
                case Key.Period:_paused=true;_ticks=0;if(key.ShiftPressed)SingleHour();else Jump(1);break;
                case Key.Key1:case Key.Key2:case Key.Key3:case Key.Key4:case Key.Key5:Speed((int)key.Keycode-(int)Key.Key1);break;
                case Key.Minus:case Key.KpSubtract:Speed(_clockSpeed-1);break;
                case Key.Plus:case Key.Equal:case Key.KpAdd:Speed(_clockSpeed+1);break;
                case Key.Comma:SetMode((_map.Mode+WarTable.Modes.Length-1)%WarTable.Modes.Length);break;
                case Key.Tab:SetMode((_map.Mode+1)%WarTable.Modes.Length);break;
                case Key.F2:TogglePanel("nation");break;
                case Key.F3:ToggleDesk("industry");break;
                case Key.F4:TogglePanel("research");break;
                case Key.F5:SaveSlot("quick");break;
                case Key.F6:TogglePanel("military");break;
                case Key.F7:TogglePanel("diplomacy");break;
                case Key.F8:TogglePanel("wire");break;
                case Key.F9:LoadSlot("quick");break;
                case Key.F10:ToggleAtlas();break;
                case Key.L:_englishMap=!_englishMap;SettingsChanged();break;
                case Key.Slash:Modal("console");GetViewport().SetInputAsHandled();return;
                case Key.H:if(Unit!=null)GroupOrder("hold");break;
                case Key.K:if(_panel=="battle")LeaveContact();else BattleView();break;
                case Key.Y:CyclePieces();break;
                case Key.M:_showMini=!_showMini;break;
                case Key.U:OpenWarBriefing();break;
                case Key.O:if(_panel=="pockets")Panel("");else InspectPocket();break;
                case Key.J:
                    if(key.ShiftPressed && ArmyTools)CreateArmy();
                    else if(_panel=="command")Panel("");
                    else OpenStaff();
                    break;
                case Key.T:ToggleDesk("industry",1);break;
                case Key.V:TogglePanel("fleet");break;
                case Key.X:if(Unit!=null)Order("line");break;
                case Key.P:if(Unit!=null)Order("plan");break;
                case Key.I:if(Unit!=null)Order("thrust");break;
                case Key.Enter:case Key.KpEnter:
                    if(Unit!=null && _panel=="army")
                    {
                        if(key.CtrlPressed)Rejoin();
                        else PlanAction(key.ShiftPressed?"dawn":"toggle");
                    }
                    break;
                case Key.Backspace:if(Unit!=null && _panel=="army")UndoStage();break;
                case Key.Delete:if(Unit!=null && _panel=="army")PlanAction("erase");break;
                case Key.B:TogglePanel("build");break;
                case Key.N:if(S.News.Count>0)OpenArticle(S.News.Last().Id);break;
            }
            RequestRedraw();
        }
        if(ev is InputEventMouseMotion move)
        {
            _pointer=move.Position;
            if(_selecting || _drawingLine || _stageMove!=null){MapChanged();return;}
            if(_moving && HasMap && _modal=="")
            {
                if(move.Position.DistanceTo(_dragAt)>4){_moved=true;if(!_orbit)_followVessel=false;}
                if(_moved)
                {
                    if(_orbit)Orbit(-move.Relative.X*.25f,move.Relative.Y*.21f);
                    else _map.Drag(move.Position-move.Relative,move.Position);
                }
                return;
            }
            if(_order!="" && Unit!=null)MapChanged();
            int hovered=HitAt(_pointer);
            bool changed=_hoverIndex!=hovered;
            bool overUi=Buffered && (_hoverIndex>=_mapHits.Count || hovered>=_mapHits.Count);
            _hoverIndex=hovered;
            bool map=HasMap && hovered<0 && _modal=="";
            int picked=map?_map.Pick(_pointer):0;
            if(map && picked==0 && _map.Mode==WarTable.NavalMode)picked=-1-_map.SeaAt(_pointer).Id;
            if(_lastPicked!=picked || changed || _overMap!=map)
            {
                _lastPicked=picked;_overMap=map;_hoverSince=_now;
                if(Buffered && !overUi && _modal=="")MapChanged();else RequestInterface();
                Input.SetDefaultCursorShape(hovered>=0 && _hits[hovered].Left!=null?
                    Input.CursorShape.PointingHand:_order!="" && map?Input.CursorShape.Cross:Input.CursorShape.Arrow);
            }
            return;
        }
        if(ev is not InputEventMouseButton m)return;
        _pointer=m.Position;
        _extend=m.ShiftPressed;_singleClick=m.CtrlPressed;
        if(m.Pressed)_doubleClick=m.DoubleClick;
        // A hidden unit panel must not be able to issue orders. The same
        // camera still pans, orbits and zooms over the entire screen.
        if(_fieldView && _screen==Screen.Campaign && _modal=="")
        {
            if(!m.Pressed)
            {
                if(m.ButtonIndex is MouseButton.Left or MouseButton.Middle)_moving=false;
            }
            else if(m.ButtonIndex is MouseButton.Left or MouseButton.Middle)
            {
                _moving=true;_moved=false;_dragAt=m.Position;_flight=null;
                _orbit=m.ShiftPressed && m.ButtonIndex==MouseButton.Middle;
            }
            else if(m.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
                Dolly(_pointer,m.ButtonIndex==MouseButton.WheelUp?1.195f:1/1.195f);
            else if(m.ButtonIndex==MouseButton.Right)ToggleFieldView();
            GetViewport().SetInputAsHandled();return;
        }
        if(_stageMove!=null && StageMouse(m))return;
        if(!m.Pressed && ReleaseFront(m))return;
        if(!m.Pressed && m.ButtonIndex==MouseButton.Left && _selecting){SelectBox();return;}
        if(!m.Pressed)
        {
            if(m.ButtonIndex is MouseButton.Middle or MouseButton.Left && _moving)
            {
                _moving=false;
                if(!_moved && m.ButtonIndex==MouseButton.Left && HasMap && _modal=="")
                {
                    MapPulse(_pointer);Select(_map.Pick(_pointer)); Sound("tick");
                }
                else if(_moved)
                {
                    _lastPicked=_map.Pick(_pointer);_hoverSince=_now;MapChanged();
                }
            }
            return;
        }
        int index=HitAt(_pointer);
        if(m.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp)
        {
            bool up=m.ButtonIndex==MouseButton.WheelUp;
            if(_modal=="" && _showSupport && LinePanel.HasPoint(m.Position))
            {
                _supportPage=Math.Max(0,_supportPage+(up?-1:1));
                if(_supportTab==2)_supportChoice=4*_supportPage;
                RequestInterface();GetViewport().SetInputAsHandled();return;
            }
            if(_modal=="" && _showLine && LinePanel.HasPoint(m.Position))
            {
                _linePage=Math.Max(0,_linePage+(up?-1:1));RequestInterface();GetViewport().SetInputAsHandled();return;
            }
            if(_modal=="" && FactoryOpen && _tab==0 && m.Position.Y>104 && m.Position.X<824)
            {
                ShiftProduction(m.Position,up?1:-1);RequestRedraw();GetViewport().SetInputAsHandled();return;
            }
            if(_modal=="console")
            {
                if(_library && m.Position.X>=645 && m.Position.X<1036)_indexTop+=up?-3:3;
                else _scrollback+=up?3:-3;
                RequestInterface();GetViewport().SetInputAsHandled();return;
            }
            if(_modal!="")
            {
                _modalPage=Math.Max(0,_modalPage+(up?-1:1));RequestRedraw();
            }
            else if(_screen==Screen.Campaign && _panel!="" && m.Position.X<(ArmyOpen || ForeignOpen || NationOpen?821:_panel=="build"?693:_panel is "battle" or "forecast"?551:462) && m.Position.Y>81)
            {
                _page=Math.Max(0,_page+(up?-1:1));RequestRedraw();
            }
            else if(_screen==Screen.Setup && m.Position.X<376)
            {
                _countryPage=Math.Max(0,_countryPage+(up?-1:1));RequestRedraw();
            }
            else if(HasMap)Dolly(_pointer,up?1.195f:1/1.195f);
            return;
        }
        var marker=index>=0?_hits[index]:null;
        bool chart=marker==null || marker.Tile>0;
        if(chart && HasMap && _modal=="" && _screen==Screen.Campaign)
        {
            if(m.ButtonIndex==MouseButton.Middle || m.ButtonIndex==MouseButton.Left && m.AltPressed)
            {
                _moving=true;_moved=false;_dragAt=m.Position;_flight=null;
                _orbit=m.ShiftPressed && m.ButtonIndex==MouseButton.Middle;
                return;
            }
            if(ArmyTools && _order=="" && !_singleClick && m.ButtonIndex==MouseButton.Left && marker?.Stage is {} grip)
            {
                _stageMove=grip;_strokeOrigin=m.Position;_flight=null;
                MapChanged();return;
            }
            if(ArmyTools && ArmyMapTool(m,marker?.Tile??_map.Pick(m.Position)))return;
            if(m.ButtonIndex==MouseButton.Left && Player!=null && !_atlasOnly)
            {
                if(_order=="")
                {
                    _selecting=true;_box=m.Position;_pressedMapHit=marker;_hoverSince=_now;_flight=null;
                    MapChanged();return;
                }
            }
        }
        if(index>=0)
        {
            var hit=_hits[index];
            var click=m.ButtonIndex==MouseButton.Left?hit.Left:m.ButtonIndex==MouseButton.Right?hit.Right:null;
            if(click!=null){Sound("click");click();_hoverSince=0;RequestRedraw();}
            else if(m.ButtonIndex==MouseButton.Right && _modal!="" && _modal!="decision")Back();
            return;
        }
        if(_modal!="" || !HasMap)return;
        if(m.ButtonIndex==MouseButton.Right){MapPulse(m.Position);Alternate(_map.Pick(m.Position));return;}
        if(m.ButtonIndex is MouseButton.Left or MouseButton.Middle)
        {
            _moving=true;_moved=false;_dragAt=m.Position;_flight=null;
            _orbit=m.ShiftPressed && m.ButtonIndex==MouseButton.Middle;
        }
    }
    private int _lastPicked;
    private void Tooltip()
    {
        string text="";
        if(_hoverIndex>=0 && _hoverIndex<_hits.Count)text=_hits[_hoverIndex].Hint;
        else if(HasMap && _modal=="" && _lastPicked>0 && _overMap)
        {
            var p=Map[_lastPicked];var r=Game.R(p.Id);
            var report=Game.ReportedGround(p.Id);
            string publicRoute=(report.MainRail?"    铁路干线":"")+(p.Port?"    港口":"");
            string road=report.Shared?$"    铁路 {r.Rail}    防御 {r.Fort}":publicRoute;
            text=$"{p.DistrictName}   /   {p.Name}   ·   {Name(r.Control)}   #{p.Id}\n{p.Terrain} · {Game.Weather(p.Id)}{road}    胜利点 {p.Value}    {Game.LocalWatch(p.Id)}";
            if(Rivers.At(p.Id) is {Count:>0} streams)
                text+="\n河流   "+string.Join("、",streams.Take(3).Select(v=>v.Name));
            if(_army>0 && Unit is {} column && Map[column.At].Adjacent.Contains(p.Id))
            {
                if(Rivers.Crossing(column.At,p.Id) is {} bridge)
                    text+=$"\n从{AtName(column.At)}渡{bridge.Name}   行程 +{bridge.RoadFactor-1:P0}";
                else if(p.River)text+="\n从"+AtName(column.At)+"进入，无需渡河";
            }
            if(!report.Shared)
            {
                if(report.Sighting is {} photo)
                    text+=$"\n航报 {Format(photo.Day)}    铁路 {photo.Rail}    要塞 {photo.Fort}";
                else text+="\n军事设施未核实";
            }
            if(S.DebugMap)text+=$"\n地块 {p.Id}  区域 {p.District}  据点 {p.Hub}  坐标 {p.X},{p.Y}\n核心 {string.Join(" ",Game.Cores(p.Id))}   归属 {r.Owner}   控制 {r.Control}";
            if(TrunkLines.At(p.Id) is {Length:>0} railway && (_map.Mode==3 || S.DebugMap))text+="\n铁路   "+railway;
            if(Simulation.FortLine(p.Id) is {Length:>0} belt)text+="\n"+belt+(report.Shared?"":"   战前设防区");
            if(report.Shared && r.Entrenchment>.05)text+=$"\n野战工事 {r.Entrenchment:P0}";
            if(_map.Mode==7)
            {
                text+=report.Shared?"\n日产   "+Game.Accessible(p.Id).Summary:"\n已知资源   "+Deposits[p.Id].Summary;
                if(Junctions[p.Id].Length>0 && Junctions[p.Id].All(line=>Game.ReportedThroughput(line).HasValue))
                    text+="\n转运   "+Game.Passing(p.Id).Summary;
                foreach(var line in Junctions[p.Id].Concat(Departures[p.Id]).Take(3))
                    text+="\n"+line.Name+"   "+(Game.ReportedThroughput(line)?.ToString("P0")??"运量未核实");
            }
            if(r.Owner!=r.Control)text+="\n法理归属 "+Name(r.Owner);
            if(_order!="")text+="\n左键确认指令";
        }
        else if(HasMap && _modal=="" && _lastPicked<0 && _overMap && _map.Mode==WarTable.NavalMode)
        {
            var sea=Oceans.Waters[-_lastPicked-1];
            text=OceanTip(sea);
        }
        if(text=="")return;
        var lines=text.Split('\n');
        float w=Math.Clamp(lines.Max(s=>Measure(_zh,15,s))+30,100,445),h=lines.Length*23+22;
        float x=Mathf.Clamp(_pointer.X+18,6,1594-w),y=_pointer.Y+24;
        if(y+h>894)y=_pointer.Y-h-12;
        Plate(x,y,w,h);
        for(int i=0;i<lines.Length;i++)LabelAt(x+14,y+10+i*23,lines[i],15,i==0?Gold:White,w-26);
    }
}

