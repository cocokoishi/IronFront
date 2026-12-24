using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private int _sea;
    private string OceanTip(Water water)
    {
        var present=Game.AtSea(water.Id).Take(4).Select(c=>$"{c.Name}   {Game.LocalPower(c,water.Id):0.0}").ToArray();
        return water.Name+"  /  "+water.Code+"\n"+(present.Length==0?"没有巡逻舰队":string.Join("\n",present))+
            (_order=="navy"?"\n点击部署舰队":"\n点击查看海区详情");
    }
    private void InspectSea(Water zone,bool center=false)
    {
        _sea=zone.Id;
        if(_order=="navy")
        {
            RunFor("navy "+Side.SeaMission+" "+zone.Code);
            _order="";
        }
        else Panel("waters");
        if(center)_map.SailTo(zone);
        _map.Recolor(Game);RequestRedraw();
    }

    private void DrawSeaLanes()
    {
        if(PassageOpen)
        {
            PassageTable();
            if(_trip!=null && _course!=null){PassageMap(_trip,_course);return;}
        }
        Vector2 Spot(int i)
        {
            var z=Oceans.Waters[i];
            return Geo((float)z.Longitude,(float)z.Latitude);
        }
        foreach(var link in Oceans.Lanes)
        {
            bool cut=link.Lock>0 && Side.Hostile(Game.R(link.Lock).Control);
            bool chosen=_panel=="waters" && (link.From==_sea || link.To==_sea);
            var ink=cut?Red:chosen?Gold:Op(Blue,.65f);
            for(int i=1;i<link.Track.Length;i++)
            {
                var a=link.Track[i-1];var b=link.Track[i];
                if(Math.Abs(a[0]-b[0])>Width*.5f)continue;
                var from=_map.Project(a[0],a[1],0);
                var to=_map.Project(b[0],b[1],0);
                if(!VisibleMap.HasPoint(from) && !VisibleMap.HasPoint(to))continue;
                _pen.DrawLine(from,to,Op(Black,.38f),3.1f,true);
                if(!chosen)_pen.DrawDashedLine(from,to,ink,1.3f,8,true,true);
                else _pen.DrawLine(from,to,ink,2.1f,true);
            }
            if(link.Lock>0)
            {
                Vector2 p=_map.Project(link.Lock);
                if(!VisibleMap.HasPoint(p))continue;
                Diamond(p.X,p.Y,10,Black);Diamond(p.X,p.Y,7,cut?Red:Gold);
                int id=link.Lock;
                HitArea(Rect(p.X-11,p.Y-11,22,22),AtName(id),()=>Select(id),
                    $"{AtName(id)} · {Game.Controller(id).Name}\n"+(cut?"阻断我方航运":"航道可用"));
            }
        }
        foreach(var zone in Oceans.Waters.OrderByDescending(z=>_panel=="waters" && z.Id==_sea))
        {
            Vector2 p=Spot(zone.Id);
            if(!VisibleMap.HasPoint(p))continue;
            var lead=Game.AtSea(zone.Id).FirstOrDefault();
            var battle=S.SeaBattles.LastOrDefault(b=>b.At==zone.Id && S.Day-b.Day<28);
            bool target=Game.TargetSea(Side)==zone;
            bool selected=_panel=="waters" && _sea==zone.Id;
            float width=_map.Zoom<.57f?76:Math.Max(106,Measure(_bold,15,zone.Name)+20);
            float height=lead==null?28:51;
            Rect2 hit=Rect(p.X-width*.5f,p.Y-height*.5f,width,height);
            if(!Reserve(hit.Grow(4)) && !target)continue;
            float x=hit.Position.X,y=hit.Position.Y;
            Bevel(x,y,width,height,Op(Ink,.88f),battle!=null?Rust:selected||target?Gold:Steel);
            CenterText(x+4,y+3,width-8,_map.Zoom<.57f?zone.Code:zone.Name,15,selected||target?Gold:Paper,_bold);
            if(lead!=null)
            {
                Flag(lead.Tag,x+9,y+29,24,14);
                Icon("navy",x+width-14,y+36,15,Blue);
                string value=Game.LocalPower(lead,zone.Id).ToString("0.0");
                Right(x+width-25,y+26,value,14,White,_mono,width-57);
            }
            if(battle!=null)
            {
                Dot(x+width-1,y+1,11,Rust);Icon("army",x+width-1,y+1,15,Paper);
            }
            HitArea(hit,zone.Name,()=>InspectSea(zone),OceanTip(zone),()=>InspectSea(zone,true));
        }
        if(_map.Zoom>.77f && _showNames)
            foreach(var c in Game.Active.Where(c=>c.Def.GreatPower))City(Map[c.Capital],true);
    }

    private void OceanPane()
    {
        var zone=Oceans.Waters[_sea];
        var c=Side;
        Tabs("海上力量","交通线","海战记录");
        LabelAt(Left,236,zone.Name,23,Paper,288,_bold);
        Button(End-103,230,103,42,"定位",()=>_map.SailTo(zone),zone.Code,glyph:"target",size:16);
        if(_tab==1)
        {
            Section(Left,292,Pane,"相邻海区与海峡","PASSAGES");
            var connections=Oceans.Lanes.Where(e=>e.From==_sea || e.To==_sea).ToArray();
            int offset=LimitPage(connections.Length,6);
            for(int i=0;i<6 && offset+i<connections.Length;i++)
            {
                var passage=connections[offset+i];
                var next=Oceans.Waters[passage.From==_sea?passage.To:passage.From];
                bool shut=passage.Lock>0 && c.Hostile(Game.R(passage.Lock).Control);
                int y=345+i*69;
                bool hover=HitArea(Rect(Left,y,Pane,62),next.Name,()=>InspectSea(next,true),"跳转至相邻海区");
                Bevel(Left,y,Pane,62,hover?Steel:Gun,shut?Rust:Line);
                LabelAt(Left+13,y+6,next.Name,17,White,230,_bold);
                Right(End-14,y+9,shut?"封闭":$"{passage.Km:N0} km",15,shut?Red:Green,_mono,154);
                Small(Left+13,y+33,passage.Lock==0?"开放水域":AtName(passage.Lock)+"  ·  "+Game.Controller(passage.Lock).Name,Muted,382);
            }
            PageControls(connections.Length,6);
            return;
        }
        if(_tab==2)
        {
            var reports=S.SeaBattles.Where(b=>b.At==_sea).Reverse().ToArray();
            var cargo=Game.LossesAtSea(_sea).ToArray();
            Section(Left,292,Pane,"近九十天交锋",cargo.Length>0?$"已知运输船损失约 {cargo.Sum(r=>r.Sunk):0.#} 艘":"CONTACT");
            int offset=LimitPage(reports.Length,5);
            for(int i=0;i<5 && offset+i<reports.Length;i++)
            {
                var b=reports[offset+i];float y=345+i*86;
                Bevel(Left,y,Pane,76,Gun,Line);
                LabelAt(Left+12,y+10,Name(b.A)+"  —  "+Name(b.B),17,White,253,_bold);
                Right(End-10,y+11,Format(b.Day),14,Gold,_mono,117);
                Small(Left+12,y+43,$"投入 {b.ForceA:0} / {b.ForceB:0}    损失 {b.LossA:0.0} / {b.LossB:0.0}  舰艇当量",Muted,386);
            }
            if(reports.Length==0)
            {
                var routes=cargo.GroupBy(r=>r.Flag).OrderByDescending(g=>g.Sum(h=>h.Sunk)).Take(6).ToArray();
                if(routes.Length==0)Small(Left,370,"近期没有收到这一海区的交战报告。");
                for(int i=0;i<routes.Length;i++)
                {
                    var convoy=routes[i];
                    KeyValue(348+i*50,Name(convoy.Key)+"运输船",$"{convoy.Count()} 份报告    约损失 {convoy.Sum(r=>r.Sunk):0.#} 艘",Gold);
                }
            }
            PageControls(reports.Length,5);return;
        }
        var fleets=Game.AtSea(_sea).ToList();
        KeyValue(286,"本国海区力量",$"{Game.LocalPower(c,_sea):0.0}   /   {c.FleetShare.ElementAtOrDefault(_sea):P1}",Green);
        Section(Left,338,Pane,"巡逻舰队","NAVAL POWER");
        int first=LimitPage(fleets.Count,4);
        for(int i=0;i<4 && first+i<fleets.Count;i++)
        {
            var fleet=fleets[first+i];float y=389+48*i;
            bool hover=HitArea(Rect(Left,y,Pane,43),fleet.Name,()=>{_foreign=fleet.Tag;Panel("diplomacy");},"转至外交界面");
            Bevel(Left,y,Pane,43,hover?Steel:Gun,Line);
            Flag(fleet.Tag,Left+12,y+10,36,22);
            LabelAt(Left+61,y+9,fleet.Name,16,White,187,_bold);
            Right(End-16,y+10,$"{Game.LocalPower(fleet,_sea):0.0}",16,c.Hostile(fleet.Tag)?Red:Green,_mono,133);
        }
        if(fleets.Count==0)Small(Left,398,"没有可观测的舰队。");
        Pager(Left,585,Pane,_page,fleets.Count,4,v=>_page=v);
        Section(Left,640,Pane,"指定舰队任务",c.Tag);
        string[] missions=["escort","raid","supremacy","reserve"];
        string[] labels=["护航","破交","争夺制海","留港待命"];
        for(int i=0;i<4;i++)
        {
            string m=missions[i];
            Button(Left+i%2*208,686+i/2*49,201,42,labels[i],()=>RunFor("navy "+m+(m=="reserve"?"":" "+zone.Code)),
                active:c.SeaMission==m && (m=="reserve" || c.Patrol==_sea),size:16);
        }
        Button(Left,806,Pane,43,"海空指挥部",()=>{Panel("fleet");_tab=1;},glyph:"navy");
    }
}
