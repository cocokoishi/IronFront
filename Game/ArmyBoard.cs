using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private int _depotTile,_rosterFilter,_rosterSort;
    private (Vector2 Center,Vector2 Before,float Zoom,float Yaw,float Tilt)? _deskView;
    private void FitDeskMap(string to)
    {
        if(_panel==to || _map==null)return;
        if(_deskView is {} view)
        {
            if(_map.Center==view.Center && _map.Zoom==view.Zoom && _map.Yaw==view.Yaw && _map.Tilt==view.Tilt)
            {
                _map.Center=view.Before;_map.Orient();
            }
            _deskView=null;
        }
        if(to is not ("military" or "diplomacy" or "nation") || WideDesk)return;
        _flight=null;
        var anchor=_map.Unproject(WarTable.ScreenMid);
        var center=_map.Center;
        _map.FramePoint(anchor,new(1095,450),_map.Zoom,_map.Tilt,_map.Yaw);
        _deskView=(_map.Center,center,_map.Zoom,_map.Yaw,_map.Tilt);
    }
    private bool ArmyOpen=>_screen==Screen.Campaign && _panel=="military" && _tab<=2 && !_atlasOnly;
    private int DraftSite=>_depotTile>0 && Game.Controller(_depotTile)==Side?_depotTile:Side.Capital;
    private static string BranchArt(string kind)=>kind switch
        {"armor"=>"armor","motor"=>"motorpool","militia"=>"staff","marines"=>"landing",_=>"infantry"};
    private void UsePattern(string kind,int count,int station=0)
    {
        _tab=1;_page=0;_recruit=kind;_batches=count;
        if(station>0)_depotTile=station;
        _order="";RequestInterface();
    }

    private void ArmyBoard()
    {
        var c=Side;
        var plan=Game.ForcePlan(c);
        Plate(14,104,806,781);
        HitArea(Rect(14,104,806,781),"");
        Casting(22,112,790,54,Iron,true);
        Badge(5,51,139,36);
        LabelAt(80,121,"陆军司令部",22,Paper,157,_bold);
        LabelAt(252,125,$"现役 {c.Divisions} 师   ·   {K(c.Fielded)} 人",17,Bone,233,_bold);
        Right(676,126,$"后备 {K(c.Reserves)} 人",16,Muted,_zh,190);
        Flag(c.Tag,696,124,50,31);
        Button(760,122,39,33,"",()=>Panel(""),"关闭陆军   "+Binding("O","F6"),glyph:"close");
        ArmyPane();
        Box(458,179,1,682,Black);Box(459,179,1,682,Op(Copper,.39f));
        Section(476,182,325,"兵种需求",c.Doctrine+"学说");
        LabelAt(483,216,"兵种",15,Muted,93);
        Right(675,216,"现役",15,Muted,_zh,59);
        Right(732,216,"在训",15,Muted,_zh,59);
        Right(790,216,"目标",15,Muted,_zh,54);
        for(int i=0;i<plan.Arms.Length;i++)
        {
            var arm=plan.Arms[i];
            int gap=arm.Goal-arm.Active-arm.InTraining;
            bool suggested=gap>0 && arm.Kind==plan.Kind;
            float y=242+46*i;
            string tip=$"建议 {arm.Goal} 师，"+(gap>0?$"尚缺 {gap} 师":"已满足需求")+
                $"\n点击在组建栏选用{arm.Name}师，确认训练前不会扣除人力和装备";
            bool hot=HitArea(Rect(476,y,325,43),arm.Name+"师需求",
                ()=>UsePattern(arm.Kind,1),tip);
            Bevel(476,y,325,43,hot?Worn:suggested?Olive.Darkened(.36f):Gun,suggested?Brass:Black);
            ProjectArt(BranchArt(arm.Kind),Rect(481,y+4,35,35));
            LabelAt(525,y+8,arm.Name,16,White,91,_bold);
            Right(675,y+7,$"{arm.Active}",17,Paper,_mono,60);
            Right(732,y+7,arm.InTraining>0?$"+{arm.InTraining}":"—",16,arm.InTraining>0?Blue:Dim,_mono,53);
            Right(790,y+7,$"{arm.Goal}",17,gap>0?Gold:Green,_mono,57);
            Meter(525,y+33,263,5,arm.Goal==0?0:(arm.Active+arm.InTraining)/(double)arm.Goal,Green);
        }

        Bevel(476,480,325,135,Inset,Black,true);
        LabelAt(488,491,"参谋建议",16,Gold,146,_bold);
        Right(789,492,$"补员预留 {K(plan.ManpowerFloor)}",15,Muted,_zh,177);
        Para(488,519,299,plan.Reason,16,Paper,2,2);
        HitArea(Rect(476,480,325,82),"教官与动员",null,plan.Training+"\n教官来自本土待命且补给良好的部队，前线战斗和海外部署会影响可用人数。");
        if(plan.Batch>0)
            Button(486,567,305,38,$"填入建议   {Simulation.UnitName(plan.Kind)} × {plan.Batch} 师",
                ()=>UsePattern(plan.Kind,plan.Batch,plan.At),$"部署地点 {AtName(plan.At)}，仍需确认训练",true,size:16);
        else Button(486,567,305,38,"查看装备缺额",()=>{Panel("industry");_tab=3;},"打开装备库存与补充需求",glyph:"factory",size:16);
        FuelLedger(c,plan.Fuel);
    }

    private void FuelLedger(Country c,ServiceFuel use)
    {
        Section(476,632,325,"每日油耗",$"{use.Total:N1}");
        string[] labels=["陆军","空军","舰队","补给车队","民用"];
        double[] value=[use.Ground,use.Air,use.Fleet,use.Columns,use.Civil];
        Color[] inks=[new("98ab71"),new("b4d3e3"),new("6397bb"),new("d3a758"),new("a39481")];
        float x=478;
        Bevel(476,670,325,15,Black,Line,true);
        for(int i=0;i<value.Length;i++)
        {
            float len=(float)(321*value[i]/Math.Max(.00001,use.Total));
            Box(x,672,len,11,inks[i]);x+=len;
            int left=i%2==0?481:650;
            float y=696+i/2*28;
            Box(left,y+6,10,10,inks[i]);
            LabelAt(left+18,y,labels[i],15,Paper,78);
            Right(left+144,y,$"{value[i]:N1}",15,inks[i],_mono,60);
        }
        if(c.RationDays>0)Right(789,752,$"限行 {c.RationDays} 天",15,Gold);
        Small(478,784,$"现役坦克 {use.Tanks:N0}    军用卡车 {use.Trucks:N0}",Muted,320);
        string tip="未配发车辆不耗油，行军和交火会增加油耗\n"+
            $"当前国内生产 {Simulation.Extraction(c,"oil"):N1}，不含贸易和援助";
        HitArea(Rect(476,632,325,177),"用油明细",null,tip);
        Button(476,818,158,42,"燃料贸易",()=>ToggleDesk("industry",1),tip,glyph:"world",size:16);
        Button(641,818,160,42,"运输调度",()=>OpenSupplies(),glyph:"truck",size:16);
    }

    private void ArmyIndex(Country c)
    {
        string[] filters=["全部","交战","行军","整补","待命"];
        _rosterFilter=Math.Clamp(_rosterFilter,0,filters.Length-1);
        for(int n=0;n<filters.Length;n++)
        {
            int k=n;
            Button(Left+83*n,232,78,32,filters[n],()=>{_rosterFilter=k;_page=0;},
                n==3?"兵力低于 85%、装备不足 80%、组织度不足 40% 或补给低于 55% 的部队":"",
                active:_rosterFilter==k,size:15);
        }
        var units=new List<(Army Group,Engagement? Fight,int Code,bool Needs)>();
        foreach(var u in c.Armies)
        {
            var battle=Game.Encounter(u.Id);
            bool need=u.Strength<.85 || u.Usable<.8 || u.Org<.40 || u.Supply<.55;
            int state=battle!=null?1:u.To!=0 || u.Route.Count>0?2:u.RestUntil>S.Day?3:4;
            if(_rosterFilter==3?!(need || state==3):_rosterFilter!=0 && state!=_rosterFilter)continue;
            units.Add((u,battle,state,need));
        }
        string[] sort=["按军号","低组织度优先","低补给优先","缺编优先"];
        if(_rosterSort>0)
        {
            double Weight(Army a)=>_rosterSort==1?a.Org:_rosterSort==2?a.Supply:a.Strength;
            units=units.OrderBy(u=>Weight(u.Group)).ThenBy(u=>u.Group.Id).ToList();
        }
        Small(Left,276,$"{units.Count} 支部队   ·   {units.Sum(u=>u.Group.Divisions)} 师",Paper,203);
        Button(Left+218,270,192,32,sort[_rosterSort],()=>{_rosterSort=(_rosterSort+1)%4;_page=0;},
            "切换排序，右键恢复军号顺序",glyph:"list",size:15,secondary:()=>{_rosterSort=_page=0;});

        int first=LimitPage(units.Count,7);
        if(units.Count==0)CenterText(Left,386,Pane,"没有符合条件的部队",17,Muted);
        for(int i=0;i<7 && first+i<units.Count;i++)
        {
            var (a,battle,code,needs)=units[first+i];
            int y=310+i*72;
            string tip=$"#{a.Id}   {a.Name}   {a.ModelName}\n组织度 {a.Org:P0}   兵力 {a.Strength:P0}   装备 {a.Kit:P0}   补给 {a.Supply:P0}"+
                "\n点击选中，右键定位"+(battle!=null?"。点击交战按钮直接进入战斗":"");
            bool hot=HitArea(Rect(Left,y,Pane,68),a.Name,()=>{if(Player==null)CenterOn(a.At);else SelectArmy(a.Id,true);},tip,()=>CenterOn(a.At));
            Bevel(Left,y,Pane,68,hot?Worn:Gun,hot?Gold:Black);
            Box(Left+1,y+1,4,66,Ribbon(a.Leader));
            var leader=Simulation.Commander(c,a);
            if(leader!=null)Portrait(leader,Rect(Left+8,y+4,49,59));
            else Badge(5,Left+33,y+33,37);
            UnitMark(a.Type,Left+78,y+16,21,Paper);
            LabelAt(Left+99,y+3,a.Name,16,Paper,149,_bold);
            Right(Left+315,y+4,$"{a.Divisions} 师",16,White,_bold,66);
            string where=a.Convoy is {} lift?Game.MaritimeName(lift.Zone)+" → "+AtName(a.To):AtName(a.At)+(a.To>0?" → "+AtName(a.To):"   ·   "+Orders.GetValueOrDefault(a.Order,a.Order));
            Small(Left+69,y+28,where,Muted,246);
            Meter(Left+69,y+53,111,6,a.Org,a.Org<.31?Red:Green);
            Meter(Left+185,y+53,125,6,a.Strength,Gold);
            if(battle!=null)
                Button(Left+320,y+12,82,43,"交战",()=>BattleView(battle.Id),ContactHint(battle),
                    active:true,accent:Rust.Darkened(.19f),size:15);
            else
            {
                LabelAt(Left+327,y+6,filters[code],15,needs?Gold:Muted,82);
                Right(End-10,y+30,$"补给 {a.Supply:P0}",14,a.Supply<.5?Red:Green,_zh,86);
                Meter(Left+320,y+53,82,6,a.Supply,a.Supply<.5?Red:Blue);
            }
        }
        PageControls(units.Count,7);
    }
}
