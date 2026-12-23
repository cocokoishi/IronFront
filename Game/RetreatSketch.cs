using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    // North-up survey of the actual cells, separate from the orbiting camera.
    // Changing the proposed road only redraws the markers on top of the chart.
    private const int SurveyW=420,SurveyH=185;
    private ImageTexture? _roadSurvey;
    private (GameState? world,int revision,int field,string side) _surveyKey;
    private float _surveyScale;
    private Vector2 SurveyDelta(int from,int to)
    {
        var dx=Map[to].X-Map[from].X;
        if(dx>Width/2)dx-=Width;
        if(dx<-Width/2)dx+=Width;
        return new(dx,Map[to].Y-Map[from].Y);
    }

    private void SurveyBackground(Country side,int origin)
    {
        var key=(S,S.Revision,origin,side.Tag);
        if(_surveyKey==key && _roadSurvey!=null)return;
        _surveyKey=key;
        float radiusX=19,radiusY=13;
        foreach(int at in Map[origin].Adjacent)
        {
            var d=SurveyDelta(origin,at);
            radiusX=Math.Max(radiusX,Math.Abs(d.X));radiusY=Math.Max(radiusY,Math.Abs(d.Y));
        }
        _surveyScale=Math.Min((SurveyW*.5f-29)/radiusX,(SurveyH*.5f-24)/radiusY);
        var pixels=new byte[SurveyW*SurveyH*3];
        var last=new int[SurveyW];
        for(int y=0;y<SurveyH;y++)
        {
            int left=0;
            float wy=Map[origin].Y+.5f+(y-SurveyH*.5f)/_surveyScale;
            for(int x=0;x<SurveyW;x++)
            {
                float wx=(Map[origin].X+.5f+(x-SurveyW*.5f)/_surveyScale+Width)%Width;
                int id=_map.Id((int)wx,(int)wy);
                int above=last[x];
                bool stroke=x>0 && left!=id || y>0 && above!=id;
                var control=Game.Controller(id);
                var baseInk=id==0?new Color("1c3945"):control==side?new Color("566955"):
                    side.Hostile(control.Tag)?new Color("815247"):Game.Allies(side,control)?new Color("41666a"):new Color("6d6a5c");
                float noise=(((x+1)*3967^(y+7)*1171^(x*y*17))&31)*.0029f;
                float relief=id==0?0:Math.Clamp((_map.Elevation(wx+1,wy+1)-_map.Elevation(wx-1,wy-1))*.12f,-.23f,.23f);
                var tone=baseInk*(1.02f+noise+relief);
                if(id!=0 && side.Hostile(control.Tag) && (x+y)%10<2)tone*=.82f;
                if(stroke)
                {
                    int previous=x>0 && left!=id?left:above;
                    tone=id!=0 && previous!=0 && Game.Controller(previous)!=control?new Color("dbba83"):tone*.52f;
                }
                else if(x%38==19 || y%38==17)tone*=.90f;
                int n=(y*SurveyW+x)*3;
                pixels[n]=(byte)tone.R8;pixels[n+1]=(byte)tone.G8;pixels[n+2]=(byte)tone.B8;
                left=last[x]=id;
            }
        }
        using var img=Image.CreateFromData(SurveyW,SurveyH,false,Image.Format.Rgb8,pixels);
        if(_roadSurvey==null)_roadSurvey=ImageTexture.CreateFromImage(img);else _roadSurvey.Update(img);
    }

    private void SketchExit(Country side,int origin,int target,float y,LandExit[]? options=null,WithdrawalLog? log=null)
    {
        SurveyBackground(side,origin);
        const int x=572;
        _pen.DrawTextureRect(_roadSurvey!,Rect(x,y,SurveyW,SurveyH),false);
        Frame(x,y,SurveyW,SurveyH,Black,2);
        Vector2 center=new(x+SurveyW*.5f,y+SurveyH*.5f);
        Vector2 Point(int to)=>center+SurveyDelta(origin,to)*_surveyScale;
        CenterText(x+4,y+2,28,"N",14,Paper,_bold,2);
        Tri(new(x+18,y+23),new(x+23,y+38),new(x+13,y+38),Op(White,.87f));
        foreach(int id in Map[origin].Adjacent)
        {
            var p=Point(id);
            if(id==target)continue;
            var order=Array.FindIndex(options??[],r=>r.To==id);
            if(order>=0)
            {
                _pen.DrawDashedLine(center,p,Op(Gold,.73f),1.6f,4);
                Dot(p.X,p.Y,10,Ink);Ring(p.X,p.Y,9,Brass);
                CenterText(p.X-10,p.Y-9,20,(order+1).ToString(),13,Paper,_bold,1);
                HitArea(Rect(p.X-12,p.Y-12,24,24),"退路标记 "+AtName(id),()=>{
                    _supportChoice=id;_supportPage=order/3;
                },options![order].Summary+"\n点击选用此路");
            }
            else if(side.Hostile(Game.Controller(id).Tag))
            {
                Dot(p.X,p.Y,7,Ink);Icon("close",p.X,p.Y,11,Red);
            }
            else if(Map[id].IsHub)
            {
                Dot(p.X,p.Y,5,Black);
                Dot(p.X,p.Y,3,Paper);
            }
        }
        int via=log?.Diverted??0;
        var prev=via>0?Point(via):center;
        if(via>0)
        {
            Arrow(center,prev,Red,true);Dot(prev.X,prev.Y,5,Red);
            Ring(prev.X,prev.Y,7,Black,2);
        }
        if(target!=0)
        {
            var dest=Point(target);
            float dist=prev.DistanceTo(dest);
            if(dist>=23)Arrow(prev, dest.MoveToward(prev,11),Gold);
            else _pen.DrawLine(prev,dest,Gold,3,true);
            Dot(dest.X,dest.Y,10,Ink);Ring(dest.X,dest.Y,9,Gold,2);
            int order=Array.FindIndex(options??[],r=>r.To==target);
            if(order>=0)CenterText(dest.X-10,dest.Y-9,20,(order+1).ToString(),13,Gold,_bold,1);
            else Dot(dest.X,dest.Y,4,Gold);
            if(log is {Outcome:"marching"})
            {
                var troop=Game.C(log.Tag).Armies.Find(a=>a.Id==log.Unit);
                int start=troop?.Depart??log.Start;
                float t=Math.Clamp((float)(S.Day-start)/Math.Max(1,log.Arrival-start),0,1);
                var position=prev.Lerp(dest,t);
                Ring(position.X,position.Y,10,Paper,2);Dot(position.X,position.Y,5,Gold);
            }
            float left=Math.Clamp(dest.X-70,x+4,x+SurveyW-144);
            float top=dest.Y+(dest.Y>center.Y?10:-32);
            CenterText(left,top,140,AtName(target),14,White,_bold,2);
        }
        Dot(center.X,center.Y,11,Ink);Ring(center.X,center.Y,10,Red,2);
        Icon("target",center.X,center.Y,13,Paper);
        Small(x+11,y+SurveyH-26,"现控制线",Op(Paper,.92f),98);
        HitArea(Rect(1005,y,285,SurveyH),"阵地图例",null,
            "北向上。参战地以红圈标出，金箭头为撤离方向，斜纹是当前敌占地。\n数字与邻格选项对应。只显示地图控制权，不推测敌军部署。");
    }
}
