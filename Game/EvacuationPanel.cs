using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;
public partial class IronFront
{
    private Refuge[] _refuges=[];
    private (int day,int revision,string tag,int wars,int capital) _seatKey;
    private int _selectedSeat;
    private void EvacuationPane()
    {
        var c=Side;
        Section(Left,245,Pane,"本土防务","HOME FRONT");
        void Location(float y,string kind,int tile)
        {
            LabelAt(Left+5,y+6,kind,17,White,182);
            Button(Left+181,y,Pane-181,36,AtName(tile),()=>CenterOn(tile),"在地图定位",glyph:"target",size:16);
        }
        var escort=c.Column is {Transport:>0} voyage?c.Armies.Find(u=>u.Id==voyage.Transport):null;
        if(escort?.Convoy is {} ship)KeyValue(292,"政府随船转移",Game.MaritimeName(ship.Zone),Gold);
        else Location(282,"政府所在地",c.GovernmentAt);
        Location(325,"陆军补给总部",c.Capital);
        double point=Game.BreakingPoint(c);
        bool lost=c.Hostile(Game.R(c.OriginalCapital).Control);
        double risk=c.VictoryLoss+(lost?(c.WartimeSeat>0?.025:.15):0);
        KeyValue(377,"失地压力 / 瓦解线",$"{risk:P1}   /   {point:P1}",risk>point*.8?Red:Paper);
        Meter(Left,413,Pane,9,risk/point,risk>point*.8?Red:Brass);
        HitArea(Rect(Left,375,Pane,50),"",null,"战略地块与原首都的损失。军队耗尽或严重海上封锁也可能导致投降。");
        if(c.Column is {} column)
        {
            if(column.Transport>0)
            {
                Section(Left,457,Pane,"政府撤离船队","海上转移");
                Location(500,"出发港",column.At);Location(545,"预定接收港",column.Goal);
                if(escort?.Convoy is {} fleet)
                {
                    KeyValue(602,"护送部队",$"#{escort.Id}   {escort.Divisions} 师",Paper);
                    KeyValue(643,fleet.Homebound?"正在返航":fleet.Diverted>0?"临时改航":"预计靠岸",Format(escort.Arrive),Gold);
                    Meter(Left,684,Pane,9,fleet.Progress(escort,S.Day),Gold);
                    Button(Left,720,Pane,48,"在海图上跟随船队",()=>ShippingDesk(escort.Id,true),
                        "查看当前航向、损失和剩余航程",glyph:"navy");
                }
                else Para(Left,608,Pane,"正在核实接收港与护送部队的情况。",17,White,3);
                return;
            }
            bool stopped=column.Stranded>=0;
            Section(Left,457,Pane,"转移中的政府",stopped?"道路受阻":$"出发后 {S.Day-column.Start} 天");
            Location(500,"车队位置",column.At);Location(545,"目的地",column.Goal);
            Location(590,"设备接收地",column.Workshop);
            KeyValue(647,"运输中产能",$"军 {column.Arms:0.00}  ·  民 {column.Civil:0.00}");
            if(stopped)
                Para(Left,700,Pane,$"当前道路中断，车队正在寻找替代线路。再过 {21-(S.Day-column.Stranded)} 天仍无法通行将就地解散。",17,Red,4);
            else
            {
                KeyValue(693,column.At==c.OriginalCapital && column.Next==column.Start+6?"装车结束":"下一站",Format(column.Next));
                Para(Left,747,Pane,$"剩余 {column.Route.Count} 段路程。车队需要友方控制的道路，沿线若发生战斗，车队可能被迫绕行。",16,White,4);
            }
            return;
        }
        if(c.WartimeSeat!=0)
        {
            Section(Left,457,Pane,"战时驻地","已恢复办公");
            Picture(4,Rect(Left,505,Pane,127));
            Small(Left,651,Game.Controller(c.WartimeSeat).Name+"控制   /   "+AtName(c.WartimeSeat),Gold,Pane);
            Para(Left,686,Pane,"政府已转移至后方。原首都失守带来的额外压力从 15 个百分点降至 2.5 个百分点。全面停战后，临时机关将撤销。",17,White,5);
            return;
        }
        var key=(S.Day,S.Revision,c.Tag,c.Rivals.Count,c.Capital);
        if(key!=_seatKey)
        {
            _seatKey=key;
            _refuges=Game.RefugeSites(c);
            if(!_refuges.Any(p=>p.At==_selectedSeat))_selectedSeat=_refuges.FirstOrDefault()?.At??0;
        }
        Section(Left,456,Pane,"疏散政府及设备","20 政治点   ·   稳定 −2");
        if(_refuges.Length==0)
        {
            Picture(32,Rect(Left,504,Pane,127));
            Para(Left,658,Pane,c.AtWar?"目前没有合适的撤离路线。需在原首都失守前，找到远离前线、有连续陆路可达的后方城市。":"战时可以选择有陆路通达的后方城市。车队携带部分设备，运抵本国后方后重新投产。借驻盟友城市期间，该地仍由盟友控制。",17,White,6);
            return;
        }
        int start=LimitPage(_refuges.Length,3);
        for(int n=0;n<3 && start+n<_refuges.Length;n++)
        {
            var p=_refuges[start+n];int y=496+n*68;
            bool selected=p.At==_selectedSeat;
            bool hover=HitArea(Rect(Left,y,Pane,62),"驻地 "+p.Name,()=>{_selectedSeat=p.At;CenterOn(p.At);},
                $"离首都约 {p.Km} 千米 · 设备在{AtName(p.Workshop)}重新投产");
            Bevel(Left,y,Pane,62,selected?Olive:hover?Steel:Gun,selected?Brass:Line);
            Flag(p.Host,Left+12,y+13,53,34);
            LabelAt(Left+80,y+4,p.Name,18,White,193,_bold);
            Small(Left+80,y+33,$"距前线 {p.FrontKm} 千米    厂址 {AtName(p.Workshop)}",Muted,Pane-92);
            Right(End-14,y+7,$"{p.Days} 天",16,Gold,_mono,115);
        }
        var destination=_refuges.First(p=>p.At==_selectedSeat);
        var warning=Game.CapitalAlert(c,destination.Days);
        string advice=warning.Axis==0?"未见迫近首都的敌军，撤离途中设备停产。":
            $"{AtName(warning.Axis)}方向   接敌约 {warning.FrontDays} 天   撤离 {destination.Days} 天";
        Small(Left,706,advice,warning.Urgent?Red:Gold,Pane);
        Small(Left,729,warning.Axis==0?"可主动撤离，出发前核对目的地。":warning.Reason,Muted,Pane);
        HitArea(Rect(Left,703,Pane,50),"首都预警",warning.Axis>0?()=>CenterOn(warning.Axis):null,warning.Summary);
        Button(Left,757,Pane,47,"转往"+AtName(_selectedSeat),Player!=null && c.Power>=20?
            ()=>RunFor($"evacuate {_selectedSeat}"):null,"消耗 20 政治点，稳定度下降 2",true,"flag",18);
        PageControls(_refuges.Length,3);
    }
}
