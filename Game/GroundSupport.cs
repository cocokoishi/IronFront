using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private bool _showSupport;
    private int _supportTab,_supportPage,_supportChoice;
    private string _sortieOrder="support";

    private void OpenSupport(int tab=0)
    {
        _showLine=false;_showSupport=true;
        _supportTab=tab;_supportPage=_supportChoice=0;_sortieOrder="support";
        RequestInterface();
    }

    private void SupportDesk(Engagement e,bool forecast)
    {
        if(!_showSupport)return;
        HitArea(LinePanel,"空地协同");
        Plate(554,102,756,783);
        Casting(562,110,740,50,Iron);
        Badge(5,592,135,35);
        LabelAt(618,116,_supportTab==3?"撤退与追击":"空地协同",22,Bone,164,_bold);
        string time=forecast?"按当前部署估算":e.Active?"上次交火  "+Format(e.Last):"结案  "+Format(e.Finish);
        Right(1245,121,$"{AtName(e.To)}   /   {time}",16,Gold,_bold,457);
        Button(1258,118,35,34,"",()=>_showSupport=false,"收起空地战报   Esc",glyph:"close");
        bool canOrder=(Player?.Tag==e.Attacker || Player?.Tag==e.Defender) && e.Active;
        if(!canOrder && _supportTab==2)_supportTab=0;
        Button(572,171,173,40,"航空战况",()=>OpenSupport(),"查看两方有效出动、拦截与近距支援",_supportTab==0,"air",16);
        Button(753,171,173,40,"装备损耗",()=>OpenSupport(1),"查看武器、坦克和卡车损失",_supportTab==1,"truck",16);
        Button(934,171,173,40,"指派联队",canOrder?()=>OpenSupport(2):null,
            canOrder?"就近派出航空联队支援本战场":"只有直接交战双方可以指派",_supportTab==2,"target",16);
        Button(1115,171,176,40,"撤退追击",forecast?null:()=>OpenSupport(3),
            "守军可选择陆路或港口，交战结束后核对行军、追击与俘虏",_supportTab==3,"prev",16);
        if(!forecast && _supportTab==3){RetreatBoard(e);return;}
        if(_supportTab==2){RequestSupport(e,forecast);return;}
        if(_supportTab==1){BattleEquipment(e,forecast);return;}
        var a=e.Assault.Aviation;var b=e.Garrison.Aviation;
        double all=e.Assault.AirPower+e.Garrison.AirPower;
        double share=all>0?e.Assault.AirPower/all:.5;
        Picture(5,Rect(572,222,719,100));
        Box(572,222,719,100,Op(Black,.57f));
        Flag(e.Attacker,588,235,47,29);
        Flag(e.Defender,1227,235,47,29);
        LabelAt(648,237,Name(e.Attacker),18,White,163,_bold,outline:2);
        Right(1214,237,Name(e.Defender),18,White,_bold,161);
        CenterText(822,235,219,all<1?"暂无出动":"本地制空力量",17,Bone,_bold,2);
        Meter(598,287,665,13,1,DefenseInk);
        if(all>0)Box(599,288,663*(float)share,11,AttackInk);
        else Box(599,288,663,11,Steel);
        Box(598+663*(float)share,284,2,19,White);
        CenterText(748,278,372,all>0?$"{e.Assault.AirPower:N0}    /    {e.Garrison.AirPower:N0}":"—",16,White,_mono,3);
        void Compare(int row,string label,string x,string y,string note,Color? tint=null)
        {
            int top=332+row*30;
            bool over=HitArea(Rect(572,top,719,30),label,null,note);
            Box(572,top,719,29,over?Worn:row%2==0?Inset:Op(Black,.27f));
            CenterText(579,top+3,226,x,16,tint??Paper,_bold);
            CenterText(814,top+3,234,label,15,Muted);
            CenterText(1052,top+3,230,y,16,tint??Paper,_bold);
        }
        Compare(0,"实际可用架次",$"{a.Sorties:N1}",$"{b.Sorties:N1}","扣除航程、油料和天气的限制后，在各场战斗间分摊。");
        Compare(1,"地面支援 / 接敌",$"{a.Support:N1}   /   {a.OnTarget:N1}",$"{b.Support:N1}   /   {b.OnTarget:N1}",
            "左边为专门执行支援的架次，右边为通过拦截、发现并攻击地面目标的架次。",Gold);
        Compare(2,"火力修正",$"+{e.Assault.Air-1:P1}",$"+{e.Garrison.Air-1:P1}","制空优势和对地支援可以改善地面部队有效火力。",Green);
        Compare(3,"受阻架次",$"{a.Disrupted:N1}",$"{b.Disrupted:N1}","受对方战机、防空炮和雷达压制，未能完成攻击的支援架次。");
        Compare(4,forecast?"预计损机":"损失飞机",$"{a.Airframes:0.00}",$"{b.Airframes:0.00}","按飞机当量累计，保留小数计算实际可用飞机和机组。",Red);
        Compare(5,"出动燃料",$"{a.Fuel:0.00}",$"{b.Fuel:0.00}","已记入空军的每日耗油，不再重复扣减。");
        Compare(6,"对地造成伤亡",forecast?"—":$"{a.GroundLoss:N0} 人",forecast?"—":$"{b.GroundLoss:N0} 人",
            "这是这次交火中由飞机直接造成的敌军伤亡，已计入对方的总损失。");
        Section(572,555,719,"参战机场",forecast?"预计分派":"上次交火");
        var lines=a.Flights.Select(f=>(tag:e.Attacker,f)).Concat(b.Flights.Select(f=>(tag:e.Defender,f)))
            .OrderByDescending(p=>p.f.Sorties).ToArray();
        int first=Math.Clamp(_supportPage,0,Math.Max(0,(lines.Length-1)/4));
        _supportPage=first;
        for(int n=0;n<4 && first*4+n<lines.Length;n++)
        {
            var (tag,f)=lines[first*4+n];
            var c=Game.C(tag);
            bool visible=Player==null || !S.Fog || Game.Allies(c,Side) || f.Base>0 && Game.InSight(Side,c,f.Base);
            float y=594+n*45;
            bool hot=HitArea(Rect(572,y,719,41),"航空兵 "+n,visible && f.Base!=0?()=>{_showSupport=false;CenterOn(f.Base);}:null,
                !visible?"尚未发现这处敌方基地":f.Base==0?"舰载飞机":"定位机场  ·  "+AtName(f.Base));
            Bevel(572,y,719,41,hot?Worn:Gun,Black);
            Flag(tag,585,y+9,37,23);
            LabelAt(635,y+8,!visible?"位置不详":f.Base==0?"航母":AtName(f.Base),16,Paper,161,_bold);
            LabelAt(801,y+9,!visible?"敌机":f.Wing>0?$"第 {f.Wing} 联队":"统一调度",15,Muted,122);
            LabelAt(935,y+8,MissionLabel(f.Mission),16,Bone,68);
            Right(1135,y+8,$"{f.Sorties:N1} 架次",16,Paper,_bold,127);
            Right(1276,y+8,$"损失 {f.Lost:N2}",15,Red,_zh,133);
        }
        if(lines.Length==0)
        {
            CenterText(578,635,704,"暂无飞机在此执行制空或近距支援。",18,Paper,_bold);
            CenterText(578,679,704,canOrder?"点「指派联队」查看半径内的机场、飞机及可用机组。":"部队须有可用基地、机组、飞机和燃料。",16,Muted);
        }
        if(lines.Length>4)Pager(573,776,717,first,lines.Length,4,n=>_supportPage=n);
        Small(578,827,"天气  "+e.Weather+"    可飞比例 "+a.Weather.ToString("P0")+"    作战正面 "+e.Width,Muted,462);
        Button(1066,816,224,44,"返回战场",()=>_showSupport=false,glyph:"prev",size:16);
    }

    private void BattleEquipment(Engagement e,bool forecast)
    {
        var red=e.Troops.Where(u=>u.Role!="defend").Aggregate(default(GearLoss),(all,u)=>all+u.Materiel);
        var blue=e.Troops.Where(u=>u.Role=="defend").Aggregate(default(GearLoss),(all,u)=>all+u.Materiel);
        void Column(int x,string tag,GearLoss last,GearLoss total,Color tone,double dead)
        {
            Bevel(x,224,355,308,Inset,Black);
            Box(x+2,226,351,3,tone);
            Flag(tag,x+14,242,44,27);
            LabelAt(x+72,241,Name(tag),18,White,150,_bold);
            Right(x+337,245,dead.ToString("N0")+" 人伤亡",15,Red,_bold,126);
            Small(x+16,289,"装备",Muted,93);
            Right(x+210,289,e.Pending!=null?"今日累计":"上次交火",15,Muted);
            Right(x+336,289,"本次战斗累计",15,Gold);
            Rule(x+11,319,333);
            void Row(int y,string icon,string label,double n,double sum)
            {
                Icon(icon,x+25,y+12,19,Brass);
                LabelAt(x+49,y,label,16,Bone,80);
                Right(x+210,y,forecast?"—":n.ToString("N1"),16,Paper,_mono,95);
                Right(x+336,y,forecast?"—":sum.ToString("N1"),16,Gold,_mono,116);
            }
            Row(338,"army","武器",last.Guns,total.Guns);
            Row(383,"target","坦克",last.Tanks,total.Tanks);
            Row(428,"truck","卡车",last.Trucks,total.Trucks);
            bool att=tag==e.Attacker;
            var air=att?e.Assault.Aviation:e.Garrison.Aviation;
            Row(473,"air","飞机",e.Pending==null?air.Airframes:0,e.DailyLog.Sum(d=>(att?d.AirA:d.AirB)?.Lost??0));
        }
        Column(572,e.Attacker,e.Pending?.GearA??e.Assault.Materiel,red,AttackInk,e.LossA);
        Column(936,e.Defender,e.Pending?.GearB??e.Garrison.Materiel,blue,DefenseInk,e.LossB);
        Section(572,551,719,"各军战损","战斗累计");
        var records=e.Troops.OrderByDescending(t=>t.Loss).ToArray();
        int first=Math.Clamp(_supportPage,0,Math.Max(0,(records.Length-1)/4));
        _supportPage=first;
        for(int i=0;i<4 && first*4+i<records.Length;i++)
        {
            var t=records[first*4+i];
            int y=589+i*43;
            bool hot=HitArea(Rect(572,y,719,39),"核对 "+t.Name,()=>InspectLine(e,t),
                "点击查看部队轮换和各师伤亡。装备按军统计。");
            Bevel(572,y,719,39,hot?Worn:Gun,Black);
            Flag(t.Tag,585,y+8,38,23);
            LabelAt(635,y+7,t.Name,16,Paper,190,_bold);
            Right(923,y+8,t.Loss.ToString("N0")+" 人",15,Red,_bold,99);
            Right(1276,y+8,forecast?"尚未交火":t.Materiel.Text,15,Bone,_zh,336);
        }
        if(records.Length>4)Pager(572,762,719,first,records.Length,4,n=>_supportPage=n);
        Para(578,808,689,forecast?"战前评估不会扣减装备。交火后再来核对损失。":
            "统计交火时从部队扣除的装备，保留小数用于后续补充。不含撤退遗弃、运输途中和后方仓库的损失。旧存档从首次记录时起计。",15,Muted,2);
    }

    private sealed record SupportOption(int Home,int Number,int Strength,int Ready,string Current,int Target,int Distance);
    private void RequestSupport(Engagement e,bool forecast)
    {
        int tile=e.To;
        int radius=Simulation.Reach(Side,_sortieOrder);
        var groups=Game.AirGroups(Side);
        int free=(int)Math.Max(0,Math.Min(Side.Crews,Side.Aircraft)-Side.Wings.Sum(w=>w.Size));
        var options=new List<SupportOption>();
        foreach(var wing in Side.Wings)
        {
            int distance=(int)Math.Ceiling(Distance(wing.Home,tile));
            if(distance>radius)continue;
            int n=(int)groups.FirstOrDefault(g=>g.Wing==wing.Id).Planes;
            if(n>0)options.Add(new(wing.Home,wing.Id,n,wing.Ready,wing.Mission,wing.Target,distance));
        }
        if(free>=10 && Side.Wings.Count<48)
        foreach(var station in Game.AirBases(Side))
        {
            int n=Math.Min(100,Math.Min(free,station.Capacity-station.Assigned));
            int km=(int)Math.Ceiling(Distance(station.At,tile));
            if(n>=10 && km<=radius)options.Add(new(station.At,0,n,S.Day+2,"reserve",0,km));
        }
        options=options.OrderBy(p=>p.Number==0?1:p.Current=="reserve"?0:2).ThenBy(p=>p.Distance).ToList();
        Picture(5,Rect(572,224,719,96));
        Box(572,224,719,96,Op(Black,.56f));
        LabelAt(591,237,"目标    "+AtName(tile),21,Bone,341,_bold,outline:2);
        Right(1270,241,"任务半径 "+radius+" 千米",16,Paper,_bold,299);
        LabelAt(591,278,$"可用燃料 {Side.Fuel:N0}    未编入联队 {free:N0} 架    战区天气 {e.Weather}",16,White,679,_bold,outline:2);
        void Mission(string command){_sortieOrder=command;_supportPage=_supportChoice=0;}
        Button(572,332,354,41,"近距支援",()=>Mission("support"),
            "在目标附近对地攻击，地面防空和敌机都会降低接敌架次",_sortieOrder=="support","army",17);
        Button(937,332,354,41,"争夺制空",()=>Mission("superiority"),
            "拦截敌机，掩护己方部队。制空机不参与对地攻击。",_sortieOrder=="superiority","air",17);
        Section(572,387,719,"选择可用联队或基地",options.Count+" 项");
        _supportChoice=Math.Clamp(_supportChoice,0,Math.Max(0,options.Count-1));
        _supportPage=Math.Clamp(_supportPage,0,Math.Max(0,(options.Count-1)/4));
        for(int i=0;i<4 && _supportPage*4+i<options.Count;i++)
        {
            int index=_supportPage*4+i,y=425+i*59;
            var row=options[index];bool selected=_supportChoice==index;
            bool hot=HitArea(Rect(572,y,719,54),"支援机场 "+AtName(row.Home),()=>_supportChoice=index,
                row.Number==0?"新建联队要准备两天，占用机位、飞机和受训机组。":"改派会覆盖这个联队当前的任务和目标。");
            Bevel(572,y,719,54,selected?Olive:hot?Worn:Gun,selected?Brass:Black);
            Icon("air",599,y+27,25,selected?Gold:Brass);
            LabelAt(625,y+4,AtName(row.Home),16,Paper,217,_bold);
            Small(625,y+27,"距目标 "+row.Distance+" 千米",Muted,200);
            string title=row.Number==0?"新建联队":$"第 {row.Number} 联队";
            LabelAt(861,y+4,title,16,Bone,215,_bold);
            Small(861,y+27,row.Number==0?"从统调飞机中抽调":MissionLabel(row.Current)+(row.Target==0?"":"   "+AtName(row.Target)),Muted,248);
            Right(1275,y+4,row.Strength+" 架",17,Gold,_bold,140);
            Right(1275,y+28,row.Ready<=S.Day?"已就绪":Format(row.Ready)+" 可用",14,Muted,_zh,171);
        }
        if(options.Count==0)
        {
            CenterText(581,484,700,"任务半径内没有可调派的航空联队",18,Paper,_bold);
            CenterText(581,522,700,free<10?"未分配的飞机或机组不足，检查现有联队是否需要转场。":
                "请检查己方机场机位、距离、跑道完整度和联队上限。",16,Muted);
        }
        if(options.Count>4)Pager(572,666,719,_supportPage,options.Count,4,n=>{_supportPage=n;_supportChoice=n*4;});
        var selectedBase=options.ElementAtOrDefault(_supportChoice);
        bool same=selectedBase!=null && selectedBase.Target==tile && selectedBase.Current==_sortieOrder;
        string note=selectedBase==null?"可在海空指挥部组织转场或建设机场。":same?"这个联队已经承担当前任务。":
            $"从{AtName(selectedBase.Home)}调派 {selectedBase.Strength} 架，执行{MissionLabel(_sortieOrder)}。"+
            (selectedBase.Number==0?"新建联队需要两天准备。":"将替换该联队原有指令。")+
            "任务持续至重新指派，邻近战斗会分摊架次。";
        Para(578,718,708,note,16,Bone,3);
        Button(572,812,272,48,"返回战况",()=>OpenSupport(),glyph:"prev",size:17);
        Button(858,812,433,48,selectedBase?.Number==0?"建立联队并派出":"确认指派",same || selectedBase==null?null:()=>
        {
            string command=selectedBase.Number==0?$"wing create {selectedBase.Home} {selectedBase.Strength}":$"wing task {selectedBase.Number}";
            if(!Send($"{command} {_sortieOrder} {tile}").Ok)return;
            if(forecast && Game.Estimate(Side,_team.ToArray(),tile,out var updated).Ok)_projection=updated;
            OpenSupport();
        },active:!same && selectedBase!=null,glyph:"air",size:17);
    }
}
