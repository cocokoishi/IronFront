using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private int _batches=1;
    private static readonly Dictionary<string,string> Orders=new(){
        ["auto"]="参谋调度",["support"]="支援攻击",["attack"]="直接进攻",["move"]="移动",["plan"]="作战计划",
        ["front"]="前线集结",["hold"]="保持阵地",["land"]="两栖登陆"
    };

    private void RegionPane()
    {
        int i=_area>0?_area:Side.Capital;
        var p=Map[i];var r=Game.R(i);var country=Game.Controller(i);
        bool owner=S.Player==country.Tag;
        var battle=S.Battles.FirstOrDefault(b=>b.To==i);
        Picture(battle!=null?6:r.Port>0?4:p.Flags.Contains('o')?11:p.Flags.Contains('i')?1:3,Rect(Left,183,Pane,116));
        Box(Left,183,Pane,116,Op(Black,.43f));
        Flag(country.Tag,Left+17,209,81,51);
        LabelAt(Left+119,204,p.Name,24,White,268,_bold,outline:4);
        LabelAt(Left+119,248,$"{country.Name}   /   #{i}",15,Paper,266,_zh,outline:3);
        KeyValue(316,"地表",$"{p.Terrain} · {_map.Altitude(i)} m  /  {Game.Weather(i)}");
        KeyValue(350,"法理归属",Name(r.Owner));
        KeyValue(384,"胜利点 / 要塞 / 铁路",$"{p.Value}   /   {r.Fort}   /   {r.Rail}");
        KeyValue(418,"补给率 / 设施损坏",$"{Game.SupplyAt(country,i):P0}   /   {r.Damage:P0}");
        KeyValue(452,"港口 / 机场 / 防空",$"{r.Port}   /   {r.Airfield}   /   {r.Flak}");
        if(battle!=null)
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
            var depot=Game.Junction(country,i);
            Section(Left,502,Pane,depot==null?"本地与邻接区域":"前线铁路转运站",depot?.Status??"REGION");
            var troops=country.Armies.Where(a=>a.At==i).ToArray();
            bool visible=!S.Fog || Player==null || Game.Allies(Side,country) || p.Adjacent.Any(j=>Game.R(j).Control==S.Player);
            KeyValue(544,"当地驻军",visible?troops.Sum(a=>a.Divisions)+" 师":"情报不足");
            KeyValue(578,"新建民工 / 军工 / 炼油",$"{r.Industry} / {r.Arsenal} / {r.Refinery}");
            KeyValue(612,"日产原料",Game.Accessible(i).Summary);
            Para(Left,656,Pane,string.Join("  ·  ",p.Adjacent.Select(AtName)),15,Muted,3,6);
        }
        if(owner)
        {
            var local=country.Armies.Find(a=>a.At==i);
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
        Section(Left,242,Pane,"后方守备","GARRISONS");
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
                LabelAt(Left+12,y+7,$"{Simulation.UnitName(r.Kind)} × {r.Count} 师  /  {AtName(r.At)}",17,White,280,_bold);
                Small(Left+12,y+35,$"余 {r.Days} 天",Muted,270);
                Meter(Left+12,y+61,268,7,1-(double)r.Days/Simulation.Divisions[r.Kind].Days,Green);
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
        Section(Left,245,Pane,$"现役 {c.Divisions} 师   /   {K(c.Fielded)} 人",c.Armies.Count+" ARMIES");
        int start=LimitPage(c.Armies.Count,7);
        for(int i=0;i<7 && start+i<c.Armies.Count;i++)
        {
            var a=c.Armies[start+i];
            int y=290+i*74;
            bool hot=HitArea(Rect(Left,y,Pane,67),a.Name,()=>SelectArmy(a.Id,true),"点击选中并聚焦\n右键仅定位",()=>CenterOn(a.At));
            Bevel(Left,y,Pane,67,hot?Steel:Gun,hot?Gold:Line);
            Icon(a.Type=="armor"?"tank":"army",Left+22,y+26,20,Brass);
            LabelAt(Left+44,y+5,a.Name,17,White,238,_bold);
            Right(End-11,y+6,a.Divisions+" 师",16,Paper);
            Small(Left+43,y+32,Map[a.At].Name+"  /  "+Orders.GetValueOrDefault(a.Order,a.Order),Muted,220);
            Right(End-11,y+31,$"补给 {a.Supply:P0}",14,a.Supply<.5?Red:Green);
            Meter(Left+8,y+57,Pane-16,5,a.Strength,Olive.Lightened(.15f));
        }
        PageControls(c.Armies.Count,7);
    }

    private void RecruitPane()
    {
        var c=Side;
        var labels=Simulation.UnitNames;
        Selector(241,labels,text=>_recruit=Simulation.UnitKinds[Array.IndexOf(labels,text)],Simulation.UnitName(_recruit),3,40);
        var spec=Simulation.Divisions[_recruit];
        Picture(_recruit=="marines"?4:2,Rect(Left,344,Pane,133));
        Section(Left,499,Pane,"编制需求",spec.Days+" DAYS");
        void Stock(int y,string name,double need,double stock)=>KeyValue(y,name,$"{K(need*_batches)} / {K(stock)}",stock>=need*_batches?Green:Red);
        Stock(537,"后备人员",Army.Size(_recruit),c.Reserves);
        Stock(571,"步兵装备",spec.Guns,c.Guns);Stock(605,"坦克",spec.Tanks,c.Tanks);
        Stock(639,"卡车",spec.Trucks,c.Trucks);
        if(spec.Requires!="" && !c.Has(spec.Requires))Small(Left,688,"需要  "+Simulation.Techs[spec.Requires].Name,Red);
        else Small(Left,688,"训练完成后部署到 "+Map[c.Capital].Name,Muted);
        Button(Left,734,60,40,"",()=>_batches=Math.Max(1,_batches-1),glyph:"minus");
        CenterText(Left+65,739,280,_batches+" 个师",20,White,_bold);
        Button(End-60,734,60,40,"",()=>_batches=Math.Min(24,_batches+1),glyph:"plus");
        Button(Left,802,Pane,52,"开始训练",()=>RunFor($"train {_recruit} {_batches}"),active:true,glyph:"army");
    }
    private void UnitPane()
    {
        if(_team.Count>1){GroupPanel();return;}
        if(Unit is not {} a){Small(Left,260,"该部队已不在编制内。");Button(Left,320,Pane,47,"查看陆军",()=>Panel("military"));return;}
        var c=Side;
        if(Simulation.Commander(c,a) is {} captain)
        {
            Portrait(captain,Rect(Left,182,61,74));
            RankPips(Left+30,247,captain.Rank);
        }
        else Badge(5,Left+31,214,40);
        HitArea(Rect(Left,182,65,75),"军官档案",()=>OpenStaff(a.Leader),"查看军官、调整隶属、下达限时命令");
        LabelAt(Left+76,187,a.Name,21,Paper,236,_bold);
        Right(End,195,"#"+a.Id,17,Brass,_mono,88);
        Small(Left+76,225,$"{a.Divisions} 师    {K(a.Men)} 人  ·  "+Map[a.At].Name,White,Pane-76);
        void Bar(int top,string name,double value)
        {
            Small(Left,top,name,Muted);
            Meter(Left+85,top+7,228,9,value,value>.5?Green:Red);
            Right(End,top,value.ToString("P0"),15,White,_mono,86);
        }
        Bar(274,"兵力",a.Strength);Bar(305,"组织度",a.Org);Bar(336,"补给",a.Supply);Bar(367,"经验",a.Experience);
        Section(Left,420,Pane,"行动命令",a.Theatre);
        LabelAt(Left,459,Orders.GetValueOrDefault(a.Order,"待命")+(a.Objective>0?"  →  "+AtName(a.Objective):""),17,Gold,Pane,_bold);
        Small(Left,492,a.To>0?"下一站 "+AtName(a.To)+" · 预计 "+Format(a.Arrive):
            a.RestUntil>S.Day?"休整至 "+Format(a.RestUntil):"右键友方地区移动，右键相邻敌占区进攻。",Muted,Pane);
        string[] orderKeys=["move","attack","front","plan","land","priority"];
        string[] words=["移动","进攻","前线集结","进攻计划","两栖登陆","主攻方向"];
        for(int i=0;i<orderKeys.Length;i++)
        {
            string key=orderKeys[i];
            Button(Left+(i%3)*139,537+i/3*48,132,42,words[i],()=>Order(key),"点击后在地图上指定目标",_order==key,size:16);
        }
        Button(Left,654,Pane,46,a.Executing?"暂停计划":"执行计划",a.Order is "plan" or "front"?()=>RunFor("execute "+a.Id):null,"前线与进攻计划需要确认执行",a.Executing,"play");
        Button(Left,718,132,39,"保持阵地",()=>RunFor("hold "+a.Id),"停止行动   H",size:16);
        Button(Left+139,718,132,39,"自动调度",()=>RunFor("auto "+a.Id),"恢复参谋部的调度",size:16);
        Button(Left+278,718,132,39,"拆分",a.Divisions>1?()=>RunFor("split "+a.Id):null,size:16);
        var merge=c.Armies.FirstOrDefault(x=>x!=a && x.At==a.At && x.Type==a.Type && a.Divisions+x.Divisions<=24);
        Button(Left,765,Pane,36,"合并同地同类部队",merge==null?null:()=>RunFor($"merge {a.Id} {merge.Id}"),size:16);
        Button(Left,819,200,38,"定位",()=>CenterOn(a.At),glyph:"target",size:16);
        Button(Left+210,819,200,38,"返回陆军",()=>Panel("military"),glyph:"prev",size:16);
    }

    private void AirNavalPane()
    {
        var c=Side;
        Tabs("空军任务","舰队任务","行动记录");
        if(_tab==2)
        {
            var air=S.Strikes.Where(t=>t.Side==c.Tag || t.Target==c.Tag).ToArray();
            Section(Left,242,Pane,"近期空袭","10 DAYS");
            int first=LimitPage(air.Length,5);
            for(int i=0;i<5&&i+first<air.Length;i++)
            {
                var strike=air[first+i];float y=293+i*71;
                Button(Left,y,Pane,58,$"{Format(strike.Day)}  {Name(strike.Side)} → {AtName(strike.At)}    {strike.Damage:P0}",
                    ()=>CenterOn(strike.At),size:15);
            }
            if(air.Length==0)Small(Left,307,"近十天没有收到相关的轰炸报告。");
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
            KeyValue(410,"可用 / 全部飞机",K(Simulation.ReadyPlanes(c))+" / "+K(c.Aircraft),Green);
            KeyValue(442,"机组 / 场站容量",K(c.Crews)+" / "+K(Simulation.AirCapacity(c)));
            KeyValue(474,"每日训练机组",$"+{Simulation.CrewIntake(c):0.0} 组");
            KeyValue(506,"燃料库存",K(c.Fuel),c.FuelFulfilled<.8?Red:Green);
            HitArea(Rect(Left,405,Pane,128),"空勤能力",null,
                "飞机、合格机组和可用场站按最短缺的一项决定可用数量。\n扩建机场可以提高部署上限和训练规模。");
        }
        else
        {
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

