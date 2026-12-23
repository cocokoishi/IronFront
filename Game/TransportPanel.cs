using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private int _tripUnit,_beforeConvoys;
    private bool _followVessel;
    private void TrackConvoy()
    {
        if(!PassageOpen || _map.Mode!=WarTable.NavalMode){_followVessel=false;return;}
        PassageTable();
        if(!_followVessel || _flight!=null)return;
        if(_aboard?.Convoy is not {} passage){_followVessel=false;return;}
        var at=passage.Position(_aboard,S.Day+Math.Min(.999,_ticks));
        var pos=_map.Project((float)at.X,(float)at.Y,0);
        var anchor=new Vector2(908,445);
        if(pos.DistanceSquaredTo(anchor)<.05f)return;
        _map.FramePoint(new((float)at.X,(float)at.Y),anchor,_map.Zoom,_map.Tilt,_map.Yaw);
    }
    private bool PassageOpen=>_screen==Screen.Campaign && _panel=="fleet" && _tab==7 && !_atlasOnly;
    private (GameState? State,string Side,int Day,int Revision) _tripStamp;
    private PassageReport[] _passages=[];
    private PassageReport? _trip;
    private SeaCourse? _course;
    private Army? _aboard;

    private void PassageTable()
    {
        var key=(S,Side.Tag,S.Day,S.Revision);
        if(key!=_tripStamp)
        {
            _tripStamp=key;
            _passages=Game.TroopPassages(Side).OrderByDescending(p=>p.AtSea).ThenBy(p=>p.Arrival).ThenBy(p=>p.Id).ToArray();
            _trip=null;
        }
        if(_trip!=null && _trip.Id==_tripUnit)return;
        _trip=_passages.FirstOrDefault(p=>p.Id==_tripUnit)??_passages.FirstOrDefault();
        _tripUnit=_trip?.Id??0;_course=null;_aboard=null;
        if(_trip==null || _trip.Route.Length==0)return;
        _aboard=Side.Armies.Find(a=>a.Id==_trip.Id);
        _course=_aboard?.Convoy is {} lift?lift.Course(_aboard):new(_trip.From,_trip.To,_trip.Route);
    }
    private void ShippingDesk(int unit=0,bool zoom=false)
    {
        if(_map.Mode!=WarTable.NavalMode)_beforeConvoys=_map.Mode;
        if(_panel!="fleet")Panel("fleet");
        _tab=7;_order="";_page=0;_tripUnit=unit;_tripStamp=default;
        SetMode(WarTable.NavalMode);
        PassageTable();
        if(_trip!=null)_page=Array.IndexOf(_passages,_trip)/3;
        FramePassage(zoom);
    }
    private void FramePassage(bool follow=false)
    {
        _followVessel=follow && _trip?.AtSea==true;
        if(_course==null || _trip==null)return;
        _flight=null;
        var points=_course.Points;
        double x=points.Min(p=>p.X),y=points.Min(p=>p.Y);
        double dx=points.Max(p=>p.X)-x,dy=points.Max(p=>p.Y)-y;
        if(follow || dx>Width*.61)
        {
            var current=_aboard?.Convoy?.Position(_aboard,S.Day+_ticks)??_course.Position(.02);
            // Fit the convoy, not an entire sea, when tracking a short
            // channel crossing. Its models are scaled to the local fairway.
            float coast=1-Mathf.SmoothStep(120,640,(float)_course.Length);
            float zoom=follow?Mathf.Lerp(5.75f,14.7f,coast):1.2f;
            _map.FramePoint(new((float)current.X,(float)current.Y),new(901,447),zoom,follow?40:68,follow?-18:0);
        }
        else
        {
            float scale=(float)Math.Clamp(Math.Min(751/Math.Max(dx,1),413/Math.Max(dy,1)),.245,2.4);
            _map.FramePoint(new((float)(x+dx*.5),(float)(y+dy*.5)),new(901,457),scale,72,0);
        }
        RequestRedraw();
    }

    private void PassagePane()
    {
        PassageTable();
        var c=Side;
        void BackTo(int tab)
        {
            _tab=tab;_page=0;_order="";
            if(_map.Mode==WarTable.NavalMode)SetMode(_beforeConvoys);
        }
        Button(Left,179,146,38,"返回舰队",()=>BackTo(1),glyph:"prev",size:16);
        Button(Left+153,179,120,38,"海上封锁",()=>BackTo(3),size:16);
        Button(Left+280,179,130,38,"两栖登陆",()=>BackTo(4),size:16);
        Section(Left,238,Pane,"运兵调度",_passages.Length+" 个航次");
        string[] names=["可用运输船","运兵占用","海上兵力"];
        string[] figures=[$"{Math.Floor(c.Convoys):N0} 艘",$"{Simulation.CommittedHulls(c):N1} 艘",
            _passages.Where(r=>r.AtSea).Sum(r=>r.Divisions)+" 师"];
        for(int i=0;i<3;i++)
        {
            int x=Left+i*138;
            Bevel(x,276,133,64,Gun,Black);
            CenterText(x,282,133,names[i],14,Muted);
            CenterText(x,304,133,figures[i],18,i==1?Gold:Paper,_bold);
        }
        if(_trip==null)
        {
            Picture(37,Rect(Left,361,Pane,175));
            Section(Left,561,Pane,"当前没有运兵命令","");
            Para(Left+3,606,Pane-6,"选择陆军，右键点选可通行的海外地块。部队会先前往出发港，等船和燃料到位后再出发。进攻敌方港口需要准备两栖登陆。",17,Paper,5);
            Button(Left,754,Pane,48,"选择陆军部队",()=>{Panel("military");},active:true,glyph:"army");
            Button(Left,812,Pane,44,"与盟国协防",()=>{Panel("diplomacy");_tab=4;},glyph:"flag");
            return;
        }
        int first=LimitPage(_passages.Length,3);
        for(int n=0;n<3 && first+n<_passages.Length;n++)
        {
            var row=_passages[first+n];
            int y=354+58*n;
            bool chosen=row==_trip;
            bool hot=HitArea(Rect(Left,y,Pane,54),"海运部队 "+row.Id,()=>
            {
                _tripUnit=row.Id;PassageTable();FramePassage();
            },$"#{row.Id}  {row.Name} · {row.Divisions} 师\n最终目的地  {AtName(row.Destination)}\n点选航线，右键定位船队",()=>
                {_tripUnit=row.Id;PassageTable();FramePassage(true);});
            Bevel(Left,y,Pane,54,chosen?Olive:hot?Steel:Gun,chosen?Brass:Black);
            Icon(row.AtSea?"navy":"truck",Left+22,y+26,22,chosen?Gold:Muted);
            LabelAt(Left+45,y+3,AtName(row.From)+"  →  "+AtName(row.To),16,Paper,252,_bold);
            Right(End-12,y+4,row.Divisions+" 师",15,White,_bold,91);
            Small(Left+45,y+26,$"#{row.Id}    "+row.Status,row.Issue==""?Muted:Gold,244);
            Right(End-12,y+27,row.AtSea?$"还需 {row.Days} 天":row.Ships+" 艘",14,Gold,_zh,121);
        }
        Pager(Left,531,Pane,_page,_passages.Length,3,v=>_page=v);
        var trip=_trip;
        int area=trip.Weakest;
        string zone=area>=0?Game.MaritimeName(area):"航路中断";
        string progress=trip.AtSea?(trip.Assault?"抵滩  ":"靠港  ")+Format(trip.Arrival):"预计航程 "+trip.Days+" 天";
        Section(Left,577,Pane,trip.Name,progress);
        double part=_aboard?.Convoy is {} sea?sea.Progress(_aboard,S.Day):0;
        Meter(Left,615,Pane,9,part,Brass);
        string current=trip.Zone>=0?Game.MaritimeName(trip.Zone):trip.Status;
        KeyValue(636,trip.AtSea?"当前海区":"出发状态",current,trip.AtSea?Paper:Gold);
        KeyValue(670,"威胁最高航段",zone+$"   {trip.Danger:P0}",trip.Danger>.44?Red:Green);
        KeyValue(704,trip.AtSea?"船损 / 人员损失":"需调船只 / 燃料",
            trip.AtSea?$"{trip.Lost:0.00} 艘   /   {trip.Casualties:N0} 人":$"{trip.Ships} 艘   /   {trip.Fuel:0}");
        bool set=area>=0 && c.SeaMission=="escort" && c.Patrol==area;
        Button(Left,752,201,46,"航线全览",_course==null?null:()=>FramePassage(),glyph:"world",size:16);
        Button(Left+209,752,201,46,trip.AtSea?_followVessel?"跟随中":"定位船队":"定位出发港",
            trip.AtSea?()=>{if(_followVessel)_followVessel=false;else FramePassage(true);}:()=>CenterOn(trip.From),
            "持续跟随船队，拖动地图可解除",active:_followVessel,glyph:"target",size:16);
        Button(Left,808,256,48,set?"正在护航":area<0?"航道不可用":"派舰护航",area<0 || Player==null?null:
            ()=>RunFor("navy escort "+Oceans.Waters[area].Code),"将舰队任务改为护航，优先覆盖"+zone+"。",true,"navy",16,set?Olive:null);
        Button(Left+264,808,146,48,trip.Assault?"召回船队":trip.AtSea?"查看海区":"取消候船",
            trip.Assault?Player==null?null:()=>RunFor("hold "+trip.Id):trip.AtSea?
            ()=>InspectSea(Oceans.Waters[trip.Zone],true):Player!=null?()=>RunFor("hold "+trip.Id):null,size:16);
    }
}
