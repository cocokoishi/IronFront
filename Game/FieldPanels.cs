using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private int _batches=1;
    private static readonly Dictionary<string,string> Orders=new(){
        ["auto"]="参谋调度",["assist"]="友军协防",["support"]="支援攻击",["attack"]="直接进攻",["move"]="移动",["plan"]="作战计划",
        ["front"]="前线集结",["hold"]="保持阵地",["land"]="两栖登陆"
    };

    private void RegionPane()
    {
        int i=_area>0?_area:Side.Capital;
        var p=Map[i];var r=Game.R(i);var country=Game.Controller(i);
        bool owner=S.Player==country.Tag;
        var report=Game.ReportedGround(i);
        var battle=S.Battles.FirstOrDefault(b=>b.To==i && CanSee(b));
        Picture(battle!=null?6:p.Port?4:p.Flags.Contains('o')?11:p.Flags.Contains('i')?1:3,Rect(Left,183,Pane,116));
        Box(Left,183,Pane,116,Op(Black,.43f));
        Flag(country.Tag,Left+17,209,81,51);
        LabelAt(Left+119,204,p.Name,24,White,268,_bold,outline:4);
        LabelAt(Left+119,248,$"{country.Name}   /   #{i}",15,Paper,266,_zh,outline:3);
        string surface=p.River?Rivers.At(i)[0].Name:_map.Altitude(i)+" m";
        KeyValue(316,"地表",$"{p.Terrain} · {surface}  /  {Game.Weather(i)}");
        KeyValue(350,"法理归属",Name(r.Owner));
        if(report.Shared)
        {
            KeyValue(384,"胜利点 / 要塞 / 铁路",$"{p.Value}   /   {r.Fort}   /   {r.Rail}");
            KeyValue(418,"补给率 / 设施损坏",$"{Game.SupplyAt(country,i):P0}   /   {r.Damage:P0}");
            KeyValue(452,"港口 / 机场 / 防空",$"{r.Port}   /   {r.Airfield}   /   {r.Flak}");
        }
        else
        {
            string road=report.MainRail?"铁路干线":"";
            if(p.Port)road+=road.Length>0?" · 港口":"港口";
            KeyValue(384,"胜利点 / 交通",$"{p.Value}   /   "+(road==""?"地方道路":road));
            if(report.Sighting is {} photo)
                KeyValue(418,"航报 "+Format(photo.Day),$"要塞 {photo.Fort} · 铁路 {photo.Rail}",Gold);
            else KeyValue(418,"军事设施","尚无航报",Muted);
            KeyValue(452,"补给与战备","情报不足",Muted);
        }
        if(battle!=null && !Game.GroundBattleShared(battle))
        {
            Section(Left,501,Pane,"目视接触",battle.Attacker+" / "+battle.Defender);
            Para(Left,546,Pane,"附近部队已观察到交战。双方均未共享详细战报。",16,Muted,3);
            Button(Left,675,Pane,41,"查看接触报告",()=>BattleView(battle.Id),ContactHint(battle),glyph:"army");
        }
        else if(battle!=null)
        {
            Section(Left,501,Pane,battle.Type+"战报",battle.Attacker+" / "+battle.Defender);
            Button(Left,675,Pane,41,"查看战斗 · 调集增援",()=>BattleView(battle.Id),ContactHint(battle),active:true,glyph:"army");
            KeyValue(543,"进攻 / 防守",$"{battle.Attack:0.0}   /   {battle.Defense:0.0}");
            KeyValue(576,"双方损失",$"{K(battle.LossA)}  /  {K(battle.LossB)}");
            KeyValue(609,"进攻进度",battle.Progress.ToString("P0"));
            Meter(Left,650,Pane,10,battle.Progress,battle.Attacker==S.Player?Green:Red);
        }
        else
        {
            var depot=report.Shared?Game.Junction(country,i):null;
            Section(Left,502,Pane,depot==null?"本地与邻接区域":"前线铁路转运站",depot?.Status??"REGION");
            var sighting=report.Visible?null:report.Sighting;
            KeyValue(544,sighting!=null?"航报驻军":report.Shared?"当地驻军":"目视驻军",
                report.Divisions is {} divisions?divisions+" 师":
                sighting!=null?$"{sighting.Divisions} 师  ·  {Format(sighting.Day)}":"情报不足",sighting==null?Paper:Gold);
            if(report.Shared)
            {
                KeyValue(578,"新建民工 / 军工 / 燃料",$"{r.Industry} / {r.Arsenal} / {r.Refinery}");
                KeyValue(612,"日产原料",Game.Accessible(i).Summary);
            }
            else
            {
                KeyValue(578,"工厂与仓库","情报不足",Muted);
                KeyValue(612,"已知资源",Deposits[i].Summary);
            }
            Para(Left,656,Pane,string.Join("  ·  ",p.Adjacent.Select(AtName)),15,Muted,3,6);
        }
        if(owner)
        {
            var local=country.Armies.Find(a=>!a.Afloat && a.At==i);
            Button(Left,733,202,47,"工程建设",()=>Panel("build"),active:true,glyph:"build");
            Button(Left+210,733,200,47,"驻军",local!=null?()=>SelectArmy(local.Id):null,glyph:"army");
        }
        else
        {
            Button(Left,731,202,46,"外交",()=>{_foreign=country.Tag;Panel("diplomacy");},active:true,glyph:"world");
            Button(Left+210,731,200,46,"接管 "+country.Tag,()=>Send("tag "+country.Tag),"切换为该政权，原政权将交回内阁",glyph:"flag");
        }
        Button(Left,798,202,46,"放大地块",()=>_map.Focus(i,Math.Max(_map.Zoom,5.0f),new Vector2(876,430)),glyph:"target");
        Button(Left+210,798,200,46,p.DistrictName+"总览",()=>Modal("district"),"区域控制、城镇与地块",glyph:"globe",size:16);
    }
    private void SecurityPane(Country c)
    {
        var sites=Game.Lands(c.Tag).Where(i=>Game.R(i).Owner!=c.Tag)
            .OrderByDescending(i=>Game.R(i).Resistance).ThenByDescending(i=>Map[i].Value).ToArray();
        Section(Left,242,Pane-155,"后方守备","GARRISONS");
        Button(End-141,236,141,40,"敌后联络",()=>{_tab=5;_authorizeReturn="";_page=0;},"联络占领区抵抗组织，安排空运或恢复当地政府",glyph:"flag",size:16);
        KeyValue(288,"占领区估算人口",K(c.OccupiedPopulation));
        KeyValue(323,"标准守备需求",K(c.SecurityNeed)+" 人");
        KeyValue(358,"抽调野战兵力",$"{K(c.Fielded*c.SecurityFraction)} 人   /   {c.SecurityFraction:P1}",Gold);
        string[] keys=["local","standard","guard"];
        string[] labels=["地方协助","常规守备","加强警戒"];
        for(int i=0;i<labels.Length;i++)
        {
            var code=keys[i];float x=Left+i*139;
            Button(x,411,133,41,labels[i],()=>RunFor("occupation "+code),active:c.Occupation==code,size:16);
        }
        Para(Left,466,Pane,c.Occupation switch
        {
            "local"=>"按标准的 55% 抽调兵力，前线负担较小，抵抗增长更快。",
            "guard"=>"按标准的 135% 抽调兵力，降低抵抗增长和交通设施受损的风险。",
            _=>"守备需求随占领时间、人口和抵抗强度增长，最多占用现役兵力的 42%。"
        },15,Muted,3);
        Section(Left,541,Pane,"地区抵抗","RESISTANCE");
        int first=LimitPage(sites.Length,4);
        for(int i=0;i<4 && first+i<sites.Length;i++)
        {
            var id=sites[first+i];var r=Game.R(id);float y=587+i*48;
            bool over=HitArea(Rect(Left,y,Pane,43),Map[id].Name,()=>{CenterOn(id);Select(id);},"定位到占领区");
            Bevel(Left,y,Pane,43,over?Steel:Gun,Line);
            Flag(r.Owner,Left+11,y+11,34,21);
            LabelAt(Left+56,y+8,Map[id].Name,16,Paper,186);
            Meter(Left+236,y+19,90,6,r.Resistance*.01,Rust);
            Right(End-15,y+9,r.Resistance.ToString("0")+"%",15,Paper,_mono,76);
        }
        if(sites.Length==0)Small(Left,608,"当前没有需要守备的占领区。");
        PageControls(sites.Length,4);
    }
    private void ArmyPane()
    {
        Tabs("部队","组建","训练","指令","守备");
        var c=Side;
        if(_tab==5){ResistancePanel();return;}
        if(_tab==4){SecurityPane(c);return;}
        if(_tab==1){RecruitPane();return;}
        if(_tab==2)
        {
            Section(Left,240,Pane,"训练队列","TRAINING");
            var items=c.Recruits;
            int first=LimitPage(items.Count,6);
            for(int k=0;k<6&&first+k<items.Count;k++)
            {
                int n=k+first;var r=items[n];int y=290+k*85;
                Bevel(Left,y,Pane,75,Gun,Line);
                LabelAt(Left+12,y+7,$"{r.Design?.Name??Simulation.UnitName(r.Kind)} × {r.Count} 师  /  {AtName(r.At)}",17,White,280,_bold);
                Small(Left+12,y+35,$"余 {r.Days} 天",Muted,270);
                Meter(Left+12,y+61,268,7,1-(double)r.Days/(r.Design?.Model??Simulation.Divisions[r.Kind]).Days,Green);
                Button(End-102,y+19,90,35,"取消",()=>RunFor("cancel train "+(n+1)),"退还预留人力和装备");
            }
            if(items.Count==0)Small(Left,312,"没有部队正在训练。");
            PageControls(items.Count,6);return;
        }
        if(_tab==3)
        {
            Section(Left,242,Pane,"全军作战姿态","POSTURE");
            var stance=new[]{"rapid","balanced","cautious","hold"};
            var titles=new[]{"快速突进","均衡作战","谨慎进攻","坚守阵地"};
            for(int i=0;i<stance.Length;i++)
            {
                string order=stance[i];
                Button(Left+i%2*209,285+i/2*52,201,43,titles[i],()=>RunFor("posture "+order),active:c.Posture==order);
            }
            bool auto=c.Decisions.Contains("delegate");
            Button(Left,407,Pane,44,auto?"自动作战 · 已开启":"委托参谋部主动进攻",()=>RunFor("delegate"),"不覆盖手动命令",auto,"army");
            Small(Left,465,"未委托时，未编入计划的部队只自动防守。",Muted,Pane);
            Button(Left,516,Pane,42,c.Priority>0?"主攻方向 · "+AtName(c.Priority):"在地图上指定主攻方向",()=>Order("priority"),active:_order=="priority");
            var op=Game.Fighting.Where(w=>w.Involves(c.Tag)).Select(w=>w.For(c.Tag)).FirstOrDefault(p=>p.Active);
            Button(Left,570,Pane,36,"清除主攻方向",c.Priority>0?()=>RunFor("priority off"):null,size:16);
            if(op!=null)
            {
                Small(Left,613,$"{op.Stage}  {op.Preparation:P0}   ·   {AtName(op.Staging)} → {AtName(op.Goal)}",Gold,Pane);
                Meter(Left,638,Pane,5,op.Preparation,Brass);
            }
            Section(Left,647,Pane,"军事学说","20 XP");
            string[] types=["机动","纵深","步兵","筑垒","制海","游击"];
            Selector(695,types,d=>{if(c.Doctrine!=d)RunFor("doctrine "+d);},c.Doctrine,3,44);
            Small(Left,815,$"当前最大登陆航程 {Simulation.AmphibiousRange(c):N0} 千米",Muted,Pane);
            return;
        }
        ArmyIndex(c);
    }

    private void RecruitPane()
    {
        var c=Side;
        var custom=c.Designs.Find(d=>d.Id==_recruit);
        if(custom==null && !Simulation.Divisions.ContainsKey(_recruit))_recruit="infantry";
        var labels=Simulation.UnitNames;
        Selector(241,labels,text=>_recruit=Simulation.UnitKinds[Array.IndexOf(labels,text)],custom==null?Simulation.UnitName(_recruit):"",3,40);
        Button(Left+276,286,134,40,"师编制设计",()=>OpenDesigner(false,_recruit),"设计新方案或载入自定义部队",custom!=null,"policy",15);
        var spec=custom?.Model??Simulation.Divisions[_recruit];
        bool east=Map[c.Capital].Longitude is >98 and <128 && Map[c.Capital].Latitude is >18 and <53;
        int photo=(custom?.Type??_recruit) switch {"armor"=>2,"marines"=>4,"motor"=>24,"militia"=>6,_=>east?28:24};
        Picture(photo,Rect(Left,344,Pane,133));
        if(custom!=null)
        {
            Box(Left,424,Pane,53,Op(Black,.84f));
            LabelAt(Left+12,436,custom.Name,20,Paper,245,_bold);
            Right(End-13,440,$"{custom.Battalions} 营   ·   正面 {custom.Width}",16,Gold,_zh,168);
        }
        Section(Left,499,Pane,"编制需求",spec.Days+" 天");
        void Stock(int y,string name,double need,double stock)=>KeyValue(y,name,$"{K(need*_batches)} / {K(stock)}",stock>=need*_batches?Green:Red);
        Stock(537,"后备人员",custom?.Men??Army.Size(_recruit),c.Reserves);
        Stock(571,"步兵装备",spec.Guns,c.Guns);Stock(605,"坦克",spec.Tanks,c.Tanks);
        Stock(639,"卡车",spec.Trucks,c.Trucks);
        if(spec.Requires!="" && !c.Has(spec.Requires))Small(Left,688,"需要  "+Simulation.Techs[spec.Requires].Name,Red);
        else Small(Left,681,$"预计 {Format(S.Day+spec.Days)} 结业   ·   在 {AtName(DraftSite)} 部署",Muted,Pane);
        Button(Left,708,226,34,_order=="rallypoint"?"单击己方部署地块":"部署地  ·  "+AtName(DraftSite),
            ()=>{Order("rallypoint");CenterOn(DraftSite);},"点击后从地图选择部署地点",active:_order=="rallypoint",glyph:"target",size:15);
        Button(Left+233,708,177,34,"回到首都",()=>{_depotTile=0;_order="";CenterOn(c.Capital);},size:15);
        Button(Left,752,60,40,"",()=>_batches=Math.Max(1,_batches-1),glyph:"minus");
        CenterText(Left+65,757,280,_batches+" 个师",20,White,_bold);
        Button(End-60,752,60,40,"",()=>_batches=Math.Min(24,_batches+1),glyph:"plus");
        Button(Left,802,Pane,52,"开始训练",()=>
        {
            if(Player==null){Notify("请先接管政权",true);return;}
            if(!Send($"train {_recruit} {_batches} {DraftSite}").Ok)return;
            _tab=2;_page=(Side.Recruits.Count-1)/6;_order="";
        },active:true,glyph:"army");
    }
    private void AirNavalPane()
    {
        var c=Side;
        if(_tab==7){PassagePane();return;}
        if(_tab==6){PhotoPane();return;}
        if(_tab==5){WingsPane();return;}
        Tabs("空军任务","舰队任务","行动记录","封锁","登陆");
        if(_tab==3){ConvoyPane();return;}
        if(_tab==4){LandingPane();return;}
        if(_tab==2)
        {
            var air=S.Strikes.Where(t=>t.Side==c.Tag || t.Target==c.Tag).Reverse().ToArray();
            Section(Left,242,Pane,"近期空战","42 DAYS");
            int first=LimitPage(air.Length,5);
            for(int i=0;i<5&&i+first<air.Length;i++)
            {
                var strike=air[first+i];float y=293+i*71;
                Button(Left,y,Pane,58,$"{Format(strike.Day)}  {Name(strike.Side)} → {AtName(strike.At)}   "+(strike.Kind=="bomb"?$"破坏 {strike.Damage:P1}":strike.Kind=="recon"?"空中侦察":strike.Kind=="ground"?$"出动 {strike.Attack:0}/{strike.Defense:0}":$"空战 {strike.Lost:0}/{strike.Intercepted:0}"),
                    ()=>{
                        if(strike.Battle>0 && (S.Battles.Any(b=>b.Id==strike.Battle) || S.BattleReports.Any(b=>b.Id==strike.Battle)))
                        {BattleView(strike.Battle);OpenSupport();}
                        else CenterOn(strike.At);
                    },strike.Battle>0?"调阅战斗和航空支援记录":"定位地块",size:15);
            }
            if(air.Length==0)Small(Left,307,"近六周没有收到相关的空战报告。");
            KeyValue(705,"飞机累计损失",K(c.AirLosses));
            KeyValue(752,"舰艇累计损失",K(c.NavalLosses));
            PageControls(air.Length,5);return;
        }
        bool airForce=_tab==0;
        var labels=airForce?new[]{"地面支援","争夺制空","战略轰炸","保留机群"}:new[]{"护航","破交","争夺制海","留港待命"};
        var commands=airForce?new[]{"support","superiority","bomb","reserve"}:new[]{"escort","raid","supremacy","reserve"};
        int target=airForce?c.AirTarget:c.SeaTarget;
        string current=airForce?c.AirMission:c.SeaMission;
        string concept=airForce?"air":"navy";
        Picture(airForce?5:4,Rect(Left,241,Pane,157));
        if(airForce)
        {
            Button(Left+11,337,Pane-22,48,"管理航空联队   ·   "+c.Wings.Count,()=>OpenAirDesk(),"选择机场、检查作战半径、下达独立任务",true,"air");
            KeyValue(410,"可用 / 全部飞机",K(Simulation.ReadyPlanes(c))+" / "+K(c.Aircraft),Green);
            KeyValue(442,"机组 / 场站容量",K(c.Crews)+" / "+K(Simulation.AirCapacity(c)));
            KeyValue(474,"每日训练机组",$"+{Simulation.CrewIntake(c):0.0} 组");
            KeyValue(506,"燃料库存",K(c.Fuel),c.FuelFulfilled<.8?Red:Green);
            HitArea(Rect(Left,405,Pane,128),"空勤能力",null,
                "飞机、合格机组和可用场站按最短缺的一项决定可用数量。\n扩建机场可以提高部署上限和训练规模。");
        }
        else
        {
            Button(Left+11,337,Pane-22,48,"部队海运   ·   "+Game.TroopPassages(c).Count(),()=>ShippingDesk(),
                "检查正在集结或已经出海的部队，派出护航舰队",true,"navy");
            KeyValue(416,"可用舰艇",K(c.Ships)+" 艘");
            KeyValue(453,"运输船",K(c.Convoys)+" 艘");
            KeyValue(490,"海运可达率",c.SeaAccess.ToString("P0"),c.SeaAccess>.6?Green:Red);
        }
        Section(Left,544,Pane,airForce?"空中任务":"远洋任务",current.ToUpperInvariant());
        for(int i=0;i<4;i++)
        {
            string intent=commands[i];
            Button(Left+i%2*208,590+i/2*53,201,44,labels[i],()=>RunFor(concept+" "+intent+
                (!airForce && c.Patrol>=0?" "+Oceans.Waters[c.Patrol].Code:target==0?"":" "+target)),active:current==intent);
        }
        KeyValue(713,"优先目标",!airForce && c.Patrol>=0?Oceans.Waters[c.Patrol].Name:target==0?"战区自动分配":Map[target].Name);
        Button(Left,775,Pane,42,"在地图上指定目标",()=>{if(!airForce)SetMode(WarTable.NavalMode);Order(concept);},active:_order==concept,glyph:"target");
        Button(Left,823,Pane,37,"恢复自动选区",target>0 || !airForce && c.Patrol>=0?()=>RunFor(concept+" "+current):null,size:15);
    }
}

