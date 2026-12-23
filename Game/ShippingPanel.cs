using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private void ConvoyPane()
    {
        var c=Side;
        Section(Left,245,Pane,"进口与护航",$"{c.Convoys:0} 艘运输船");
        KeyValue(284,"海运可达率",$"{c.SeaAccess:P0}",c.SeaAccess<.5?Red:Green);
        KeyValue(321,"长期断运压力",$"{c.MaritimeStress:P1}",c.MaritimeStress>=.3?Red:Paper);
        Meter(Left,356,Pane,7,c.MaritimeStress,Rust);
        HitArea(Rect(Left,318,Pane,48),"",null,"长期封锁、燃料短缺且缺少替代陆路时，断运将拖累工厂与军队。\n"+
            $"当前工业折损 {c.MaritimeStress*.55:P1}  ·  当地供给折损 {c.MaritimeStress*.34:P1}");
        var routes=c.Approaches.OrderByDescending(p=>p.Blocked*p.Traffic).ThenByDescending(p=>p.Traffic).ToArray();
        Section(Left,398,Pane,"本期商船损失",routes.Length==0?"暂无报告":$"{routes.Sum(p=>p.Lost):0.0} 艘   /   12 天");
        if(routes.Length==0)
        {
            Picture(4,Rect(Left,453,Pane,128));
            Para(Left,617,Pane,"战争期间每 12 天结算一次。各海区按实际港口的商运份额、破交和护航力量分别评估。",17,White,4);
            Button(Left,755,Pane,45,"查看海区航线",()=>SetMode(WarTable.NavalMode),"显示海区和舰队兵力",glyph:"navy");
            return;
        }
        int first=LimitPage(routes.Length,4);
        for(int i=0;i<4 && first+i<routes.Length;i++)
        {
            var r=routes[first+i];int y=442+i*93;
            var zone=Oceans.Waters[r.Zone];
            bool over=HitArea(Rect(Left,y,Pane-84,86),"航线 "+zone.Name,()=>{SetMode(WarTable.NavalMode);InspectSea(zone,true);},
                (r.Opponent==""?"未发现破交舰艇":"主要对手  "+Catalog.Name(r.Opponent))+
                $"\n破交 {r.Raiders:0.0}   护航 {r.Escort:0.0}   损失 {r.Lost:0.0} 艘\n点击定位到海区");
            Bevel(Left,y,Pane,86,over?Steel:Gun,Line);
            LabelAt(Left+11,y+6,zone.Name,17,Paper,179,_bold);
            Right(End-95,y+7,$"受阻 {r.Blocked:P0}",15,r.Blocked>.5?Red:Gold,_zh,141);
            Small(Left+11,y+35,$"份额 {r.Traffic:P0}    护航 {r.Escort:0.0}    破交 {r.Raiders:0.0}",Muted,300);
            Meter(Left+11,y+66,305,6,r.Blocked,r.Blocked>=.5?Red:Brass);
            bool guarding=c.SeaMission=="escort" && c.Patrol==zone.Id;
            Button(End-82,y+11,72,62,guarding?"护航中":"护航",Player==null?null:()=>RunFor("navy escort "+zone.Code),
                "重新分配舰队，将此海区设为唯一优先护航区",guarding,size:15);
        }
        PageControls(routes.Length,4);
    }

    private void LandingPane()
    {
        var c=Side;
        var operations=Game.Crossings(c).ToArray();
        Section(Left,244,Pane,"两栖行动",$"支援航程 {Simulation.AmphibiousRange(c):N0} 千米");
        if(operations.Length==0)
        {
            Picture(4,Rect(Left,297,Pane,144));
            LabelAt(Left,469,"如何组织登陆",20,Paper,Pane,_bold);
            string[] steps=["在己方港口选择部队，或先调动陆军到港。","点「两栖登陆」，再在地图上选择敌方港口。",
                "每师至少两艘船，装甲和摩托化部队需额外运力。各段制海权达到 50% 后启航。"];
            for(int i=0;i<steps.Length;i++)
            {
                int y=520+i*71;
                Bevel(Left,y,31,30,Steel,Line);CenterText(Left,y+4,31,(i+1).ToString(),15,Gold,_bold);
                Para(Left+48,y+2,Pane-49,steps[i],16,White,3);
            }
            var atPort=c.Armies.FirstOrDefault(u=>Map[u.At].Port && u.To==0 && u.RestUntil<=S.Day &&
                u.Order is "hold" or "auto");
            Button(Left,775,Pane,49,atPort!=null?"选择"+AtName(atPort.At)+"驻军":"查看陆军部署",Player==null?null:()=>
                {if(atPort==null)Panel("military");else SelectArmy(atPort.Id,true);},glyph:"army",active:true,size:17);
            return;
        }
        int start=LimitPage(operations.Length,2);
        for(int i=0;i<2 && i+start<operations.Length;i++)
        {
            var report=operations[i+start];int y=290+i*262;
            var unit=c.Armies.FirstOrDefault(a=>a.Id==report.Unit);
            var voyage=unit?.Convoy;
            var beach=S.Battles.Find(b=>b.Landing && b.Lead==report.Unit);
            bool sailing=voyage is {Beach.Length:>0};
            double progress=sailing?voyage!.Progress(unit!,S.Day):beach?.Progress??report.Preparation;
            Bevel(Left,y,Pane,251,Gun,Line);
            LabelAt(Left+14,y+12,AtName(report.From)+"   →   "+AtName(report.To),18,Paper,285,_bold);
            Right(End-12,y+14,report.Unit==0?"筹划中":"#"+report.Unit,15,Muted,_mono,84);
            Small(Left+14,y+51,report.Status,report.Security<.5?Red:Green,235);
            Right(End-12,y+51,(sailing?"航程 ":beach!=null?"抢滩 ":"准备 ")+progress.ToString("P0"),16,Gold,_zh,127);
            Meter(Left+14,y+83,Pane-28,8,progress,sailing?Blue:Brass);
            string danger=report.Hazard>=0?Oceans.Waters[report.Hazard].Name:"无可用航道";
            Small(Left+14,y+107,"最弱航段    "+danger,White,275);
            Right(End-12,y+107,$"{report.Security:P0}",16,report.Security<.5?Red:Green,_bold,82);
            string lift=sailing?$"运输船 {voyage!.Hulls-voyage.Lost:0.#} 艘   途中损失 {voyage.Lost:N1} 艘":
                beach!=null?$"滩头运力 {unit?.BeachLift:0.#} 艘   累计船损 {beach.LandingLost:N1} 艘":
                (report.RequiredConvoys>0?$"需船 {report.RequiredConvoys} 艘":"等待分配部队")+
                (report.ReadyDay>=0?$"   {Format(report.ReadyDay)} 备妥   航程约 {Game.AssaultDays(c,report.From,report.To)} 天":"    参谋部计划");
            Small(Left+14,y+141,lift,Muted,Pane-25);
            Button(Left+12,y+187,117,43,sailing?"跟踪船队":beach!=null?"查看战斗":"定位目标",()=>
            {
                if(sailing)ShippingDesk(report.Unit,true);
                else if(beach!=null)BattleView(beach.Id);
                else CenterOn(report.To);
            },glyph:"target",size:15);
            Button(Left+134,y+187,143,43,"派舰掩护",report.Hazard>=0 && Player!=null?
                ()=>RunFor("navy supremacy "+Oceans.Waters[report.Hazard].Code):null,"优先确保最弱航段的制海权",true,"navy",15);
            Button(Left+282,y+187,116,43,report.Manual?sailing?"召回船队":beach!=null?"停止抢滩":"取消登陆":"查看部队",Player==null || report.Unit==0?null:()=>
                {if(!report.Manual)SelectArmy(report.Unit,true);else if(beach!=null)RunFor($"breakoff {beach.To}");else RunFor($"stop {report.Unit}");},size:15);
        }
        PageControls(operations.Length,2);
    }
}
