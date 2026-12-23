using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private int _reliefTile,_reliefWar,_reliefUnit;
    private string _reliefPartner="";
    private bool _sendingAid;

    private void ReliefTarget(int tile)
    {
        if(tile>0 && Game.R(tile).Control!=(_sendingAid?_reliefPartner:Side.Tag))
        {
            Notify("请选择受援方控制的地块",true);return;
        }
        _reliefTile=tile;_order="";
        _map.Selected=tile==0?-1:tile;_map.Dirty=true;
        RequestRedraw();
    }

    private void CoalitionPane()
    {
        var a=Side;
        var clients=Game.Active.Where(c=>c!=a && Game.Allies(a,c) && c.Rivals.Any(a.Hostile))
            .OrderByDescending(c=>c.Tag=="CHI").ThenByDescending(c=>c.Divisions).ThenBy(c=>c.Tag).ToArray();
        var threat=Game.C("JAP");
        var central=Game.C("CHI");
        bool join=Player!=null && central.Hostile(threat.Tag) && a.Bloc=="" &&
            (a==central || Simulation.RegionalCommands.Contains(a.Tag) && central.Bloc==Simulation.CommonFront);
        if(join || clients.Length==0)
        {
            Section(Left,246,Pane,"联合防务",a.Bloc==""?"未结盟":a.Bloc);
            Flag(a.Tag,Left+4,294,70,45);
            LabelAt(Left+90,300,a.Name,22,White,Pane-98,_bold);
            if(join)
            {
                Para(Left,371,Pane,a==central?"地方部队可加入共同防御，保留本地指挥官，增援受威胁的铁路和城市。成立联合防务会议需要 25 政治点。":
                    "中央邀请你联合防御。加入即与日本交战。你可以自主决定是否派遣援军。",18,Paper,5);
                Button(Left,540,Pane,47,a==central?"成立统一战线":"参加共同防御",()=>RunFor("coordinate JAP"),"召开联合防务会议",true,"flag");
            }
            else
            {
                Para(Left,373,Pane,"与盟友共同对敌时，在这里派出援军、请求协防或查看各支部队的行军进度。",17,White,4);
                Section(Left,503,Pane,"派遣条件","");
                string[] labels=["拥有共同防御关系","对同一敌人作战","有连续陆路或船只与可通航的港口"];
                for(int i=0;i<labels.Length;i++)
                {
                    int y=549+i*48;
                    Bevel(Left,y,Pane,41,Gun,Line);
                    Small(Left+15,y+9,$"0{i+1}",Gold,30);LabelAt(Left+58,y+8,labels[i],16,Paper,Pane-70);
                }
                Button(Left,729,Pane,43,"查看各国",()=>{_tab=1;_page=0;},"选择潜在盟友",glyph:"world");
            }
            return;
        }
        int ix=Array.FindIndex(clients,c=>c.Tag==_reliefPartner);
        void Partner(int index)
        {
            _foreign=_reliefPartner=clients[(index+clients.Length)%clients.Length].Tag;
            _reliefTile=_reliefWar=_page=0;_order="";
        }
        if(ix<0){ix=Math.Max(0,Array.FindIndex(clients,c=>c.Tag==_foreign));Partner(ix);}
        var partner=clients[ix];
        var fronts=partner.Rivals.Where(a.Hostile).Order().ToArray();
        _reliefWar%=fronts.Length;
        string foe=fronts[_reliefWar];
        Button(Left,238,39,42,"",clients.Length<2?null:()=>Partner(ix-1),"上一位盟友",glyph:"prev");
        Flag(partner.Tag,Left+54,239,64,40);
        LabelAt(Left+131,242,partner.Name,20,Paper,185,_bold);
        Right(End-52,248,$"{ix+1}/{clients.Length}",14,Muted,_mono,60);
        Button(End-39,238,39,42,"",clients.Length<2?null:()=>Partner(ix+1),"下一位盟友",glyph:"next");
        Button(Left,293,Pane,36,"共同防御   ·   "+Catalog.Name(foe)+(fronts.Length>1?"    ›":""),fronts.Length>1?
            ()=>{_reliefWar++;_page=0;}:null,"切换共同对手",size:16);
        void Change(bool outgoing)
        {
            _sendingAid=outgoing;_order="";_reliefTile=_page=0;
        }
        Button(Left,342,202,39,"请求援军",()=>Change(false),"请盟友派遣机动兵力",!_sendingAid,size:16);
        Button(End-202,342,202,39,"派出部队",()=>Change(true),"派遣本国编组",_sendingAid,size:16);
        var source=_sendingAid?a:partner;
        var host=_sendingAid?partner:a;
        if(_reliefTile!=0 && Game.Controller(_reliefTile)!=host)_reliefTile=0;
        string destination=_order=="relief"?"在地图点选"+host.Name+"地块":_reliefTile==0?"自动选择受威胁的枢纽":AtName(_reliefTile);
        Button(Left,398,322,39,destination,()=>Order("relief"),"指定防区 · 需由"+host.Name+"控制",_order=="relief","target",16);
        Button(End-81,398,81,39,"重置",()=>ReliefTarget(0),"恢复自动选址",size:15);
        var units=source.Armies.Where(u=>u.Host==host.Tag && u.Theatre==foe).OrderBy(u=>u.Id).ToArray();
        var free=a.Armies.Where(u=>u.Host=="" && u.To==0 && u.RestUntil<=S.Day && u.FieldPlan==0 &&
            !S.Battles.Any(b=>b.Troops.Any(t=>t.Unit==u.Id && t.Left<0)) && u.Order is "hold" or "auto").OrderBy(u=>u.Id).ToArray();
        string dest=_reliefTile>0?" "+_reliefTile:"";
        if(_sendingAid)
        {
            int pos=Math.Max(0,Array.FindIndex(free,u=>u.Id==_reliefUnit));
            var selected=free.ElementAtOrDefault(pos);
            Button(Left,451,Pane,38,selected==null?"暂无待命部队":$"#{selected.Id}  {selected.Name}  ·  {selected.Divisions} 师   ›",
                free.Length>1?()=>_reliefUnit=free[(pos+1)%free.Length].Id:null,"点击切换待命部队",size:16);
            Button(Left,502,Pane,42,"下达协防命令",selected!=null && Player!=null?
                ()=>RunFor($"assist {selected.Id} {partner.Tag} {foe}"+dest):null,"沿陆路或海路开往指定地区，保留原指挥权",true,"army",16);
        }
        else
        {
            int cooldown=S.Timers.TryGetValue("plea/"+a.Tag+"/"+partner.Tag,out int prior)?Math.Max(0,prior+90-S.Day):0;
            Small(Left+3,459,"每次 12 政治点   ·   同一盟友间隔 90 天",Muted,Pane);
            Button(Left,502,Pane,42,cooldown>0?$"还需等待 {cooldown} 天":"请求"+partner.Name+"协防",Player!=null && cooldown==0?
                ()=>RunFor($"requestforces {partner.Tag} {foe}"+dest):null,"指定地块后，盟友可改派现有援军。拒绝请求不扣费。",true,"flag",16);
        }
        int at=units.Where(u=>u.At==u.Front).Sum(u=>u.Divisions);
        Section(Left,570,Pane,"协防部队",$"到达 {at} / {units.Sum(u=>u.Divisions)} 师");
        int start=LimitPage(units.Length,3);
        if(units.Length==0)Para(Left,638,Pane,"当前没有协防部队。援军到达目标地块后，才能投入当地的防守战。",16,Muted,3);
        for(int n=0;n<3 && n+start<units.Length;n++)
        {
            var army=units[n+start];int y=613+n*68;
            bool arrive=army.At==army.Front;
            string label=army.Afloat?"海运中":arrive?"已进驻":army.Route.Count==0?"道路中断":"行军中";
            int width=_sendingAid?331:Pane;
            bool hover=HitArea(Rect(Left,y,width,61),"定位援军 "+army.Id,()=>{if(_sendingAid && army.Afloat)ShippingDesk(army.Id);else CenterOn(army.Afloat?army.To:army.At);},"定位部队 · "+army.Name);
            Bevel(Left,y,width,61,hover?Steel:Gun,Line);
            LabelAt(Left+10,y+5,$"#{army.Id}   {army.Divisions} 师   {(army.Convoy is {} boat?Game.MaritimeName(boat.Zone):AtName(army.At))}",16,White,width-100,_bold);
            Right(Left+width-10,y+5,label,15,arrive?Green:Gold,_bold,77);
            Small(Left+10,y+32,$"目标  {AtName(army.Front)}    组织 {army.Org:P0}   补给 {army.Supply:P0}",Muted,width-17);
            if(_sendingAid)Button(End-72,y+7,72,46,"撤回",Player!=null && !army.Afloat?()=>RunFor($"recall {army.Id}"):null,"沿可用路线回国",size:15);
        }
        PageControls(units.Length,3);
    }
}
