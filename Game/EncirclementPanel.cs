using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private (Country? Country,int Day,int Version) _pocketStamp;
    private PocketRisk[] _risks=[];
    private PocketRisk[] Warnings
    {
        get
        {
            var next=(Side,S.Day,S.Revision);
            if(_pocketStamp!=next)
            {
                _pocketStamp=next;
                _risks=Game.Pockets(Side);
            }
            return _risks;
        }
    }
    private void InspectPocket(int at=0,bool center=true)
    {
        if(_panel!="pockets"){Panel("pockets");_paused=true;}
        var risk=Warnings.FirstOrDefault(r=>r.At==at)??Warnings.FirstOrDefault();
        if(risk==null){_map.Selected=-1;return;}
        _area=risk.At;_map.Selected=risk.At;_map.Dirty=true;_flight=null;
        _page=Math.Max(0,Array.IndexOf(Warnings,risk)/2);
        if(center)_map.Focus(risk.At,Math.Clamp(_map.Zoom,5.9f,10.2f),new(882,420));
        RequestRedraw();
    }

    private static string RiskTitle(PocketRisk info)=>info.Isolated?"已被包围":info.Pinned?"交火中":info.Exits==1?"仅一条退路":"突出部";
    private static Color RiskInk(PocketRisk info)=>info.Isolated || info.Pinned?Red:Gold;
    private void PocketsPane()
    {
        var reports=Warnings;
        var risk=reports.FirstOrDefault(r=>r.At==_area)??reports.FirstOrDefault();
        Picture(1,Rect(Left,181,Pane,90));
        Box(Left,181,Pane,90,Op(Black,.69f));
        int lost=reports.Where(r=>r.Isolated).Sum(r=>r.Divisions);
        int threatened=reports.Sum(r=>r.Divisions)-lost;
        LabelAt(Left+15,194,$"被围 {lost} 师",20,lost>0?Red:Paper,172,_bold);
        Right(End-16,194,$"退路受威胁 {threatened} 师",19,threatened>0?Gold:Paper,_bold,209);
        Small(Left+15,234,"橙线指向后方，红色虚线指向可能的解围目标。",Bone,380);
        if(risk==null)
        {
            Section(Left,293,Pane,"目前没有退路警报");
            Para(Left,352,Pane,"参谋部会检查通往后方或可用港口的道路。突出部退路狭窄，或与后方失去联系时，地图上方会显示警报。",17,Muted,5);
            Button(Left,504,Pane,45,"查看补给线路",()=>OpenSupplies(),glyph:"truck");
            Button(Left,563,Pane,45,"查看战区态势",()=>OpenWarBriefing(),glyph:"world");
            return;
        }

        int first=LimitPage(reports.Length,2);
        for(int k=0;k<2 && first+k<reports.Length;k++)
        {
            var row=reports[first+k];int y=285+k*60;
            bool hot=HitArea(Rect(Left,y,Pane,56),row.Name,()=>InspectPocket(row.At),
                $"{row.Advice}\n邻接敌区 {row.HostileEdges} 格   可用退路 {row.Exits} 条\n左键定位，右键选中当地部队",
                Player!=null?()=>SelectForces(row.Units,true):null);
            Bevel(Left,y,Pane,56,row.At==risk.At?Worn:hot?Steel:Gun,row.At==risk.At?Gold:Line);
            Box(Left+1,y+2,4,52,RiskInk(row));
            LabelAt(Left+12,y+5,row.Name,16,Paper,171,_bold);
            Right(End-12,y+6,RiskTitle(row),15,RiskInk(row),_bold,138);
            CenterText(Left+171,y+5,89,$"{row.Divisions} 师",16,White,_bold);
            Small(Left+12,y+29,$"组织 {row.Org:P0}    补给 {row.Supply:P0}",Muted,231);
            Right(End-12,y+30,row.Isolated?row.Breach>0?"发现解围方向":"暂无直接通道":$"距后方 {row.Depth} 格",14,Muted,_zh,165);
        }
        Pager(Left,410,Pane,_page,reports.Length,2,v=>{_page=v;InspectPocket(reports[v*2].At);});
        var exit=risk.Pinned && !risk.Isolated?Game.InspectRetreat(Side,risk.At,risk.Exit):null;
        RetreatVitals(risk,exit);
        Section(Left,581,Pane,risk.Name,RiskTitle(risk));
        string way=risk.Isolated?risk.Advice:string.Join("  →  ",risk.Route.Take(3).Select(AtName))+(risk.Depth>3?" …":"");
        LabelAt(Left+2,622,way,17,Paper,Pane-4,_bold);
        string explain=risk.Isolated?risk.Breach>0?"夺回目标可以打通一条道路。先核对能投入的邻接部队和战前火力。":
            "没有一步即可打通的道路。需要从外部逐段推进，注意随军库存。":
            exit!=null?$"撤到{AtName(exit.To)}后还要整编 {exit.Gather} 天。掩护 {exit.Cover:P0}，"+
                (exit.Pinned?"接收地正在交火，须防退路被截。":"途中依靠随军储备，可能遭到追击。"):
            risk.Pinned?"交战中的守军需要向参战方控制的相邻地块撤退。":
            "撤退命令会取代当地部队的旧任务。部队要逐格行军，敌军仍然能封锁退路。";
        Para(Left+2,661,Pane-4,explain,15,Muted,3);
        Button(Left,745,199,44,"选中当地部队",Player==null?null:()=>SelectForces(risk.Units,true),glyph:"army",size:15);
        var battle=S.Battles.FirstOrDefault(b=>b.To==risk.At && b.Involves(Side.Tag));
        Button(Left+211,745,199,44,battle==null?"查看沿线运力":"查看战斗",()=>
        {
            if(battle!=null)BattleView(battle.Id);
            else OpenSupplies(risk.At,true);
        },glyph:battle==null?"truck":"target",size:15);
        if(risk.Isolated)
            Button(Left,803,Pane,52,risk.Breach==0?"需要外线救援":"评估解围 · "+AtName(risk.Breach),
                Player==null || risk.Breach==0?null:()=>AssessBreach(risk),active:risk.Breach!=0,glyph:"target");
        else Button(Left,803,Pane,52,risk.Pinned?"脱离接触 · "+AtName(risk.Exit):"撤向后方 · "+AtName(risk.Route[^1]),
            Player==null?null:()=>
            {
                if(Send($"fallback {risk.At}").Ok)SelectForces(risk.Units,true);
            },exit?.Summary??$"向此地的 {risk.Units.Length} 个编组下达撤退命令",active:Player!=null,glyph:"prev");
    }
    private void RetreatVitals(PocketRisk risk,LandExit? exit)
    {
        Bevel(Left,456,Pane,106,Inset,Line,true);
        bool hot=HitArea(Rect(Left,456,Pane,106),"补给与行程",()=>OpenSupplies(risk.At,true),
            "运输按目前可以到达的货量计算，断路时记为零。\n随军储备按满负荷战斗天数折算，行军时间不含途中交战。\n点击打开线路。");
        float x=Left+14;
        string march=risk.Isolated?"通道中断":exit!=null?$"约 {exit.Days} 天":risk.Pinned?"须先脱离":risk.Slowest==risk.Fastest?
            $"约 {risk.Slowest} 天":$"{risk.Fastest} – {risk.Slowest} 天";
        LabelAt(x,466,"外部运输",15,Muted,94);
        LabelAt(x+141,466,"随军储备",15,Muted,106);
        LabelAt(x+277,466,"预计行军",15,Muted,100);
        var supply=risk.Delivery<.46?Red:Green;
        var stock=risk.Stocks<1?Red:Gold;
        LabelAt(x,493,risk.Delivery.ToString("P0"),19,supply,112,_mono);
        LabelAt(x+141,493,$"{risk.Stocks:0.0} 天",18,stock,118,_bold);
        LabelAt(x+277,493,march,17,risk.Isolated?Red:Bone,103,_bold);
        Meter(x,531,104,8,risk.Delivery,supply);
        Meter(x+141,531,104,8,risk.Stocks/7,stock);
        Small(x+277,524,$"邻敌 {risk.HostileEdges} 格",hot?Gold:Muted,115);
        Box(x+120,468,1,77,Steel);Box(x+260,468,1,77,Steel);
    }

    private void AssessBreach(PocketRisk risk)
    {
        var contact=S.Battles.FirstOrDefault(b=>b.To==risk.Breach);
        if(contact!=null){BattleView(contact.Id);return;}
        var available=Side.Armies.Where(u=>Map[risk.Breach].Adjacent.Contains(u.At) && u.To==0 &&
            u.Org>.14 && u.Strength>.08 && u.RestUntil<=S.Day && !S.Battles.Any(b=>b.TakingPart(u.Id)))
            .OrderByDescending(u=>u.Supply*u.Org).Select(u=>u.Id).ToArray();
        if(available.Length==0){Notify("没有能立刻发起解围的相邻部队",true);return;}
        SelectForces(available);InspectTarget(risk.Breach);
    }

    private void DrawRetreat()
    {
        var all=Warnings;
        if(all.Length==0)return;
        var risk=all.FirstOrDefault(r=>r.At==_area)??all[0];
        var p=_map.Project(risk.At);
        if(risk.Breach!=0)
        {
            var target=_map.Project(risk.Breach);
            Arrow(p,target,Red,true);
            Ring(target.X,target.Y,16,Black,5);Ring(target.X,target.Y,16,Red,3);
            Icon("target",target.X,target.Y,19,White);
        }
        foreach(int tile in risk.Route)
        {
            var next=_map.Project(tile);
            Arrow(p,next,Gold);p=next;
        }
        foreach(var row in all)
        {
            var q=_map.Project(row.At);
            if(!VisibleMap.HasPoint(q))continue;
            float r=row.At==risk.At?32:22;
            Ring(q.X,q.Y,r,Op(Black,.9f),5);
            Ring(q.X,q.Y,r,RiskInk(row),2.8f);
            var pin=Rect(q.X-38,q.Y-r-30,76,24);
            if(!Reserve(pin))continue;
            bool hover=HitArea(pin,row.Name,()=>InspectPocket(row.At),row.Advice,tile:row.At);
            Bevel(pin.Position.X,pin.Position.Y,76,24,hover?Steel:Ink,RiskInk(row));
            CenterText(pin.Position.X,pin.Position.Y+2,76,row.Isolated?"被围":"受威胁",14,RiskInk(row),_bold);
        }
    }
}
