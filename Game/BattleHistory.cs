using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private void BattleHistory(Engagement battle)
    {
        var log=Game.FireReports(battle);
        if(log.Count==0)
        {
            Small(37,590,"暂无战况，交火后将逐时更新。",Muted,494);
            return;
        }
        int last=log.Count-1;
        _page=Math.Clamp(_page,0,last);
        int index=last-_page;
        var day=log[index];
        const float left=45,top=602,width=473,height=74;
        float PositionX(int i)=>last==0?left+width/2:left+i*width/last;
        Vector2 Plot(int i,double n)=>new(PositionX(i),top+height*(1-(float)n));
        bool hot=HitArea(Rect(31,593,503,99),"逐日曲线",()=>
        {
            int selection=(int)Math.Round((_pointer.X-left)/width*last);
            _page=Math.Clamp(last-selection,0,last);
        },"点选日期或滚动查看。右键回到最近一天。\n进度按当天结束时统计，组织度、补给和参战师取自当日投入。",()=>_page=0);
        Bevel(31,593,503,99,Inset,hot?Brass:Black,true);
        for(int i=0;i<3;i++)Rule(left,top+height*.5f*i,width);
        void KeyAt(int x,string label,Color ink)
        {
            Box(x,578,12,4,ink);LabelAt(x+18,568,label,14,Bone,139);
        }
        var attacker=new Color("f08263");var defender=new Color("74cee0");
        KeyAt(38,"攻方组织度",attacker);KeyAt(172,"守方组织度",defender);
        KeyAt(305,"推进",Gold);Right(529,568,(index==last && battle.Pending!=null?"本日  ":"")+$"{index+1} / {log.Count}",14,White);
        void DrawLine(Func<EngagementDay,double> read,Color ink)
        {
            for(int i=1;i<log.Count;i++)
            {
                var a=Plot(i-1,read(log[i-1]));var b=Plot(i,read(log[i]));
                _pen.DrawLine(a,b,Op(Black,.8f),4.4f,true);
                _pen.DrawLine(a,b,ink,2.4f,true);
            }
            var p=Plot(index,read(day));
            Dot(p.X,p.Y,5,Black);Dot(p.X,p.Y,3.7f,ink);
        }
        int step=1+last/16;
        for(int i=0;i<log.Count;i+=step)Box(PositionX(i),top+height+4,1,5,Muted);
        Box(PositionX(index)-.75f,top-3,1.5f,height+9,Op(White,.64f));
        DrawLine(d=>d.AttackerOrg,attacker);DrawLine(d=>d.DefenderOrg,defender);DrawLine(d=>d.Advance,Gold);
        Button(31,699,35,30,"",index==0?null:()=>_page++,"前一天",glyph:"prev");
        Button(499,699,35,30,"",index==last?null:()=>_page--,"后一天",glyph:"next");
        CenterText(68,700,428,$"{Format(day.Day,day.Hour)}  {day.Weather}  推进 {day.Advance:P0}  火力 {day.Share:P0}",16,Gold,_bold);
        void ReadWing(float x,bool leftWing)
        {
            int committed=leftWing?day.CommittedA:day.CommittedB;
            double casualties=leftWing?day.LostA:day.LostB;
            string code=leftWing?day.AttackOrder:day.DefenseOrder;
            string order=code==""?"常规":Simulation.FieldMethods[code].Name;
            var tone=leftWing?attacker:defender;
            double org=leftWing?day.AttackerOrg:day.DefenderOrg;
            double supply=leftWing?day.AttackerStock:day.DefenderStock;
            LabelAt(x,732,$"{order}  {committed} 师   损失 {K(casualties)} 人",14,tone,248,_bold);
            var air=leftWing?day.AirA:day.AirB;
            var kit=leftWing?day.GearA:day.GearB;
            LabelAt(x,755,$"组织 {org:P0}   补给 {supply:P0}   飞行 {air?.Sorties??0:0} 架次",14,Paper,249);
            double fired=leftWing?day.FireA:day.FireB,requested=leftWing?day.NeedA:day.NeedB;
            HitArea(Rect(x,731,247,46),"当日损耗",()=>OpenSupport(1),
                $"当天损失    {kit.Text}\n开火用弹 {fired:N1} / {requested:N1} 份\n接敌 {air?.OnTarget??0:0.0} 架次    损机 {air?.Lost??0:0.00}    对地造成伤亡 {air?.GroundLoss??0:N0} 人\n点击查看全场战损");
        }
        ReadWing(35,true);ReadWing(295,false);
    }
}
