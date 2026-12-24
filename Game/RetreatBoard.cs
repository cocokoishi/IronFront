using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private void RetreatBoard(Engagement battle)
    {
        bool defending=Player is {} player && battle.Active && battle.Attacker!=player.Tag &&
            battle.Involves(player.Tag) && player.Armies.Any(u=>u.At==battle.To && !u.Afloat && !u.Withdrawing(S.Day));
        if(defending)SelectRoad(battle);
        else RetreatReturns(battle);
    }

    private void SelectRoad(Engagement battle)
    {
        var c=Side;
        int start=battle.To;
        var exits=Game.RetreatRoutes(c,start);
        var staff=exits.FirstOrDefault();
        var sea=Map[start].Port?Game.SeaExit(c,start):null;
        var selected=exits.FirstOrDefault(x=>x.To==_supportChoice);
        if(_supportChoice==0)selected=exits.FirstOrDefault();
        bool lost=_supportChoice>0 && selected==null;
        int divisions=exits.FirstOrDefault()?.Divisions??sea?.Divisions??c.Armies.Where(u=>u.At==start && !u.Withdrawing(S.Day)).Sum(u=>u.Divisions);
        Section(574,232,715,AtName(start)+" · "+divisions+" 师撤离",exits.Length<=3?"选择接收阵地":"");
        Para(578,274,706,"下令后，守军退出当前战斗，沿道路撤至邻格。途中无法改令或接收补给。敌军若抢先夺取接收地，队伍可能改道或被俘。",16,Muted,2,5);

        int count=exits.Length;
        _supportPage=Math.Clamp(_supportPage,0,Math.Max(0,(count-1)/3));
        if(count>3)Pager(1010,220,281,_supportPage,count,3,n=>_supportPage=n);
        for(int n=0;n<3 && _supportPage*3+n<count;n++)
        {
            int index=_supportPage*3+n;var road=exits[index];
            int y=334+65*n;
            bool hot=HitArea(Rect(572,y,719,60),"撤往 "+AtName(road.To),()=>_supportChoice=road.To,
                road.Summary+"\n掩护来自接收地友军、阵地、地形和部队状态，可降低追击与溃退损失。\n左键选择，右键在地图上定位。",()=>{_showSupport=false;CenterOn(road.To);});
            bool chosen=selected==road;
            Bevel(572,y,719,60,chosen?Olive:hot?Worn:Gun,chosen?Gold:Line);
            Flag(Game.Controller(road.To).Tag,585,y+16,42,26);
            LabelAt(640,y+5,$"{index+1}    {AtName(road.To)}",17,Paper,192,_bold);
            string risk=road.Pinned?"接收地正在交火":road.Edges==0?"后方阵地":$"毗邻 {road.Edges} 处敌区";
            Small(640,y+31,(road.To==staff?.To?"建议  ·  ":"")+risk,road.Pinned?Red:road.To==staff?.To?Gold:Muted,224);
            LabelAt(868,y+5,$"行军 {road.Hours} 时   整编 {road.Gather} 天",16,Bone,191);
            Small(868,y+31,$"最少携粮 {road.Stocks} 天",road.Stocks<road.Days?Red:Muted,193);
            Color cover=road.Cover<.22?Red:road.Cover<.45?Gold:Green;
            LabelAt(1092,y+5,"掩护",16,Muted,70);
            Right(1272,y+5,road.Cover.ToString("P0"),17,cover,_bold);
            Meter(1093,y+37,179,9,road.Cover,cover);
        }
        if(exits.Length==0)
        {
            Picture(17,Rect(572,334,719,161));Box(572,334,719,161,Op(Black,.6f));
            CenterText(574,372,715,"没有可通行的相邻陆路",22,Paper,_bold,2);
            CenterText(574,416,715,sea?.Available==true?"可从港口组织撤离":"需要外线部队打通退路，或在阵地坚持防守。",17,Bone,_zh,2);
            Button(572,517,719,48,"检查包围与解围方案",()=>{Panel("pockets");InspectPocket(start);},glyph:"target");
        }
        if(count>0)
        {
            SketchExit(c,start,selected?.To??0,538,exits);
            Bevel(1004,538,287,185,Inset,Line);
            LabelAt(1017,549,"陆路   /   当前控制线",16,Gold,257,_bold);
            Small(1017,580,"红圈为阵地，斜纹为敌占地。",Bone,258);
            Small(1017,606,"点选数字可切换接收地。",Muted,253);
            if(sea==null)
            {
                Rule(1017,641,256);
                Para(1017,651,258,"在接收地预留有组织的友军。行军、交战或整编时无法掩护。",15,Muted,3);
            }
        }
        if(sea!=null)
        {
            int x=count==0?572:1004;
            Bevel(x,635,1291-x,88,Inset,Black);
            Small(x+11,641,sea.Available?$"{sea.Ships} 艘   燃料 {sea.Fuel:N0}   {sea.Days} 天   风险 {sea.Danger:P0}":sea.Issue,sea.Available?Muted:Red,1270-x);
            Button(x+11,670,1269-x,43,sea.Available?"海撤至"+AtName(sea.To):"港口撤离",sea.Available?()=>EmbarkDefenders(c,battle,sea):null,sea.Summary,glyph:"navy",size:16);
        }
        Rule(574,737,715);
        string advice=lost?"刚才选定的退路已被截断，请重新选择。":selected==null?"没有可用陆路。":
            $"{AtName(selected.To)}    预计 {Simulation.AtHour(selected.ArrivalAt)} 到达    {Format(selected.ArrivalAt/24+selected.Gather)} 整编完毕";
        LabelAt(578,752,advice,17,lost?Red:White,709,_bold);
        Button(572,807,211,52,"继续防守",()=>_showSupport=false,"收起选路窗，保留现有作战命令",glyph:"prev");
        Button(794,807,190,52,"退路定位",selected==null?null:()=>{_showSupport=false;CenterOn(selected.To);},
            "保留战斗窗，在地图查看选中的接收地",glyph:"target");
        Button(996,807,295,52,"确认撤出 "+divisions+" 师",selected==null?null:()=>
        {
            if(Send($"breakoff {start} {selected.To}").Ok)OpenSupport(3);
        },selected?.Summary??"没有可通行的陆路",active:selected!=null,accent:Rust.Darkened(.28f),glyph:"check");
    }

    private void EmbarkDefenders(Country c,Engagement battle,PortExit lift)
    {
        int id=c.Armies.FirstOrDefault(u=>u.At==battle.To && !u.Afloat && !u.Withdrawing(S.Day))?.Id??0;
        if(Send($"breakoff {battle.To} {lift.To}").Ok)ShippingDesk(id,true);
    }

    private void RetreatReturns(Engagement battle)
    {
        var log=battle.Retreats.OrderByDescending(r=>r.StartedAt).ThenBy(r=>r.Unit).ToArray();
        var kit=log.Aggregate(default(GearLoss),(sum,w)=>sum+w.Materiel);
        bool limited=Player!=null && S.Fog && !battle.Involves(Player.Tag);
        Section(574,232,715,"撤离与追击",limited?"观察受限":$"陆路 {log.Length} 支   海撤 {battle.Embarked} 师");
        if(limited || log.Length==0)
        {
            Picture(23,Rect(572,283,719,259));Box(572,283,719,259,Op(Black,.58f));
            string title=limited?"没有参战部队的详细通报":battle.Embarked>0?$"{battle.Embarked} 师已由海上撤离":battle.Active?"尚未发现撤退纵队":"没有部队从陆路撤离";
            CenterText(577,369,706,title,22,Paper,_bold,2);
            if(!limited)CenterText(577,424,706,battle.Prisoners>0?$"阵地上有 {battle.Prisoners:N0} 人被俘":battle.Embarked>0?$"投入 {battle.Hulls} 艘运输船":"阵地伤亡另见战斗记录",17,Bone,_zh,2);
            if(!limited)Para(578,604,702,"阵地易手时，尚有余力并且跟上突击的部队可以在次日追击一次。速度、燃料、天气和后卫掩护都会影响能否追上对方。",17,Muted,4);
        }
        else
        {
            Bevel(572,274,719,83,Inset,Black);
            LabelAt(588,282,$"在途 {log.Count(r=>r.Outcome=="marching")} 支     已抵达 {log.Count(r=>r.Outcome=="arrived")} 支     遭追击 {log.Count(r=>r.Caught>0)} 支",17,White,487,_bold);
            Right(1276,282,$"途中被俘 {log.Sum(p=>p.Prisoners):N0} 人",16,Gold,_bold,195);
            Small(588,319,$"途中伤亡 {log.Sum(p=>p.Losses):N0} 人     遗弃与损失   {kit.Text}",Muted,669);
            _supportPage=Math.Clamp(_supportPage,0,Math.Max(0,(log.Length-1)/2));
            for(int i=0;i<2 && _supportPage*2+i<log.Length;i++)
                RetreatRow(battle,log[2*_supportPage+i],370+i*92);
            if(log.Length>2)Pager(1006,556,285,_supportPage,log.Length,2,p=>_supportPage=p);
            var lead=log[_supportPage*2];
            if(Player==null || !S.Fog || lead.Tag==S.Player || Game.Allies(Game.C(lead.Tag),Side))
            {
                SketchExit(Game.C(lead.Tag),lead.From,lead.To,590,log:lead);
                string post=lead.Outcome switch {"arrived"=>"抵达","marching"=>"预计抵达","returned"=>"遣返",_=>"被截"};
                LabelAt(575,555,"撤退路线   /   "+(battle.Troops.FirstOrDefault(u=>u.Unit==lead.Unit)?.Name??"#"+lead.Unit),16,Gold,404,_bold);
                Bevel(1004,590,287,185,Inset,Line);
                var events=new List<(int stamp,string label,Color hue)>{(lead.StartedAt,lead.Forced?"阵地失守":"主动撤出",Paper)};
                if(lead.Caught>0)events.Add((lead.CaughtAt,"遭遇追击",Red));
                events.Add((lead.ArrivesAt,post,lead.Outcome=="cutoff"?Red:Bone));
                if(lead.Outcome is "marching" or "arrived")events.Add(((lead.Arrival+lead.Gather)*24,"预计恢复调动",Green));
                for(int i=0;i<events.Count;i++)
                {
                    var ev=events[i];int y=605+i*42;
                    if(i!=0)Stroke(1027,y-31,1027,y+10,Line,2);
                    Dot(1027,y+10,6,Black);Ring(1027,y+10,5,ev.hue);
                    if(ev.stamp<=Game.TotalHours)Dot(1027,y+10,3,ev.hue);
                    Small(1042,y,Simulation.AtHour(ev.stamp)[5..],Muted,110);
                    Right(1277,y,ev.stamp<=Game.TotalHours && ev.label=="预计恢复调动"?"整编期结束":ev.label,15,ev.hue,_bold,124);
                }
            }
            else Para(577,640,700,"敌军离开阵地后失去接触，无法确认其去向。",17,Muted,3);
        }
        Button(572,809,206,50,"返回战场",()=>_showSupport=false,glyph:"prev");
        if(!limited)Para(806,811,480,"只统计离开阵地后发生的损失。交火伤亡见装备损耗页。海撤运输另见舰队。",15,Muted,2);
    }

    private void RetreatRow(Engagement e,WithdrawalLog r,int y)
    {
        var army=Game.C(r.Tag).Armies.Find(a=>a.Id==r.Unit);
        string title=e.Troops.FirstOrDefault(a=>a.Unit==r.Unit)?.Name??army?.Name??"部队 #"+r.Unit;
        bool own=Player?.Tag==r.Tag;
        bool show=own || Player==null || !S.Fog || Game.Allies(Side,Game.C(r.Tag));
        string dest=show?AtName(r.To):"后方";
        string path=AtName(r.From)+" → "+(r.Diverted>0 && show?AtName(r.Diverted)+" → ":"")+dest;
        string state=r.Outcome switch {"cutoff"=>"退路被截","returned"=>"已遣返","arrived"=>show && army?.Regrouping(S.Day)==true?"整编中":"已抵达",_=>"撤退中"};
        string chase=r.Caught>0?"遭追击":r.Pursuer>0?"追击中":r.Forced?"被迫撤离":"主动撤离";
        Color signal=r.Outcome=="cutoff" || r.Caught>0?Red:r.Outcome=="arrived"?Green:Gold;
        string tip=$"{path}    {Format(r.Start,r.StartHour)} 出发\n{chase}    被俘 {r.Prisoners:N0} 人    {r.Materiel.Text}"+
            (show?$"\n{Format(r.Arrival,r.ArrivalHour)} 抵达    计划整编 {r.Gather} 天    掩护 {r.Cover:P0}":"")+
            (own && army!=null?"\n左键查看这支部队":show?"\n点击定位退路":"");
        bool hot=HitArea(Rect(572,y,719,85),"撤退记录 "+r.Unit,own && army!=null?()=>SelectArmy(r.Unit,true):
            show?()=>{_showSupport=false;CenterOn(r.To);}:null,tip);
        Bevel(572,y,719,85,hot?Worn:Gun,Line);
        Flag(r.Tag,586,y+10,45,27);
        LabelAt(643,y+9,title,17,White,215,_bold);
        LabelAt(864,y+10,state+"  ·  "+chase,16,signal,210,_bold);
        Right(1277,y+10,r.Prisoners>0?$"被俘 {r.Prisoners:N0} 人":$"伤亡 {r.Losses:N0} 人",16,Bone,_bold,196);
        Small(587,y+45,path,Muted,363);
        Right(1277,y+45,show?$"掩护 {r.Cover:P0}    {Format(r.Arrival,r.ArrivalHour)} {(r.Outcome=="marching"?"预计抵达":r.Outcome=="cutoff"?"被截":"抵达")}":Format(r.Start,r.StartHour)+" 出发",15,Muted,_zh,298);
        Meter(588,y+71,686,6,r.Outcome=="marching"?(double)(Game.TotalHours-r.StartedAt)/Math.Max(1,r.ArrivesAt-r.StartedAt):1,signal);
    }
}
