using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private Node2D _signals=null!;
    private double _rise=-1,_lastSignal;
    private Vector2 _pointPulse;
    private double _markedAt=-10;
    private int _lineFrom=-1,_lineTo=-1;
    private int _lineRevision=-1;
    private GameState? _lineWorld;
    private List<int> _preview=[];
    private bool _liveSignal,_objectivePreview;
    private float Slide=>_rise<0?1:Mathf.SmoothStep(0,.18f,(float)(_now-_rise));
    private void AnimateUi()
    {
        if(_rise>=0)
        {
            if(Slide>=1)_rise=-1;
            RequestInterface();
        }
        bool draw=_modal=="" && !_atlasOnly && _screen==Screen.Campaign &&
            (PassageOpen || WaybillOpen || _selecting || _drawingLine || _panel=="supply" && _tab!=0 || S.Exercise is {Finished:false} || _team.Count>0 || _now-_markedAt<.5 ||
            S.Battles.Count>0 && _flares.Count>0 && _map.Mode is not (6 or WarTable.NavalMode) && _panel!="supply" ||
            S.FieldPlans.Any(p=>p.Running && p.Tag==S.Player) || Player!=null && Player.Armies.Any(a=>a.Order!="auto" && a.Route.Count>0));
        if(draw!=_liveSignal || draw && (_now-_lastSignal>=.045 || Recording))
        {
            _lastSignal=_now;_liveSignal=draw;
            if(Buffered)_signals.QueueRedraw();else QueueRedraw();
        }
    }
    private void MapPulse(Vector2 pos)
    {
        _markedAt=_now;_pointPulse=pos;
        _signals.QueueRedraw();
    }

    private void DrawSignals()
    {
        if(!HasMap || _screen!=Screen.Campaign || _modal!="" || _atlasOnly)return;
        var before=_pen;
        if(Buffered)_pen=_signals;
        var t=(float)_now;
        if(_panel=="supply" && _tab!=0)DrawDispatch(t);
        if(WaybillOpen)TraceFreight(t);
        if(PassageOpen && _map.Mode==WarTable.NavalMode && _trip!=null && _course!=null)ConvoySignal(_trip,_course,t);
        if(_selecting && _pointer.DistanceTo(_box)>6)
        {
            Rect2 rect=new Rect2(_box,_pointer-_box).Abs();
            _pen.DrawRect(rect,Op(new Color("91c3ae"),.15f));
            _pen.DrawRect(rect,Black,false,3);_pen.DrawRect(rect,Gold,false,1.35f);
            var group=BoxUnits(rect);
            var n=Side.Armies.Where(a=>group.Contains(a.Id)).Sum(a=>a.Divisions);
            string title="选取 "+n+" 师";
            Bevel(rect.End.X+7,rect.End.Y+7,102,27,Ink,Brass);
            CenterText(rect.End.X+9,rect.End.Y+9,98,title,14,Gold,_bold);
        }
        if(S.Exercise is {Finished:false} lesson && !S.Battles.Any(b=>b.To==lesson.Goal))
        {
            var goal=_map.Project(lesson.Goal);
            float wave=1+(float)Math.Sin(_now*3.3);
            if(Full.HasPoint(goal))for(int i=0;i<4;i++)
            {
                float angle=i*Mathf.Pi/2+.36f;
                _pen.DrawArc(goal,24+2*wave,angle,angle+.92f,12,Op(Black,.74f),4.6f,true);
                _pen.DrawArc(goal,24+2*wave,angle,angle+.92f,12,Gold,2.5f,true);
            }
        }
        if(_now-_markedAt<.46)
        {
            float u=(float)((_now-_markedAt)/.46);
            Ring(_pointPulse.X,_pointPulse.Y,8+30*u,Op(Bone,.94f*(1-u)),2.5f);
        }
        if(Player!=null)
        {
            if(DrawsFront && _lineStart>0)LinePreview();
            MovingArrows(t);
            var battalions=Chosen;
            foreach(var unit in Player.Armies)
            {
                if(unit.Afloat)continue;
                bool selected=_team.Contains(unit.Id);
                if(!selected && unit.Order=="auto")continue;
                var map=_field.Seat(unit);
                var point=_map.Project(map.X,map.Y,_map.Ground(map.X,map.Y));
                if(Full.HasPoint(point) && selected && !AtPosts && (_team.Count<=5 || unit.Id==_army))
                {
                    float r=Math.Clamp(12+_map.Zoom*2.05f,14,35);
                    var ink=Ribbon(unit.Leader);
                    for(int arc=0;arc<4;arc++)
                    {
                        float a=t*1.15f+arc*Mathf.Pi/2;
                        _pen.DrawArc(point,r,a,a+.88f,11,Op(Black,.84f),5.2f,true);
                        _pen.DrawArc(point,r,a,a+.88f,11,ink.Lightened(.26f),2.75f,true);
                    }
                }
                if(unit.Route.Count==0 || _map.Zoom<.47f)continue;
                bool engaged=Game.Encounter(unit.Id)!=null;
                if(engaged && (!selected || unit.Order!="attack" || unit.Route.Count<2))continue;
                // Group deployment routes are drawn below the counters and
                // their labels. Keep the live chevrons for individual orders.
                if(unit.FieldPlan>0 && _map.Mode is not (6 or WarTable.NavalMode))continue;
                var ink2=selected?Gold:Green;
                float advance=t*38;
                int previous=unit.At;
                foreach(var id in unit.Route)
                {
                    Vector2 next=_map.Project(id);
                    float length=point.DistanceTo(next);
                    if(!(engaged && previous==unit.At) && length>2 && length<2400 && (Full.Grow(75).HasPoint(point) || Full.Grow(75).HasPoint(next)))
                    {
                        if(unit.Order=="attack" && Side.Hostile(Game.R(id).Control))ink2=Red;
                        if(Map[previous].Adjacent.Contains(id))Direction(point,next,advance,ink2,selected);
                        else _pen.DrawDashedLine(point,next,Blue,2.5f,9,true,true);
                    }
                    advance-=length;point=next;previous=id;
                    if(selected && unit.Id==_army && unit.Order=="attack" && Full.HasPoint(next))
                    {
                        if(id==unit.Objective)Ring(next.X,next.Y,11,PlanGold,2.6f);
                        if(id==unit.Route[^1] && unit.Route.Count>1)Ring(next.X,next.Y,17,Red,3);
                    }
                }
            }
            var front=battalions.Where(a=>a.FieldPlan==0 && a.Order is "front" or "plan" && a.Front>0).ToArray();
            if(front.Length>=2 && _order!="line")DrawDeployment(front);
            if(ArmyTools)OrderFeedback(battalions);
        }
        if(_map.Zoom>.57f && _map.Mode!=WarTable.NavalMode)
        foreach(var marker in _flares)
        {
            if(marker.Events.Length!=1 || _map.Mode==6 || _panel=="supply")continue;
            if(_flares.Count>5 && marker.Battle.Id!=_engagement && !_team.Contains(marker.Battle.Lead))continue;
            var battle=marker.Battle;
            var at=marker.Box.GetCenter()+(UseChart?_chartOffset-_startOffset:Vector2.Zero);
            if(!Full.HasPoint(at))continue;
            float u=(t*.71f+battle.Lead*.161f)%1;
            var color=Game.GroundBattleShared(battle)?
                battle.Unopposed?(TakingOffense(battle,S.Player)?Blue:Red):
                (TakingOffense(battle,S.Player)==(battle.Forecast>=.5)?Green:Red):Brass;
            Ring(at.X,at.Y,marker.Box.Size.X*.5f+u*9,Op(color,.91f*(1-u)),2);
        }
        _pen=before;
    }

    private void Direction(Vector2 a,Vector2 b,float phase,Color col,bool chosen)
    {
        if(a.DistanceTo(b)<1)return;
        _pen.DrawLine(a,b,Op(Black,.76f),chosen?6:4,true);
        _pen.DrawLine(a,b,Op(col,chosen?.88f:.68f),chosen?3.2f:1.8f,true);
        float d=a.DistanceTo(b);
        var dir=a.DirectionTo(b);
        for(float s=Mathf.PosMod(phase,38);s<d;s+=38)
        {
            var p=a+dir*s;
            var wing=dir.Orthogonal()*(chosen?4.5f:3.3f);
            var end=p+dir*3;
            _pen.DrawLine(p-dir*3+wing,end,Paper,2,true);
            _pen.DrawLine(p-dir*3-wing,end,Paper,2,true);
        }
        if(chosen)Dot(b.X,b.Y,3,Paper);
    }

    private void DrawDeployment(Army[] units)
    {
        int first=units[0].Front;
        int last=units.MaxBy(a=>Distance(first,a.Front))!.Front;
        first=units.MaxBy(a=>Distance(last,a.Front))!.Front;
        if(first==last)return;
        RenderLine(first,last,false);
    }
    private void LinePreview()
    {
        int end=HoveredOrderTile();
        var start=_map.Project(_lineStart);
        if(AttackLine && Unit!=null)
        {
            bool across=Game.Allies(Side,Game.Controller(_lineStart));
            if(end>0 && !Game.Allies(Side,Game.Controller(end)) && (across || Game.Controller(end)==Game.Controller(_lineStart)))
            {
                var origin=across?start:_map.Project(Unit.Front>0?Unit.Front:Unit.At);
                if((_order=="phase" || _order=="plan" && Input.IsKeyPressed(Key.Shift)) &&
                    ActivePlan() is {Offensive:true,Finished:<0} p)
                {
                    var last=p.Following.Count==0?p.Goals:p.Following[^1].Goals;
                    origin=_map.Project(last[last.Length/2]);
                }
                var point=_map.Project(end);
                CampaignArrow(origin,across?point:start.Lerp(point,.5f),PlanGold,_order=="thrust",true);
                Ring(point.X,point.Y,15,PlanGold,3);
                if(!across && end!=_lineStart)RenderLine(_lineStart,end,true);
                return;
            }
        }
        else if(end>0 && end!=_lineStart && Game.Friendly(Player!,end) && Game.Friendly(Player!,_lineStart))
        {RenderLine(_lineStart,end,true);return;}
        _pen.DrawDashedLine(start,_pointer,end==_lineStart?Gold:Red,2,7,true,true);
    }
    private void RenderLine(int start,int end,bool drafting)
    {
        if(_lineFrom!=start || _lineTo!=end || _lineWorld!=S || _lineRevision!=S.Revision || _objectivePreview!=AttackLine)
        {
            _objectivePreview=AttackLine;
            _preview=AttackLine?Game.ObjectiveLine(start,end):Game.DefensiveLine(Player!,start,end);
            _lineFrom=start;_lineTo=end;_lineRevision=S.Revision;_lineWorld=S;
        }
        if(_preview.Count<2)return;
        var ink=drafting?Gold:Ribbon(Unit?.Leader??1).Lightened(.28f);
        for(int i=1;i<_preview.Count;i++)
        {
            var a=_map.Project(_preview[i-1]);var b=_map.Project(_preview[i]);
            if(a.DistanceTo(b)>1970 || !Full.Grow(80).HasPoint(a) && !Full.Grow(80).HasPoint(b))continue;
            _pen.DrawLine(a,b,Op(Black,.77f),8,true);
            _pen.DrawLine(a,b,ink,4.4f,true);
            var v=a.DirectionTo(b).Orthogonal()*7;
            _pen.DrawLine(a-v,a+v,ink,2.3f,true);
        }
        foreach(int id in new[]{start,end})
        {
            var point=_map.Project(id);
            Ring(point.X,point.Y,9,Black,5);
            Ring(point.X,point.Y,9,ink,3);
        }
        if(drafting)
        {
            var tip=new Vector2(Math.Clamp(_pointer.X+17,5,1270),Math.Clamp(_pointer.Y-45,93,845));
            Bevel(tip.X,tip.Y,291,34,Ink,Gold);
            CenterText(tip.X+3,tip.Y+5,285,$"{AtName(start)} — {AtName(end)}   {_preview.Count} 地块",15,Paper);
        }
    }
}
