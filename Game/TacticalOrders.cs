using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private static (string art,string detail) MethodInfo(string code)=>code switch
    {
        "probe"=>("operations","降低损耗，换取情报"),
        "barrage"=>("artillery","压制回击，火力 +25%"),
        "breach"=>("engineer","削减 48% 地形加成"),
        "flank"=>("combined","多路推进速度 +28%"),
        "dig"=>("border","阻滞突破，火力 +14%"),
        "elastic"=>("infantry","让出纵深，损耗 −32%"),
        "screen"=>("radio","防包抄，掩护 +18%"),
        _=>("armor","反制工兵，火力 +20%")
    };

    private static string TacticTitle(BattleWing wing)=>wing.Tactic==""?"常规部署":Simulation.FieldMethods[wing.Tactic].Name;
    private static string MethodHint(BattleMethod method)
    {
        var counters=Simulation.FieldMethods.Values.Where(other=>other.Counter==method.Code).Select(other=>other.Name);
        string avoid=string.Join("、",counters);
        return $"{method.Name}   {method.Cost} 指挥点   携行物资 {method.Stock:0.##} 天\n"+
            $"下个整点生效，持续 {method.Days} 天。{method.Effect}"+
            (method.Counter==""?"":"\n克制 "+Simulation.FieldMethods[method.Counter].Name)+
            (avoid==""?"":"\n受制于 "+avoid);
    }

    private void ContactMethods(Engagement b)
    {
        var choices=Player!=null && b.Active?Game.Tactics(Player,b):[];
        if(choices.Length==0)
        {
            Section(31,576,503,"战术记录",b.Instructions.Count+" 项命令");
            if(b.Instructions.Count==0)
            {
                Small(38,622,b.Active?"本场按常规部署作战，指挥方可在此下令。":"战斗期间没有战术命令。",Muted,484);
                return;
            }
            int first=LimitPage(b.Instructions.Count,4);
            for(int i=0;i<4 && first+i<b.Instructions.Count;i++)
            {
                var item=b.Instructions[b.Instructions.Count-first-i-1];
                var method=Simulation.FieldMethods[item.Code];
                float y=607+i*34;
                Flag(item.Tag,36,y+5,32,20);
                LabelAt(80,y+4,method.Name,15,Bone,134,_bold);
                Small(209,y+4,$"{Simulation.AtHour(item.StartsAt)[5..]} 至 {Simulation.AtHour(item.EndsAt)[5..]}",Muted,248);
                Right(530,y+4,item.Automatic?"参谋部":"手动",14,Gold,_zh);
                HitArea(Rect(31,y,503,33),method.Name,null,MethodHint(method)+$"\n消耗 {item.Cargo:0.0} 师日物资");
            }
            if(b.Instructions.Count>4)Pager(31,748,503,_page,b.Instructions.Count,4,v=>_page=v);
            return;
        }

        var active=b.CurrentOrder(S.Player,S.Day,S.Hour);
        for(int i=0;i<choices.Length;i++)
        {
            var option=choices[i];var method=option.Method;
            float x=31+i%2*254,y=573+i/2*78;
            bool selected=active?.Code==method.Code;
            var hint=MethodHint(method);
            string why=option.Block;
            var rect=Rect(x,y,249,72);
            bool hot=HitArea(rect,method.Name,option.Available?()=>RunFor($"tactic {b.To} {method.Code}"):null,
                hint+(why!=""?"\n"+why:""));
            var fill=selected?Olive:hot && option.Available?Steel:option.Available?Gun:Inset;
            Bevel(x,y,249,72,fill,hot || selected?Brass:Line,selected);
            var (art,detail)=MethodInfo(method.Code);
            ProjectArt(art,Rect(x+5,y+7,57,57),!option.Available && !selected);
            LabelAt(x+66,y+6,method.Name,16,option.Available || selected?White:Muted,104,_bold);
            Right(x+239,y+7,selected?"已下令":$"{method.Cost} 点",14,selected?Green:Brass,_zh,68);
            string title=selected && active!=null?active.StartsAt>Game.TotalHours?"下个整点生效":$"至 {Simulation.AtHour(active.EndsAt)[5..]}":
                !option.Available && active==null?why:detail;
            LabelAt(x+66,y+36,title,14,selected?Bone:option.Available?Paper:Muted,174);
        }
        var note=active==null?"点选战术，下个整点执行。悬停查看消耗和克制关系。":
            $"{Simulation.FieldMethods[active.Code].Name}   {Simulation.AtHour(active.StartsAt)[5..]} 至 {Simulation.AtHour(active.EndsAt)[5..]}   已扣 {active.Cost} 指挥点";
        Small(34,737,note,active==null?Muted:Gold,499);
    }

    private void TacticsLine(Engagement b)
    {
        string line="攻  "+TacticTitle(b.Assault)+(b.Assault.Countered?" ↓":"")+"     守  "+
            TacticTitle(b.Garrison)+(b.Garrison.Countered?" ↓":"");
        bool hot=HitArea(Rect(31,784,346,31),"当前战术",()=>{_tab=4;_page=0;},
            $"实际运用中的战术。↓ 表示被对方克制。\n攻方战术火力 ×{b.Assault.TacticalFire:0.00}   守方 ×{b.Garrison.TacticalFire:0.00}"+
            $"\n地形防御 ×{b.Terrain:0.00}   推进修正 ×{b.Assault.Tempo*b.Garrison.Tempo:0.00}");
        if(hot)Box(31,784,346,31,Worn);
        LabelAt(34,788,line,15,hot?Gold:Bone,339);
    }
}
