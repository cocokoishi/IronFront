using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
using System.Diagnostics;
using System.Globalization;

namespace IronFront.Game;

public partial class IronFront : Control
{
    private enum Screen { Title, Setup, Campaign, Preparing }
    private Screen _screen=Screen.Title;
    private string _modal="",_panel="",_foreign="POL",_pickedTag="GER",_order="",_category="",_build="arms",_recruit="infantry";
    private string _archiveQuery="";
    private bool _classicKeys=true;
    private string _goods="oil",_source="ROM",_slot="",_notice="",_returnTo="";
    private int _frame,_seed=1936,_era,_area,_army,_article,_issue,_tab,_page,_offset,_countryPage,_modalPage,_clockSpeed=2;
    private int _seen,_noticeColor,_quality=1,_regionRevision=-1,_renderDay=-1,_pausedDay=-1,_yearIndex;
    private int[] _mix=[40,20,20,20];
    private bool _paused=true,_moving,_moved,_overMap,_bench,_showNames=true,_showTroops=true;
    private bool _music=true,_sfx=true,_autoSave=true,_stopMajor=true,_stopAttack,_toastShown,_resume;
    private double _ticks,_now,_notifyEnd,_hoverSince,_lastRefresh,_lastWeather;
    private Vector2 _dragAt;
    private string[] _args=[];
    private readonly Stopwatch _timer=new();
    private Task<Simulation>? _creating;
    private int _progress,_goal;
    private int _loadStep;
    private Screen _previous;
    private WarTable _map=null!;
    private Miniatures _models=null!;
    private FieldStage _field=null!;
    private Desk _desk=null!;
    private Desk? _suspended;
    private string _priorTag="";
    private bool _closing,_appliedArgs;
    private LineEdit _input=null!;
    private readonly List<string> _history=[];
    private int _past;
    // In-game hours per real second. The fifth setting is constrained by
    // simulation throughput. Fractional hours are solely visual interpolation.
    private static readonly int[] Rates=[1,6,24,120,1152];
    private double DayFraction=>(S.Hour+(_paused || _modal!=""?0:Math.Min(.999,_ticks)))/24;
    private double DisplayDay=>S.Day+DayFraction;
    private static readonly string[] Eras=["1936-01-01","1939-08-01","1941-06-01","1943-01-01"];
    private Simulation Game=>_desk.Game;
    private GameState S=>Game.S;
    private Country? Player=>Game.Player;
    private Country Side=>Player??Game.C(_pickedTag);
    private Country Selected=>Game.C(_foreign);
    private Army? Unit=>Side.Armies.Find(u=>u.Id==_army);
    private bool HasMap=>_screen==Screen.Campaign || _screen==Screen.Setup;
    private string Opt(string key,string fallback="")
    {
        int i=Array.IndexOf(_args,"--"+key);
        return i>=0 && i+1<_args.Length?_args[i+1]:fallback;
    }
    private bool Has(string key)=>_args.Contains("--"+key);
    private static string K(double n)=>n>=1e6?$"{n/1e6:0.00}M":n>=10000?$"{n/1000:0.0}k":$"{n:N0}";
    private static string DateCn(int day)=>Format(day).Replace("-"," / ");

    public override void _Ready()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Engine.MaxFps=60;
        GetTree().AutoAcceptQuit=false;
        _args=OS.GetCmdlineUserArgs();
        _bench=Has("bench");_synchronous=Has("synchronous");
        OS.LowProcessorUsageMode=!_bench && !Has("capture");
        OS.LowProcessorUsageModeSleepUsec=8000;
        _seed=int.Parse(Opt("seed","1936"));
        _quality=Math.Clamp(int.Parse(Opt("quality","1")),0,2);
        // Overlap the one-time construction of typed publication plans
        // with asset loading, before the player first unpauses a campaign.
        var playbackPlans=_synchronous?Task.CompletedTask:Task.Run(CampaignRunner.Prepare);
        LoadArt();
        CreateCanvas();
        CompileStandards();
        _desk=new Desk(new Simulation(_seed));
        playbackPlans.GetAwaiter().GetResult();
        LoadPrefs();
        SoundStart();
        _input=new LineEdit {Name="CommandInput",Visible=false,MaxLength=320,ClearButtonEnabled=true};
        _input.AddThemeFontOverride("font",_zh);
        _input.AddThemeFontSizeOverride("font_size",18);
        _input.AddThemeColorOverride("font_color",White);
        _input.AddThemeColorOverride("caret_color",Gold);
        _input.TextSubmitted+=Submitted;
        _input.TextChanged+=LineEdited;
        AddChild(_input);
        _slot=_desk.Saves().FirstOrDefault()??"";
        _pickedTag=Opt("country","GER").ToUpperInvariant();
        if(!Capitals.ContainsKey(_pickedTag))_pickedTag="GER";
        if(Has("opening"))
        {
            try{LaunchOpening(Opt("opening").ToLowerInvariant(),Has("observe")?"":Has("country")?_pickedTag:null,!Has("manual"));}
            catch(ArgumentException error){GD.PrintErr(error.Message);Shutdown(2);return;}
        }
        else if(Has("exercise"))PracticeStart(Opt("exercise","assault"));
        else if(Has("load"))
        {
            _desk=new Desk(Simulation.Load(Opt("load")));
            StartGame(S.Player,true);
        }
        else if(Has("setup"))Setup();
        else if(Has("at") || Has("atlas") || Has("field-view") || Has("map") || Has("record") || Has("tactical") ||
            Has("country") || Has("observe") || Has("sea") || _bench)
        {
            if(Has("at"))Prepare(Has("observe")?"":_pickedTag,Opt("at"));
            else StartGame(Has("observe")?"":_pickedTag);
        }
        if(Has("overlay"))Modal(Opt("overlay"));
        if(Has("war") && HasMap)
        {
            var tags=Opt("war").ToUpperInvariant().Split(':');
            OpenWarBriefing(tags.Length==2?Game.Conflict(tags[0],tags[1]):null);
            if(Has("objectives") && _modal=="war")StaffView(S.Wars.First(w=>w.Id==_warNumber),_warDeskTag,true);
        }
        GD.Print($"IronFront · {Game.Active.Count()} polities · {Map.Length-1} regions · {RenderingServer.GetVideoAdapterName()}");
        RequestRedraw();
    }

    private void MakeTable()
    {
        if(_map!=null)return;
        _map=new WarTable(this);
        _field=new FieldStage(this,_map);
        _models=new Miniatures(_map);
        _map.SetQuality(_quality);
    }
    private void Setup()
    {
        MakeTable();Close();
        _previous=_screen;
        if(_resume){_suspended=_desk;_priorTag=_pickedTag;}
        _screen=Screen.Setup;
        _paused=true;
        _desk=new Desk(new Simulation(_seed));
        _pickedTag=Game.C(_pickedTag).Active?_pickedTag:"GER";
        _flight=null;_map.Mode=0;_map.Selected=-1;_map.Tilt=77;_map.Yaw=0;
        _map.Recolor(Game);Pick(_pickedTag);
        _countryPage=0;
    }
    private void Pick(string tag)
    {
        if(!Game.C(tag).Active)return;
        _pickedTag=tag;
        var c=Game.C(tag);
        float zoom=tag switch { "SOV" or "USA" or "CHI" or "BRA"=>.75f, "JAP" or "ENG" or "AST"=>.95f,_=>1.38f };
        _map.Focus(c.Capital,zoom,new Vector2(1010,440));
        _map.Selected=-1;
        RequestRedraw();
    }
    private void Prepare(string tag,string date)
    {
        int hours=HourIndex(date);
        if(hours<0 || hours/24>1000000)throw new ArgumentOutOfRangeException(nameof(date));
        if(hours==0){_desk=new Desk(new Simulation(_seed));StartGame(tag);return;}
        _previous=_screen;
        _screen=Screen.Preparing;_modal="";_goal=hours;
        _progress=0;_paused=true;
        string intended=tag;
        int seed=_seed;
        _creating=Task.Run(()=>
        {
            var sim=new Simulation(seed);
            while(sim.TotalHours<hours)
            {
                sim.AdvanceHours(Math.Min(14*24,hours-sim.TotalHours));
                System.Threading.Volatile.Write(ref _progress,sim.TotalHours);
            }
            if(intended!="" && sim.C(intended).Active)sim.Switch(intended);
            return sim;
        });
        RequestRedraw();
    }
    private void StartGame(string tag,bool fromSave=false)
    {
        InterruptPlayback();_lastAutomatic=-1;_retainedOrders.Clear();_reviewUntil=0;
        MakeTable();
        Close();_panel="";
        _screen=Screen.Campaign;
        _suspended=null;_archiveQuery="";
        _talkSet=0;_noteKey=_signing="";_talkStamp=default;
        _issue=0;_pausedDay=-1;_renderDay=-1;_lastPicked=0;_hoverSince=0;_overMap=false;
        _ticks=0;_moving=false;_moved=false;
        bool initial=!_appliedArgs;_appliedArgs=true;
        _paused=true;_ticks=0;
        if(tag!="" && Game.C(tag).Active)_pickedTag=tag;
        if(!fromSave)Game.Switch(tag!="" && Game.C(tag).Active?tag:"");
        if(!Side.Active && Player==null)_pickedTag=Game.Active.OrderByDescending(c=>c.Mills).First().Tag;
        _foreign=Game.Active.FirstOrDefault(c=>c.Tag!=Side.Tag && c.Def.GreatPower)?.Tag??Side.Tag;
        _returnAfterContact=[];
        _seatKey=default;_surveyKey=default;_councilStamp=default;_councilKey="";_selectedSeat=0;_beforeSupply=-1;_returnUnits=[];
        _unitFilter=-1;_showSupport=_showLine=false;_viewCorps=null;_depotTile=_rosterFilter=_rosterSort=0;
        _batches=1;_recruit="infantry";_deskView=null;
        _billLevel=_partyIndex=-1;_levy=true;_ledgerMeasure=0;
        _fileKey=default;_photo=null;_studyPath=false;_countrySet=0;
        _tripStamp=default;_beforeConvoys=0;_tripUnit=0;_trip=null;_course=null;
        _homeField=_sortieTarget=_wingNumber=_beforeAirMap=0;_mission="support";
        _reliefPartner="";_reliefTile=_reliefUnit=_reliefWar=0;_sendingAid=false;
        _team.Clear();_rosterPool=[];_savedTeams.Clear();_leader=1;_armyPage=0;_lineStart=0;_selecting=false;
        _area=Side.Capital;_army=0;_order="";_seen=S.NextNotice-1;_regionRevision=-1;
        _map.Selected=-1;
        _fieldView=false;_atlasOnly=initial && Has("atlas");
        _map.AtlasOnly=_models.Atlas=_atlasOnly;
        _map.Mode=Math.Clamp(int.Parse(Opt("mode","0")),0,WarTable.Modes.Length-1);
        _flight=null;_map.Yaw=float.Parse(Opt("yaw","0"));_map.Flat=Has("flat");
        int target=Has("focus")?Find(Opt("focus")):Side.Capital;
        if(target>0 && Has("focus"))_area=target;
        float z=Side.Tag is "SOV" or "CHI" or "USA" or "CAN" or "JAP"?1.05f:1.80f;
        z=float.Parse(Opt("zoom",Has("tactical") || Has("field-view")?"9.4":z.ToString(CultureInfo.InvariantCulture)));
        _map.Tilt=float.Parse(Opt("tilt",(_map.Flat?65:SurveyPitch(z)).ToString(CultureInfo.InvariantCulture)));
        _map.Focus(target==0?Side.Capital:target,z,new Vector2(745,430));
        _map.Recolor(Game);
        _models.Enabled=_showTroops;
        _briefExpanded=false;
        if(S.Exercise!=null)PracticeMap(S.Exercise);
        else
        {
            _former=null;
            if(EntryVisible && S.Entry is {} front &&
                Simulation.Openings.Any(b=>b.Key==front.Key && b.Day==S.Day))OrientOpening(front);
        }
        if(initial && Has("foreign") && S.Countries.ContainsKey(Opt("foreign")))_foreign=Opt("foreign");
        if(initial && Has("panel"))
        {
            if(Opt("panel")=="supply")OpenSupplies(Has("focus")?_area:0);
            else Panel(Opt("panel"));
            if(_panel=="army" && Side.Armies.Count>0){_army=Side.Armies[0].Id;_team.Add(_army);}
            _tab=int.Parse(Opt("tab",_tab.ToString()));
            if(_panel=="build" && _tab==2)FrameYards(0);
            if(_panel=="nation" && _tab==2 && Has("bill"))
            {
                _levy=!Has("economy");
                _billLevel=Math.Clamp(int.Parse(Opt("bill","0")),0,_levy?5:4);
            }
            if(ForeignOpen && Has("approach"))
            {
                ForeignBook();
                if(_staging is {Staging:>0} front)StudyCamera(front);
            }
        }
        if(initial && Has("sea") && Oceans.Zone(Opt("sea")) is {} water)
        {
            SetMode(WarTable.NavalMode);
            InspectSea(water,true);_tab=Math.Clamp(int.Parse(Opt("tab","0")),0,2);
        }
        if(initial && Has("overlay"))Modal(Opt("overlay"));
        if(initial && Has("article"))OpenArticle(S.News.Last().Id);
        if(initial && Has("cmd"))
            foreach(var line in Opt("cmd").Split(';',StringSplitOptions.RemoveEmptyEntries))Send(line,false);
        if(initial && _panel=="industry" && _tab==7)
        {
            var offers=S.Agreements.Where(r=>r.A==Side.Tag || r.B==Side.Tag).ToArray();
            int index=int.Parse(Opt("deal","0"))-1;
            var cargo=index>=0 && index<offers.Length?offers[index]:offers.FirstOrDefault(r=>r.Kind is "aid" or "trade");
            if(cargo is {Kind:"trade" or "aid"})
            {
                _page=Array.IndexOf(offers,cargo)/6;OpenWaybill(cargo);
            }
        }
        if(initial && _panel=="pockets")InspectPocket(_area);
        if(initial && Has("select") && Player!=null)
        {
            var selection=Opt("select").Split(',').Select(value=>int.TryParse(value,out int n)?n:0);
            SelectForces(selection);_tab=Math.Clamp(int.Parse(Opt("tab","0")),0,3);
        }
        if(initial && Has("dismiss") && _modal is "article" or "decision")Close();
        if(initial && Has("designer"))OpenDesigner(_panel=="army" && _team.Count>0,Opt("designer"));
        if(initial && Has("airbase"))OpenAirDesk(Find(Opt("airbase")));
        if(initial && Has("photos"))PhotoDesk();
        if(initial && Has("voyages"))ShippingDesk(int.TryParse(Opt("voyages"),out int shipId)?shipId:0,Has("aboard"));
        if(initial && Has("tree"))OpenTree(Opt("project"),Has("schedule"));
        if(initial && Has("engagement")){if(_modal=="article")Close();BattleView();_tab=int.Parse(Opt("tab",_tab.ToString()));}
        _resume=true;
        if(initial && Has("lineup") && CurrentContact is {} contact)InspectLine(contact);
        if(initial && Has("ground-support") && CurrentContact!=null)
            OpenSupport(Math.Clamp(int.Parse(Opt("ground-support","0")),0,3));
        if(initial && Has("run")){_paused=false;_clockSpeed=Math.Clamp(int.Parse(Opt("speed","5"))-1,0,4);}
        if(initial && Has("field-view"))ToggleFieldView();
        if(initial)BeginRecording();
        RequestRedraw();
    }
    private void Modal(string name)
    {
        InterruptPlayback();
        _modal=name;_modalPage=0;_returnTo="";
        if(_input!=null){_input.MaxLength=320;_input.Visible=false;}
        if(name is "console" or "search" or "archive" or "countries")
        {
            _input!.Position=name=="console"?new Vector2(47,402):new Vector2(522,266);
            _input.Size=name=="console"?new Vector2(572,40):new Vector2(560,41);
            if(name=="console")
            {
                _input.AddThemeStyleboxOverride("normal",new StyleBoxEmpty());
                _input.AddThemeStyleboxOverride("focus",new StyleBoxEmpty());
                _input.ClearButtonEnabled=false;
            }
            else ResetPrompt();
            if(name=="console"){Welcome();_cycle=-1;_indexTop=0;_typed="";}
            _input.Text=name=="console"?_draft:""; _input.PlaceholderText=name=="console"?"输入命令，按 Enter 执行":"输入城市名、政权代号或地块编号";
            if(name=="countries")
            {
                _regionFilter=_navigated=0;
                _input.Position=new(65,110);_input.Size=new(419,44);
                _input.PlaceholderText="按国名、首都或代号搜索";
                if(Has("capture") && Has("query"))_input.Text=Opt("query");
                else
                {
                    string current=_screen==Screen.Setup?_pickedTag:Selected.Tag;
                    _navigated=Math.Max(0,Array.FindIndex(DirectoryEntries(),c=>c.Tag==current));
                }
            }
            if(name=="archive")
            {
                _input.Text=_archiveQuery;
                _input.PlaceholderText="标题、正文、年月、政权或 @地点，多词用空格分隔";
            }
            _input.Visible=true;_input.GrabFocus();
            _input.CaretColumn=_input.Text.Length;
            _past=_history.Count;
        }
        RequestRedraw();
    }
    private void ResetPrompt()
    {
        _input.RemoveThemeStyleboxOverride("normal");
        _input.RemoveThemeStyleboxOverride("focus");
        _input.ClearButtonEnabled=true;
    }
    private void Close()
    {
        if(_modal=="console" && _input!=null){_draft=_input.Text;ResetPrompt();}
        _modal="";
        if(_input!=null){_input.ReleaseFocus();_input.Visible=false;}
        RequestRedraw();
    }
    private void Back()
    {
        if(_modal!="")
        {
            string previous=_returnTo;Close();
            if(previous!="")Modal(previous);
        }
        else if(_atlasOnly)ToggleAtlas();
        else if(_order!="" || _stageMove!=null){_selecting=false;ClearArmyTool();Notify("已取消地图指令");}
        else if(_showSupport){_showSupport=false;RequestInterface();}
        else if(_showLine){_showLine=false;RequestInterface();}
        else if(_panel=="battle")LeaveContact();
        else if(_panel=="forecast")Panel("army");
        else if(_panel!="")Panel("");
        else if(_screen==Screen.Campaign)Modal("pause");
        else if(_screen==Screen.Setup)
        {
            if(_suspended!=null)
            {
                _desk=_suspended;_suspended=null;_pickedTag=_priorTag;
                _map.Recolor(Game);_regionRevision=-1;
                _map.Focus(Side.Capital);
            }
            _screen=Screen.Title;RequestRedraw();
        }
        else if(_screen==Screen.Title)Modal("exit");
    }
    private void Panel(string name)
    {
        if(name!="" && _screen!=Screen.Campaign)return;
        if(name!="" && _atlasOnly)ToggleAtlas();
        if(_panel!=name && name!="")_rise=_now;
        FitDeskMap(name);_studyPath=false;
        if(_panel=="battle" && name!="battle")_returnAfterContact=[];
        if(_panel=="supply" && name!="supply")
        {
            if(_beforeSupply>=0 && _map.Mode==3 && _beforeSupply!=3)
            {
                _map.Mode=_beforeSupply;_map.Recolor(Game);
            }
            _beforeSupply=-1;_returnUnits=[];
        }
        _showSupport=_showLine=false;_viewCorps=null;
        _tab=_page=_offset=0;_category="";_order="";_confirmWar="";
        if(name=="industry" && _panel!=name)ResetProduction();
        if(name=="build" && name!=_panel){_buildCount=1;_yardStamp=default;}
        _panel=name;
        if(name!="forecast")_projection=null;
        if(name is not ("army" or "command" or "forecast")){_army=0;_team.Clear();}
        ClearArmyTool();_selecting=false;
        if(_map!=null)
        {
            _map.Selected=name=="area" || name is "industry" or "build"?_area:-1;
            if(name=="build")
            {
                if(_area<=0 || Game.Controller(_area)!=Side)_area=Side.Capital;
                _map.Selected=_area;
                if(_map.Project(_area).X<780)CenterOn(_area);
            }
            _map.Dirty=true;
        }
        RequestRedraw();
    }
    private bool _fieldView;
    private void ToggleFieldView()
    {
        if(_screen!=Screen.Campaign)return;
        _fieldView=!_fieldView;
        _atlasOnly=_map.AtlasOnly=_fieldView;
        _models.Atlas=false;
        _chartRevision=-1;_lastPicked=0;_hoverSince=_now;
        _toastShown=_selecting=_moving=false;
        ClearArmyTool();
        _map.MarkFronts(Game,!_atlasOnly);
        _map.Invalidate();
        RequestRedraw();
    }
    private void ToggleAtlas()
    {
        if(_fieldView){ToggleFieldView();return;}
        if(!_atlasOnly)Panel("");
        _atlasOnly=!_atlasOnly;_map.AtlasOnly=_models.Atlas=_atlasOnly;
        _map.MarkFronts(Game,!_atlasOnly);
        _lastPicked=0;_hoverSince=_now;_map.Invalidate();RequestRedraw();
    }
    private void TogglePanel(string name)=>Panel(name==_panel?"":name);
    private void Notify(string title,bool error=false)
    {
        _notice=title;_notifyEnd=_now+(error?5:3);_noticeColor=error?1:0;_toastShown=true;
        RequestRedraw();
    }
    private Reply Send(string command,bool announce=true)
    {
        InterruptPlayback();
        var oldWorld=S;
        var before=S.Player;
        var commandName=Desk.Canonical(command.Trim().Split(' ')[0]);
        int priorRevision=S.Revision;
        Reply reply=_desk.Run(command);
        if(announce)Notify(reply.Message.Split('\n')[0],!reply.Ok);
        if(reply.Ok && _screen==Screen.Campaign)
        {
            _sellerKey=default;_quoteKey=default;
            _talkStamp=default;_fileKey=default;_pocketStamp=default;_yardStamp=default;_tripStamp=default;_councilStamp=default;
            if(commandName is "load" or "new" || S.Player!=before || S!=oldWorld)
            {
                StartGame(S.Player,true);
                if(commandName=="load")_slot=_desk.Saves().FirstOrDefault()??"";
            }
            else
            {
                if(commandName is "production" or "dockyards" || commandName=="procure" && command.Trim().Contains(' '))ResetProduction(false);
                if(priorRevision!=S.Revision || commandName is "tag" or "observe" or "annex" or "release" or "declare" or "peace" or "rununtil"
                    or "step" or "hour" or "until" or "execute" or "navy" or "fow" or "setowner" or "setcontroller" or "coordinate" or "decide")_map.Recolor(Game);
                if(commandName is "step" or "hour" or "until" or "next" or "annex" or "rununtil")AfterTurn();
                if(Desk.Lookup(commandName)?.Topic is "编辑" or "指挥" || commandName is "split" or "merge" or "fow" or "navy" or "air" or "wing" or "refit" or "replacements" or "requestforces" or "assist" or "recall" or "coordinate")
                {
                    if(_map.Mode==3)_map.Recolor(Game);
                    _map.Invalidate();_team.RemoveWhere(id=>!Side.Armies.Any(a=>a.Id==id));
                    if(_army>0 && Unit==null)_army=_team.FirstOrDefault();
                }
            }
        }
        RequestRedraw();return reply;
    }
    private void RunFor(string command)
    {
        if(Player==null || !Player.Active){Notify("观察模式下先接管一个政权",true);return;}
        Send(command);
    }
    private void Submitted(string input)
    {
        if(_modal=="designer"){_input.ReleaseFocus();RequestRedraw();return;}
        if(_modal=="countries"){BrowseCountry(0);return;}
        if(_modal=="archive")
        {
            _archiveQuery=input.Trim();_page=0;Close();return;
        }
        if(_modal=="search")
        {
            int id=Find(input.Trim());
            if(id==0)id=Map.Skip(1).FirstOrDefault(p=>input.Length>0 && p.Name.Contains(input))?.Id??0;
            if(id==0){Notify("未找到这个地点",true);return;}
            Close();CenterOn(id);Select(id);return;
        }
        RunLine(input);
    }
    private void SaveSlot(string name)
    {
        if(S.Exercise!=null && name=="quick")name="practice";
        var r=_desk.Run("save "+name);
        if(r.Ok){_slot=name;Close();}
        Notify(r.Message,!r.Ok);
    }
    private void LoadSlot(string name)
    {
        if(S.Exercise!=null && name=="quick")name="practice";
        var r=_desk.Run("load "+name);
        if(r.Ok){_slot=name;StartGame(S.Player,true);Notify("读档完成 · "+Game.Today);}
        else Notify(r.Message,true);
    }
    private void AfterTurn(bool contact=false)
    {
        if(!HasMap)return;
        _team.RemoveWhere(id=>!Side.Armies.Any(a=>a.Id==id));
        if(_army!=0 && Unit==null)_army=_team.FirstOrDefault();
        if(_panel=="forecast")Panel(_team.Count==0?"":"army");
        if(Player is {Defeated:true} && _modal!=""){RequestRedraw();return;}
        bool published=S.News.Count!=0 && S.News[^1].Id>_seen;
        if(S.Exercise is {Finished:true} lesson && lesson.End!=_shownReport)
        {
            _shownReport=lesson.End;_paused=true;Modal("score");Sound("wire");
        }
        else if(S.EndDay>=0 && _pausedDay<S.EndDay || Player is {Defeated:true} && _pausedDay<Player.DefeatedDay)
        {
            _pausedDay=S.Day;_paused=true;Modal("end");
        }
        else if(S.Choices.Count>0 && S.Choices.Any(q=>q.Tag==S.Player && q.Id>_issue))
        {
            _issue=S.Choices.First(q=>q.Tag==S.Player && q.Id>_issue).Id;
            Modal("decision");Sound("wire");
        }
        else if(!contact)
        {
            // First contact and cabinet replies take priority. Keep the
            // last-read position until the watch can actually be shown.
            if(published && S.Exercise==null && _stopMajor && Player!=null)ShowBulletins();
            _seen=S.NextNotice-1;
        }
        AutomaticSave();
        PresentTurn(published);
    }
    private void Refresh()
    {
        if(!HasMap || _map==null)return;
        bool stopped=_paused || _modal!="";
        bool fast=_clockSpeed==4 && !stopped && !Recording;
        double refresh=_map.Software?(fast?.68:.38):.15;
        bool survey=stopped || _now-_lastWeather>=(_map.Software && fast?1.75:.3);
        bool pending=_regionRevision!=S.Revision || _map.Mode is 3 or 7 or WarTable.NavalMode && _renderDay!=S.Day ||
            survey && _renderDay/10!=S.Day/10 || _renderDay<0;
        if(_screen==Screen.Campaign && pending && (stopped || _now-_lastRefresh>=refresh))
        {
            _regionRevision=S.Revision;_lastRefresh=_now;
            if(survey){_renderDay=S.Day;_lastWeather=_now;}
            _map.Recolor(Game,true,survey);
        }
        TrackConvoy();
        _field.FastPlayback=fast;
        _field.CombatantsOnly=UnitFilter==0;
        _field.HighlightConvoy=PassageOpen?_tripUnit:0;
        _map.MotionSampling(Recording || Has("capture") || Has("fixed-raster"));
        bool dirty=_map.Dirty;
        if(dirty)
        {
            if(_map.NeedsRender())_models.Sync(Game);
            _map.Refresh();
        }
        int old=_field.Count;
        if(_field.Refresh(Game,_now,(float)DayFraction,_screen==Screen.Campaign && (_fieldView || _showTroops && !_atlasOnly),
            !_paused && _modal=="",dirty,Has("capture") || Recording) && (old==0 || _field.Count==0))dirty=true;
        if(!dirty && CountersMoved())
        {
            _chartRevision=-1;
            dirty=true;
        }
        if(dirty)MapChanged();
    }
    public override void _Process(double delta)
    {
        if(_closing)return;
        if(Recording)
        {
            FilmFrame();
            if(_closing)return;
            delta=_renderFrame<=0?0:1d/_fps;
        }
        _now+=delta;
        if(_screen==Screen.Preparing)
        {
            if(_creating is {IsCompleted:true})
            {
                if(_creating.IsCompletedSuccessfully)
                {
                    _desk=new Desk(_creating.Result);
                    StartGame(S.Player,true);
                    if(S.Player=="" && _pickedTag!="" && !Game.C(_pickedTag).Active)
                        Notify("该政权已经战败，已进入观察模式");
                }
                else {_screen=_previous;Notify(_creating.Exception?.GetBaseException().Message??"开局失败",true);}
                _creating=null;
                RequestRedraw();
            }
            else if(_loadStep!=_progress){_loadStep=_progress;RequestRedraw();}
            return;
        }
        _frame++;
        if(HasMap && _modal=="" && !_input.HasFocus())
        {
            MoveLens((float)Math.Min(.087,delta));
            Vector2 axis=new((!CabinetKeys && Input.IsKeyPressed(Key.A)||Input.IsKeyPressed(Key.Left)?1:0)-(!CabinetKeys && Input.IsKeyPressed(Key.D)||Input.IsKeyPressed(Key.Right)?1:0),
                (!CabinetKeys && Input.IsKeyPressed(Key.W)||Input.IsKeyPressed(Key.Up)?1:0)-(!CabinetKeys && Input.IsKeyPressed(Key.S)||Input.IsKeyPressed(Key.Down)?1:0));
            if(axis!=Vector2.Zero && !Input.IsKeyPressed(Key.Ctrl)){_followVessel=false;_flight=null;_map.Pan(axis.Normalized()*650*(float)Math.Min(.07,delta));}
            if(!_paused && _screen==Screen.Campaign)PlayClock(delta);
        }
        if(_clock.Busy && (_paused || _modal!="" || _screen!=Screen.Campaign))
        {
            InterruptPlayback();
            if(_clock.Ready)_clock.Receive(Game,out _);
        }
        CheckSave();
        if(_toastShown && _now>=_notifyEnd){_toastShown=false;MapChanged();}
        if(_hoverSince>0 && _now>_hoverSince+.37){_hoverSince=-1;MapChanged();}
        if(_bench && HasMap && _frame>=10 && _frame<90)_map.Pan(new Vector2(float.Parse(Opt("pan","4")),0));
        Refresh();
        AnimateUi();
        DiagnosticsFrame();
        DriveGui();
    }

    public override void _Notification(int what)
    {
        if(what==NotificationWMMouseExit || what==NotificationWMWindowFocusOut)
        {
            _pointer=new(-99,-99);_overMap=false;_hoverIndex=-1;_lastPicked=0;_hoverSince=0;
            _lastQuery=null;
            if(IsNodeReady() && !_closing)RequestRedraw();
            return;
        }
        if(what==NotificationWMCloseRequest)
        {
            if(_resume && _modal!="exit")Modal("exit");
            else Shutdown();
        }
    }

    private void Shutdown(int code=0)
    {
        if(_closing)return;
        _closing=true;
        InterruptPlayback();CheckSave(true);
        try{_clock.Stop();}catch(Exception ex){GD.PushError(ex.ToString());}
        // Give the audio mixer time to retire active Vorbis playback before
        // the scene tree and its audio resources are destroyed.
        foreach(var player in _sounds.Values){player.Stop();player.Stream=null;}
        if(_orchestra==null){GetTree().Quit(code);return;}
        _orchestra.Stop();_orchestra.Stream=null;
        GetTree().CreateTimer(.23,true,false,true).Timeout+=()=>GetTree().Quit(code);
    }

    private int _benchHours,_benchPaints;
    private readonly List<double> _samples=[];
    private double _mark;
    private void MeasureWindow(string name)
    {
        double ms=_timer.Elapsed.TotalMilliseconds;
        _samples.Sort();
        double p95=_samples[(int)((_samples.Count-1)*.95)];
        double rate=(Game.TotalHours-_benchHours)*1000/(24*ms);
        GD.Print($"Bench {name} {_samples.Count*1000/ms:0.0} fps · p95 {p95:0.0} ms · {rate:0.00} days/s · "+
            $"{_map.DrawCount-_benchPaints} refreshes · {_map.VisibleTiles} tiles · {_models.Count} miniatures · {_models.Trees} trees · {_map.View.Size}");
    }
    private long _rateStarted;
    private int _rateOrigin,_rateGear;
    private string _advanceRate="";
    private void RateSample()
    {
        // Engine delta can be capped on slow frames. Read wall time so a
        // software renderer and a GPU report comparable simulation rates.
        if(!_debugFps || _paused || _modal!="" || _screen!=Screen.Campaign)
        {
            _rateStarted=0;_advanceRate="";
            return;
        }
        long now=Stopwatch.GetTimestamp();
        if(_rateStarted==0 || _clockSpeed!=_rateGear || Game.TotalHours<_rateOrigin)
        {
            _rateStarted=now;_rateOrigin=Game.TotalHours;_rateGear=_clockSpeed;
            _advanceRate="采样中";
            return;
        }
        double seconds=Stopwatch.GetElapsedTime(_rateStarted,now).TotalSeconds;
        if(seconds<1.5)return;
        double hours=(Game.TotalHours-_rateOrigin)/seconds;
        _advanceRate=hours<24?$"{hours:0.0} 小时/秒":$"{hours/24:0.0} 天/秒";
        _rateStarted=now;_rateOrigin=Game.TotalHours;
        if(Buffered)_annotations.QueueRedraw();else QueueRedraw();
    }

    private void DiagnosticsFrame()
    {
        RateSample();
        if(_bench && HasMap)
        {
            if(_frame>10)
            {
                double elapsed=_timer.Elapsed.TotalMilliseconds;
                _samples.Add(elapsed-_mark);_mark=elapsed;
            }
            if(_frame==90)MeasureWindow("motion");
            if(_frame is 10 or 90)
            {
                _benchHours=Game.TotalHours;_benchPaints=_map.DrawCount;
                _samples.Clear();_mark=0;_timer.Restart();
            }
            if(_frame==130){MeasureWindow("stationary");Shutdown();}
        }
        if(_frame==10 && Has("capture"))
        {
            var err=GetViewport().GetTexture().GetImage().SavePng(Opt("capture"));
            GD.Print($"Frame {err}, {_hits.Count} controls");
            if(HasMap && Has("counter-stats"))ReportCounters();
            if(HasMap)GD.Print($"Operations {_field.Formations} units, {_field.Sorties} planes, {_field.Ships} ships, {_field.Count} parts, {_field.Frames} frames");
            if(!_bench)Shutdown(err==Error.Ok?0:1);
        }
    }
}

