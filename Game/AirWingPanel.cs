using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private static readonly string[] Missions=["支援","制空","轰炸","待命","侦察"];
    private int _homeField,_sortieTarget,_wingSize=100,_wingNumber;
    private string _mission="support";
    private int _beforeAirMap;
    private bool AirDeskOpen=>_panel=="fleet" && _tab==5;
    private static string MissionLabel(string mission)=>Missions[Math.Max(0,Array.IndexOf(Simulation.AirOrders,mission))];

    private void OpenAirDesk(int site=0)
    {
        if(_map.Mode!=6)_beforeAirMap=_map.Mode;
        if(_panel!="fleet")Panel("fleet");
        _tab=5;_page=0;_order="";
        int id=site>0?site:Side.Capital;
        _homeField=Game.RunwayCapacity(Side,id)>0?id:Game.AirBases(Side).OrderByDescending(a=>a.Capacity).FirstOrDefault().At;
        _wingNumber=_sortieTarget=0;_mission="support";_wingSize=100;
        SetMode(6);
        if(_homeField>0)_map.Focus(_homeField,Math.Clamp(_map.Zoom,1.38f,2.36f),new Vector2(869,437));
    }

    private void WingSelection(AirWing? wing)
    {
        _wingNumber=wing?.Id??0;_sortieTarget=wing?.Target??0;
        _mission=wing?.Mission??"support";_homeField=wing?.Home??_homeField;
        _wingSize=wing?.Size??100;_order="";
        _map.Invalidate();RequestRedraw();
    }

    private void AviationPoint(int tile)
    {
        if(_order=="airgoal")
        {
            if(_homeField<=0 || Distance(_homeField,tile)>Simulation.Reach(Side,_mission))
            {
                Notify("目标超出作战半径，请更换靠近目标的机场",true);return;
            }
            _sortieTarget=tile;
        }
        else if(_order=="rebasewing")
        {
            if(!Send($"wing rebase {_wingNumber} {tile}").Ok)return;
            WingSelection(Side.Wings.Find(w=>w.Id==_wingNumber));
        }
        else
        {
            if(Game.RunwayCapacity(Side,tile)<=0){Notify("这里没有本国可用机场",true);return;}
            _homeField=tile;WingSelection(null);
        }
        _order="";_map.Selected=tile;_map.Invalidate();RequestRedraw();
    }
    private void IssueWing()
    {
        string goal=_mission=="reserve" || _sortieTarget==0?"":" "+_sortieTarget;
        bool create=_wingNumber==0;
        string cmd=create?$"wing create {_homeField} {_wingSize} {_mission}":$"wing task {_wingNumber} {_mission}";
        if(!Send(cmd+goal).Ok)return;
        WingSelection(create?Side.Wings.Last():Side.Wings.Find(w=>w.Id==_wingNumber));
        _page=Math.Max(0,Side.Wings.FindIndex(w=>w.Id==_wingNumber)/3);
    }

    private void WingsPane()
    {
        var c=Side;
        var selected=c.Wings.Find(w=>w.Id==_wingNumber);
        if(_wingNumber!=0 && selected==null)WingSelection(null);
        if(selected!=null && selected.Home!=_homeField)WingSelection(selected);
        if(_homeField<=0 || Game.RunwayCapacity(c,_homeField)==0)
            _homeField=Game.AirBases(c).OrderByDescending(b=>b.Capacity).FirstOrDefault().At;
        int place=_homeField;
        Button(Left,180,202,39,"返回空军任务",()=>{_tab=_page=0;_order="";SetMode(_beforeAirMap);},
            "恢复原来的地图模式",glyph:"prev",size:16);
        Button(End-202,180,202,39,"新建联队",()=>WingSelection(null),active:selected==null,glyph:"plus",size:16);
        Section(Left,242,Pane,selected==null?"新建独立联队":$"第 {selected.Id} 航空联队",selected!=null && selected.Ready>S.Day?
            "就绪  "+Format(selected.Ready):$"可用机组 {(int)c.Crews:N0}");
        int room=place==0?0:Game.AvailableRoom(c,place);
        bool choose=selected==null;
        Button(Left,284,277,43,place==0?"无可用机场":AtName(place)+"   ·   余 "+room+" 机位",place>0?()=>CenterOn(place):null,
            "定位联队基地。空闲机位优先保障独立联队。",glyph:"target",size:16);
        string action=choose?"wingbase":"rebasewing";
        Button(End-126,284,126,43,choose?"选择机场":"转场",Player==null?null:()=>Order(action),
            choose?"点击地图上的蓝色机场标志":"选择另一座机场。转场消耗燃油，途中不能执行任务。",_order==action,size:16);
        if(choose)
        {
            int usable=(int)Math.Max(0,Math.Min(c.Aircraft,c.Crews)-c.Wings.Sum(w=>w.Size));
            int maximum=Math.Max(0,Math.Min(1000,Math.Min(usable,room)));
            Button(Left,341,45,38,"",_wingSize>10?()=>_wingSize=Math.Max(10,_wingSize-(_wingSize<=50?10:50)):null,"减少飞机",glyph:"minus");
            CenterText(Left+51,349,249,$"{_wingSize} 架   /   可编 {maximum}",17,_wingSize>maximum?Red:Paper,_bold);
            Button(End-100,341,45,38,"",_wingSize<maximum?()=>_wingSize=Math.Min(maximum,_wingSize+(_wingSize<50?10:50)):null,"增加飞机",glyph:"plus");
            Button(End-48,341,48,38,"满",maximum>=10?()=>_wingSize=maximum:null,"按机场、现有飞机和机组取可编上限",size:16);
        }
        else
        {
            var group=Game.AirGroups(c).FirstOrDefault(a=>a.Wing==_wingNumber);
            KeyValue(347,$"配属 {selected!.Size} 架",$"现有 {group.Planes:0} 架   ·   损失 {selected.Losses:0}");
        }
        for(int k=0;k<Simulation.AirOrders.Length;k++)
        {
            string mission=Simulation.AirOrders[k];
            int range=Simulation.Reach(c,mission);
            Button(Left+k*83,397,78,38,Missions[k],()=>
            {
                _mission=mission;
                if(_sortieTarget>0 && (mission=="reserve" || Distance(_homeField,_sortieTarget)>range))_sortieTarget=0;
                _map.Invalidate();RequestRedraw();
            },mission=="recon"?$"每四天侦察敌方阵地，报告保留两周。半径 {range} 千米":range==0?"保留机位并停止出动":$"作战半径 {range} 千米",_mission==mission,size:16);
        }
        string where=_sortieTarget>0?$"{AtName(_sortieTarget)}  ·  {Distance(place,_sortieTarget):0} 千米":
            _mission=="reserve"?"停止出动":$"地图指定目标    {Simulation.Reach(c,_mission)} 千米";
        Button(Left,448,323,42,where,place==0 || _mission=="reserve"?null:()=>Order("airgoal"),
            _mission=="recon"?"侦察敌方控制地块。留空时由参谋部选择战线目标。":"默认在航程内自动分配。指定目标后，只覆盖其周围 220 千米。",_order=="airgoal","target",16);
        Button(End-80,448,80,42,"清除",_sortieTarget>0?()=>{_sortieTarget=0;_map.Invalidate();}:null,"恢复本地自动选区",size:15);
        Button(Left,506,choose?Pane:274,45,choose?"组建并部署":"下达联队任务",place>0 && Player!=null?IssueWing:null,
            "新编联队两天后就绪，修改任务不额外收费",true,"air",17);
        if(selected!=null)Button(End-128,506,128,45,"撤销编制",Player==null?null:()=>
        {
            if(Send("wing disband "+selected.Id).Ok)WingSelection(null);
        },"飞机与机组交回全国统一调度",size:15);
        Section(Left,578,265,"独立联队",$"{c.Wings.Count}   /   48");
        Button(Left+278,565,132,40,"航报 "+c.Reports.Count,()=>PhotoDesk(),"查看过去十四天的航空侦察报告",
            c.Reports.Count>0,"eye",16);
        if(c.Wings.Count==0)
            Para(Left,636,Pane,"目前由参谋部调度全部机群。先选机场，调整数量和任务，再点击「组建并部署」。机场周围的虚线表示所选任务的最大航程。",16,Muted,5);
        var forces=Game.AirGroups(c);
        int first=LimitPage(c.Wings.Count,3);
        for(int k=0;k<3 && first+k<c.Wings.Count;k++)
        {
            var wing=c.Wings[first+k];int y=620+k*66;
            var group=forces.First(t=>t.Wing==wing.Id);
            bool hot=HitArea(Rect(Left,y,Pane,59),"联队 "+wing.Id,()=>{WingSelection(wing);CenterOn(wing.Home);},
                $"查看联队 #{wing.Id}    {MissionLabel(wing.Mission)}   ·  {group.Range} 千米");
            Bevel(Left,y,Pane,59,_wingNumber==wing.Id?Olive:hot?Steel:Gun,_wingNumber==wing.Id?Brass:Line);
            ProjectArt(wing.Mission switch{"support"=>"closeair","bomb"=>"bomber",_=>"fighter"},Rect(Left+6,y+5,49,49));
            LabelAt(Left+63,y+4,$"#{wing.Id}  {AtName(wing.Home)}   ·   {MissionLabel(wing.Mission)}",17,Paper,218,_bold);
            Small(Left+63,y+31,wing.Target==0?"本地调度":"目标 "+AtName(wing.Target),Muted,220);
            Right(End-11,y+15,wing.Ready>S.Day?"整备中":$"{group.Planes:0} / {wing.Size} 架",15,wing.Ready>S.Day?Gold:Green,_zh,135);
        }
        PageControls(c.Wings.Count,3);
    }

    private void AirChart()
    {
        var c=Side;
        int site=Game.RunwayCapacity(c,_homeField)>0?_homeField:c.Capital;
        int range=Simulation.Reach(c,_mission);
        var bright=new Color("83d1e4");
        if(_tab==6 && _panel=="fleet"){PhotoChart();return;}
        if(AirDeskOpen && range>0)
        {
            var start=Map[site];
            var points=new Vector2[97];
            for(int n=0;n<=96;n++)
            {
                double angle=n*Math.Tau/96;
                double lat=start.Latitude+range*Math.Sin(angle)/111.2;
                double lon=start.Longitude+range*Math.Cos(angle)/(111.2*Math.Max(.05,Math.Cos((start.Latitude+lat)*Math.PI/360)));
                points[n]=Geo((float)lon,(float)lat);
                if(n%2==0 || n==0 || points[n-1].DistanceTo(points[n])>800)continue;
                _pen.DrawLine(points[n-1],points[n],Op(Black,.7f),4,true);
                _pen.DrawLine(points[n-1],points[n],bright,2,true);
            }
        }
        foreach(var group in c.Wings)
        {
            if(group.Target==0 || group.Id==_wingNumber && AirDeskOpen)continue;
            Arrow(_map.Project(group.Home),_map.Project(group.Target),Op(bright,.77f),true);
        }
        if(AirDeskOpen && _sortieTarget>0)
        {
            var target=_map.Project(_sortieTarget);
            Arrow(_map.Project(site),target,Gold,true);Ring(target.X,target.Y,19,Gold,2.4f);
        }
        if(_map.Zoom<.52f)return;
        var pins=new List<Rect2>();
        foreach(var b in Game.AirBases(c).OrderByDescending(b=>b.At==site).ThenByDescending(b=>b.Assigned).ThenByDescending(b=>b.Capacity))
        {
            Vector2 pt=_map.Project(b.At);
            if(!VisibleMap.HasPoint(pt))continue;
            float width=_map.Zoom>=1.18f || b.At==site?82:32;
            var box=Rect(pt.X-width*.5f,pt.Y-15,width,30);
            if(pins.Any(r=>r.Intersects(box.Grow(3))))continue;
            pins.Add(box);_labels.Add(box);
            bool selected=site==b.At;
            Color mark=selected?Gold:bright;
            bool hot=HitArea(box,"机场 "+AtName(b.At),()=>
            {
                if(_order!=""){Select(b.At);return;}
                if(!AirDeskOpen)OpenAirDesk(b.At);else AviationPoint(b.At);
            },$"{AtName(b.At)}   /   机位 {b.Capacity}\n独立联队 {b.Assigned}   可用飞机 {b.Ready:0} 架\n点击选择机场",tile:b.At);
            Bevel(box.Position.X,box.Position.Y,width,30,selected?Olive:hot?Steel:Inset,mark);
            Icon("air",box.Position.X+16,pt.Y,18,mark);
            if(width>50)Right(box.End.X-7,pt.Y-9,$"{b.Ready:0}",15,White,_mono,47);
            if(_map.Zoom>2 || b.At==c.GovernmentAt || b.At==site)
            {
                string title=AtName(b.At);
                float size=Math.Min(166,Measure(_bold,15,title)+8);
                var place=Rect(pt.X-size/2,pt.Y+16,size,22);
                if(Reserve(place))CenterText(place.Position.X,place.Position.Y,size,title,15,selected?Gold:White,_bold,3);
            }
        }
    }
}
