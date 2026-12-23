using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private PhotoReport? _photo;
    private int _sighting;
    private void PhotoDesk(PhotoReport? selected=null)
    {
        if(_panel!="fleet")Panel("fleet");
        if(_map.Mode!=6){_beforeAirMap=_map.Mode;SetMode(6);}
        _tab=6;_order="";_page=0;
        _photo=selected??Side.Reports.LastOrDefault();
        if(_photo!=null)
        {
            _sighting=_photo.At;
            _flight=null;
            _map.Focus(_photo.At,Math.Clamp(690f/_photo.Radius,2.1f,6.5f),new Vector2(900,458));
            _map.Selected=_sighting;
        }
        RequestRedraw();
    }
    private PhotoReport? CurrentPhoto()
    {
        if(_photo==null || !Side.Reports.Contains(_photo))
        {
            _photo=Side.Reports.LastOrDefault();_sighting=_photo?.At??0;
        }
        return _photo;
    }

    private static PatrolSighting[] Ranked(PhotoReport photo)=>photo.Positions.OrderByDescending(v=>v.At==photo.At)
        .ThenByDescending(p=>p.Divisions).ThenByDescending(p=>p.Fort).ThenByDescending(p=>p.Rail).ToArray();

    private void ChooseSighting(PatrolSighting spot)
    {
        _sighting=spot.At;_map.Selected=spot.At;
        if(_photo!=null)_page=Array.FindIndex(Ranked(_photo),p=>p.At==spot.At)/4;
        var pt=_map.Project(_sighting);
        if(!Rect(494,158,810,579).HasPoint(pt))CenterOn(_sighting);
        _map.Dirty=true;RequestRedraw();
    }
    private void PhotoPane()
    {
        var current=CurrentPhoto();
        var list=Side.Reports;
        int index=current==null?-1:list.IndexOf(current);
        Button(Left,179,176,38,"返回联队",()=>{_tab=5;_page=0;_map.Selected=-1;_map.Dirty=true;},glyph:"prev",size:16);
        Button(Left+184,179,43,38,"",index>0?()=>PhotoDesk(list[index-1]):null,"前一份航报",glyph:"prev");
        CenterText(Left+227,186,136,$"{index+1:00}   /   {list.Count:00}",16,Paper,_mono);
        Button(End-43,179,43,38,"",index<list.Count-1?()=>PhotoDesk(list[index+1]):null,"后一份航报",glyph:"next");
        if(current==null)
        {
            Picture(5,Rect(Left,242,Pane,166));
            Section(Left,429,Pane,"暂无有效航报","14 DAYS");
            Para(Left,482,Pane,"在联队中选择「侦察」，标出可到达的敌方地块。每四天组织一次飞行，机组和燃料不足会影响出动。",17,White,5);
            Button(Left,647,Pane,45,"新建侦察联队",()=>{OpenAirDesk();_mission="recon";_wingSize=40;},glyph:"air");
            return;
        }
        int age=S.Day-current.Day;
        Picture(5,Rect(Left,231,Pane,115),new Color("958d77"));
        Box(Left,231,Pane,115,Op(Black,.40f));
        LabelAt(Left+14,242,AtName(current.At)+"  ·  侦察报告",22,White,Pane-25,_bold,outline:2);
        LabelAt(Left+14,279,$"第 {current.Wing} 联队    {AtName(current.Home)} 起飞",16,Paper,379,_zh,outline:2);
        LabelAt(Left+14,310,$"{Format(current.Day)}     {current.Weather}     {current.Radius} 千米",16,White,376,_mono,outline:2);
        Section(Left,365,Pane,"识别结果",age==0?"当日航报":$"{age} 天前");
        KeyValue(404,"发现驻军",$"{current.Positions.Sum(p=>p.Divisions)} 师   机动 {current.Positions.Sum(p=>p.Mobile)} 师");
        KeyValue(436,"出动 / 损失",$"{current.Aircraft:0.0}  /  {current.Lost:0.0} 架");
        KeyValue(468,"影像质量",current.Quality.ToString("P0"),current.Quality<.52?Gold:Green);
        Meter(Left,501,Pane,6,current.Quality,Blue);
        var fields=Ranked(current);
        int start=LimitPage(fields.Length,4);
        for(int n=start;n<Math.Min(start+4,fields.Length);n++)
        {
            var spot=fields[n];float y=520+(n-start)*54;
            string tip=$"观测于 {Format(spot.Day)}，点击在地图上选中该位置";
            bool hot=HitArea(Rect(Left,y,Pane,50),"侦察 "+AtName(spot.At),()=>ChooseSighting(spot),tip);
            Bevel(Left,y,Pane,50,_sighting==spot.At?Olive:hot?Worn:Inset,hot || _sighting==spot.At?Brass:Black);
            LabelAt(Left+12,y+3,AtName(spot.At),16,Paper,235,_bold);
            Small(Left+12,y+24,$"铁路 {spot.Rail}    工事 {spot.Fort}",Muted,217);
            Right(End-11,y+14,$"{spot.Divisions} 师   机动 {spot.Mobile}",16,spot.Divisions>0?Gold:Muted,_zh,155);
        }
        Para(Left,742,Pane,"这是飞行当天的记录。未拍到的地点仍是未知区域，后续调动须另行侦察。",16,Gold,2,3);
        Button(Left,790,Pane,33,"查看目标地块",()=>{_area=_sighting;Panel("area");},glyph:"target",size:15);
        if(fields.Length>4)PageControls(fields.Length,4);
    }

    private void PhotoChart()
    {
        if(CurrentPhoto() is not {} report)return;
        var center=Map[report.At];
        Vector2 last=default;
        for(int i=0;i<=96;i++)
        {
            double t=i*Math.Tau/96;
            var pt=Geo((float)(center.Longitude+report.Radius*Math.Cos(t)/(111.2*Math.Max(.05,Math.Cos(center.Latitude*Math.PI/180)))),
                (float)(center.Latitude+report.Radius*Math.Sin(t)/111.2));
            if(i>0 && (i&1)!=0 && last.DistanceTo(pt)<635)
            {
                _pen.DrawLine(last,pt,Op(Black,.79f),4,true);
                _pen.DrawLine(last,pt,Gold,2,true);
            }
            last=pt;
        }
        Arrow(_map.Project(report.Home),_map.Project(report.At),Op(Blue,.66f),true);
        var used=new List<Rect2>();
        foreach(var row in Ranked(report).OrderByDescending(s=>s.At==_sighting))
        {
            var pos=_map.Project(row.At);
            if(!VisibleMap.HasPoint(pos))continue;
            bool main=row.At==_sighting;
            if(main)Ring(pos.X,pos.Y,19,Gold,2);
            var rect=Rect(pos.X-46,pos.Y-45,92,34);
            if(used.Any(box=>box.Intersects(rect)))
            {
                Ring(pos.X,pos.Y,6,Gold,2);continue;
            }
            used.Add(rect);_labels.Add(rect);
            var spot=row;
            bool over=HitArea(rect,"航拍 "+AtName(spot.At),()=>ChooseSighting(spot),
                $"{AtName(spot.At)}  /  {Format(spot.Day)} 观测\n共 {spot.Divisions} 师，机动 {spot.Mobile} 师，工事 {spot.Fort}");
            float x=rect.Position.X,y=rect.Position.Y;
            Stroke(x+46,y+34,pos.X,pos.Y,Gold,1.8f);
            Bevel(x,y,92,34,main || over?Bronze:new Color("453c2d"),main?White:Gold);
            Icon("eye",x+17,y+17,18,Gold);
            LabelAt(x+33,y+6,spot.Divisions+" 师",16,Paper,58,_bold);
        }
    }
}
