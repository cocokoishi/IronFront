using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private bool _showLine;
    private Contingent? _viewCorps;
    private int _linePage;
    private static readonly Rect2 LinePanel=new(554,102,756,783);

    private void InspectLine(Engagement battle,Contingent? focus=null)
    {
        _viewCorps=focus??battle.Troops.FirstOrDefault(t=>t.Left<0 && t.Tag==S.Player && t.Committed>0)
            ??battle.Troops.FirstOrDefault(t=>t.Left<0 && t.Tag==S.Player)
            ??battle.Troops.FirstOrDefault(t=>t.Left<0)??battle.Troops.FirstOrDefault();
        _showSupport=false;_showLine=true;_linePage=0;
        RequestInterface();
    }

    private void ReadLine(Engagement b,bool preview)
    {
        if(!_showLine)return;
        HitArea(LinePanel,"战斗序列");
        Plate(554,102,756,783);
        Casting(562,110,740,50,Iron);
        Badge(12,592,135,34);
        LabelAt(617,116,"战斗序列",23,Bone,140,_bold);
        string label=preview?"战前评估":b.Active?"作战日  "+(b.Last-b.Begin+1):"战斗结束";
        Right(1244,121,$"{AtName(b.To)}     {label}    /    {b.Width} 正面",17,Gold,_bold,485);
        Button(1258,118,35,34,"",()=>_showLine=false,"收起战斗序列   Esc",glyph:"close");
        if(b.Troops.Count==0)
        {
            CenterText(578,311,704,"这场战斗还没有部队进入阵地",19,Muted);
            return;
        }
        if(_viewCorps==null || !b.Troops.Contains(_viewCorps))_viewCorps=b.Troops[0];
        var focus=_viewCorps;
        bool finished=!preview && !b.Active;
        bool owns=!preview && b.Active && focus.Left<0 && Player?.Tag==focus.Tag;
        DrawFrontage(b,true,170,focus);
        DrawFrontage(b,false,280,focus);
        int index=b.Troops.IndexOf(focus);
        void Cycle(int step)=>InspectLine(b,b.Troops[(index+step+b.Troops.Count)%b.Troops.Count]);
        Bevel(572,391,720,71,Gun,Black);
        var ink=focus.Role=="defend"?DefenseInk:AttackInk;
        Box(573,392,5,69,ink);
        Button(584,408,33,37,"",()=>Cycle(-1),"上一支部队",glyph:"prev");
        Button(1245,408,35,37,"",()=>Cycle(1),"下一支部队",glyph:"next");
        Flag(focus.Tag,630,405,41,25);
        CenterText(619,434,64,$"{index+1} / {b.Troops.Count}",14,Gold,_mono);
        LabelAt(687,399,focus.Name,20,White,269,_bold);
        LabelAt(687,430,$"{focus.Officer}   ·   {AtName(focus.At)}   ·   {focus.Template}",15,Muted,360);
        string role=focus.Left>=0?"已撤出":focus.Role switch {"support"=>"支援","lead"=>"主攻","attack"=>"协攻",_=>"防守"};
        Right(1226,402,$"{role}  {focus.Committed} / {focus.Divisions} 师    轮换 {focus.Reliefs} 次",16,Gold,_bold,270);
        if(owns && focus.Role=="attack" && !b.Landing)
            Button(1092,425,132,30,"接替主攻",()=>RunFor($"rotation {focus.Unit} lead"),
                "原主攻接着协攻。换到另一条路时，进度以接替者的实际参战时间为限。",size:15);
        else Right(1226,431,$"每师宽度 {focus.PerDivision}",15,Paper,_zh,170);
        DrawRosterRows(b,focus,owns);
        Rule(572,771,720);
        if(owns)
        {
            LabelAt(576,787,"参战次序",16,Gold,95,_bold);
            void Schedule(float x,string order,string hint)
            {
                Button(x,780,135,36,Simulation.DutyName(order),()=>RunFor($"rotation {focus.Unit} {order}"),hint,
                    active:focus.Rotation==order,size:16);
            }
            Schedule(681,"priority","本军先占用可用正面，再由其他部队填补空位");
            Schedule(824,"auto","不同部队按师轮流展开。疲惫的师会在有预备队时自动轮换");
            Schedule(967,"reserve","其他部队先展开，本军只填补空余位置。仍有可能参战");
            bool ready=focus.Swap==0 && focus.ReliefTarget(S.Day+1,hour:S.Hour)>0;
            Button(1110,780,179,36,focus.Swap==0?"换下最疲惫的师":$"待换  第 {focus.Swap} 师",
                ready?()=>RunFor($"rotation {focus.Unit} swap"):null,ready?"下一次交火前派本军预备师接替":"需要可接替的预备师，一天可指定一次",
                active:ready,size:16);
        }
        else
        {
            string note=preview?"部署按现有兵力推算，开战后可指定梯队和轮换。":
                finished?"战斗已结束，这里保留的是各部最后一次参战记录。":
                focus.Left>=0?"该部已撤离战斗。":"可以查看交战情况，只有本国部队能接收命令。";
            CenterText(579,789,705,note,17,Gold);
        }
        string status=focus.Swap>0 && owns?$"下次交火前，第 {focus.Swap} 师撤至后方休整。已发生的伤亡仍然保留。":
            owns?"点击前线师的轮换按钮，下次交火前由本军预备师接替。参战顺序也会在次日生效。":
            "上方每格代表一个师，横向长度代表占用正面。点选格子查看部队。";
        Para(577,831,712,status,16,Paper,2,2);
    }

    private void DrawFrontage(Engagement battle,bool attack,float y,Contingent focus)
    {
        var wing=attack?battle.Assault:battle.Garrison;
        string tag=attack?battle.Attacker:battle.Defender;
        var ink=attack?AttackInk:DefenseInk;
        const float start=579,span=706;
        Bevel(572,y,720,102,Inset,Black);
        Picture(attack?3:8,Rect(573,y+1,718,100),new Color(.22f,.22f,.21f));
        Box(574,y+1,718,29,ink.Darkened(.69f));
        Flag(tag,584,y+5,32,19);
        LabelAt(626,y+3,(attack?"攻方   ":"守方   ")+Name(tag),16,White,224,_bold);
        Right(1281,y+3,$"正面 {wing.Width} / {battle.Width}     前线 {wing.Divisions} 师    预备 {wing.Reserve} 师",16,Paper,_bold,428);
        float step=span/Math.Max(1,battle.Width);
        for(int i=0;i<=battle.Width;i+=5)
        {
            float x=start+i*step;
            Stroke(x,y+89,x,y+(i%10==0?97:94),Op(Paper,.59f));
        }
        float left=start;
        foreach(var t in battle.Troops)
        {
            if((t.Role=="defend")==attack || t.Left>=0 && t.Left<battle.Last)continue;
            for(int n=0;n<t.Line.Length;n++)
            {
                int number=n+1;
                var part=t.Line[n];
                if(!part.OnLine)continue;
                float width=Math.Min(t.PerDivision*step,start+span-left);
                if(width<4)break;
                string tip=$"{t.Name} · 第 {number} 师    {Simulation.UnitName(t.Type)}\n"+
                    $"正面 {t.PerDivision}   组织度 {part.Org:P0}   兵力 {part.Strength:P0}\n点选查看本军全部前线师与预备师";
                bool hot=HitArea(Rect(left,y+34,width-1,53),$"{t.Name} 第 {number} 师",
                    ()=>{InspectLine(battle,t);_linePage=(number-1)/6;},tip);
                var tone=ink.Darkened(focus==t || hot?.37f:.63f);
                Bevel(left,y+34,width-2,53,tone,focus==t?Gold:hot?White:Black);
                if(width>116)
                {
                    UnitMark(t.Type,left+17,y+52,20,Paper);
                    LabelAt(left+34,y+40,t.Name,15,Paper,width-72,_bold);
                    Right(left+width-10,y+40,number.ToString("00"),16,White,_mono,27);
                }
                else if(width>47)
                {
                    UnitMark(t.Type,left+width/2-13,y+53,Math.Min(23,width*.36f),Paper);
                    CenterText(left+width/2,y+41,width*.47f,number.ToString(),17,White,_mono,1);
                }
                else if(width>21)UnitMark(t.Type,left+width/2-1,y+53,Math.Min(20,width-10),Paper);
                if(width>=11)
                {
                    Box(left+1,y+35,width-4,3,Ribbon(t.Leader));
                    Meter(left+3,y+68,width-8,7,part.Org,part.Org<.3?Red:Green);
                    Meter(left+3,y+76,width-8,6,part.Strength,Gold);
                }
                left+=width;
            }
        }
        if(start+span-left>47)
        {
            Bevel(left,y+34,start+span-left,53,Op(Ink,.55f),Line,true);
            string label=wing.Divisions==0?"没有部队展开":$"余 {Math.Max(0,battle.Width-wing.Width)}";
            CenterText(left+1,y+49,start+span-left-2,label,15,Muted);
        }
    }
    private void DrawRosterRows(Engagement battle,Contingent focus,bool owns)
    {
        int count=focus.Line.Length;
        _linePage=Math.Clamp(_linePage,0,Math.Max(0,(count-1)/6));
        int at=battle.Active?Game.TotalHours:battle.Finish*24+battle.FinishHour;
        int pos=_linePage*6;
        Box(573,468,718,29,Ink);
        LabelAt(582,471,"师序",15,Muted,86);
        LabelAt(673,471,"状态",15,Muted,88);
        LabelAt(768,471,"组织度",15,Muted,112);
        LabelAt(893,471,"兵力",15,Muted,95);
        Right(1072,471,"交火",15,Muted,_zh,60);
        Right(1181,471,"累计伤亡",15,Muted,_zh,97);
        CenterText(1194,471,90,"接替",15,Muted);
        for(int n=pos;n<Math.Min(count,pos+6);n++)
        {
            int number=n+1;
            var part=focus.Line[n];float y=499+38*(n-pos);
            var color=part.Broken?Red:part.OnLine?Paper:part.ReadyAt>at?Gold:Blue;
            int remaining=part.ReadyAt-at;
            string status=focus.Swap==number?"待轮换":part.StateAt(at/24,at%24);
            bool wait=remaining>0 && !part.Broken && !part.OnLine;
            if(wait)status+=$" {remaining} 时";
            string tip=$"{focus.Name} · 第 {number} 师    {status}\n"+
                $"本轮损失 {part.LastLoss:N0} 人    组织度下降 {part.LastShock:P1}\n"+
                (part.OnLine?"已投入这个作战日的火力交换":part.Broken?"兵力或组织度不足，须先整补":
                    remaining>0?$"{Simulation.AtHour(part.ReadyAt)} 可参战，通信和补给会影响集结时间":"有可用正面时即可参战");
            bool over=HitArea(Rect(573,y,718,36),$"梯队 第 {number} 师",null,tip);
            Box(573,y,718,36,over?Worn:n%2==0?Gun:BoardInk);
            Box(574,y+1,3,34,part.OnLine?Green:part.Broken?Red:Line);
            LabelAt(582,y+6,$"第 {number} 师",16,White,86,_bold);
            LabelAt(673,y+6,status,15,color,92);
            Meter(766,y+13,61,10,part.Org,part.Org<.26?Red:Green);
            Right(877,y+7,$"{part.Org:P0}",15,Paper,_mono,49);
            Meter(892,y+13,61,10,part.Strength,Gold);
            Right(1003,y+7,$"{part.Strength:P0}",15,Paper,_mono,49);
            Right(1072,y+6,$"{part.Hours} 时",15,Muted,_zh,65);
            Right(1181,y+7,$"{part.Loss:N0}",15,part.Loss>0?Red:Muted,_mono,96);
            if(owns && part.OnLine)
            {
                bool ready=focus.Swap==0 && focus.ReliefTarget(S.Day+1,number,S.Hour)>0;
                Button(1202,y+3,78,30,focus.Swap==number?"已安排":"轮换",
                    ready?()=>RunFor($"rotation {focus.Unit} swap {number}"):null,
                    ready?$"指定第 {number} 师休整，由预备师接替":focus.Swap>0?"当日已下达轮换命令":"24 小时内没有能接防的预备师",size:15);
            }
            else CenterText(1194,y+5,90,part.OnLine?"—":part.CanJoin(at/24,at%24)?"可用":"整备中",15,Muted);
        }
        if(count==0)CenterText(586,557,692,"旧战报没有分师记录。进行中的战斗将在下次交火时建档。",16,Muted);
        LabelAt(578,740,$"可接替 {focus.Fresh(at/24,at%24)} 师     全军组织度 {focus.Org:P0}    损失 {focus.Loss:N0} 人",16,Paper,483);
        if(count>6)Pager(1075,733,210,_linePage,count,6,p=>_linePage=p);
    }
}
