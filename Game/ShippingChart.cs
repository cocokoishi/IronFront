using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private void PassageMap(PassageReport trip,SeaCourse course)
    {
        var line=course.Points;
        double distance=_aboard?.Convoy is {} lift?lift.Progress(_aboard,S.Day)*course.Length:0;
        if(!trip.AtSea || _map.Zoom<2.95f)
        for(int i=1;i<line.Length;i++)
        {
            var a=line[i-1];var b=line[i];
            if(Math.Abs(a.X-b.X)>Width*.5)continue;
            var p=_map.Project((float)a.X,(float)a.Y,0);
            var q=_map.Project((float)b.X,(float)b.Y,0);
            if(!VisibleMap.Grow(300).HasPoint(p) && !VisibleMap.Grow(300).HasPoint(q) &&
                !VisibleMap.Intersects(new Rect2(p,q-p).Abs()))continue;
            bool past=trip.AtSea && a.Km<distance;
            var ink=trip.Danger>=.44 && course.Sector((a.Km+b.Km)/Math.Max(1,2*course.Length))==trip.Weakest?Red:Gold;
            _pen.DrawLine(p,q,Op(Black,.86f),6.2f,true);
            if(past && b.Km>distance)
            {
                Vector2 at=p.Lerp(q,(float)((distance-a.Km)/(b.Km-a.Km)));
                _pen.DrawLine(p,at,Green,3.1f,true);
                _pen.DrawLine(at,q,ink,3.1f,true);
            }
            else _pen.DrawLine(p,q,past?Green:ink,3.1f,true);
        }
        bool following=_followVessel && _map.Zoom>3 && trip.AtSea;
        var spot=_aboard?.Convoy?.Position(_aboard,S.Day+Math.Min(.999,_ticks));
        var focus=spot is {} vessel?_map.Project((float)vessel.X,(float)vessel.Y,0):Vector2.Zero;
        foreach(bool end in new[]{false,true})
        {
            int id=end?trip.To:trip.From;
            if(!end && _aboard?.Convoy is {Diverted:>0})continue;
            var wharf=end?line[^1]:line[0];
            Vector2 dock=_map.Project((float)wharf.X,(float)wharf.Y,0);
            if(!VisibleMap.Grow(50).HasPoint(dock))continue;
            var town=_map.Project(id);
            if(town.DistanceTo(dock)>14 && town.DistanceTo(dock)<400)
                _pen.DrawDashedLine(town,dock,Paper,1.5f,6,true,true);
            int dy=end?29:-85;
            float x=Math.Clamp(dock.X-86,471,1197),y=Math.Clamp(dock.Y+dy,116,705);
            if(following && Math.Abs(dock.X-focus.X)<350 && Math.Abs(dock.Y-focus.Y)<190)
            {
                // Leave a clear area for the vessel, escort and wake. Both
                // piers are often in the frame during a channel crossing.
                float offset=dock.X>=focus.X?1:-1;
                x=Math.Clamp(focus.X+offset*Math.Max(Math.Abs(dock.X-focus.X),106)-86,471,1197);
                y=Math.Clamp(focus.Y+Math.Max(119,dock.Y-focus.Y+41),116,705);
            }
            var hit=Rect(x,y,172,54);
            var hue=end?Gold:Green;
            _labels.Add(hit);
            bool clear=!following || Math.Abs(dock.X-focus.X)>105 || Math.Abs(dock.Y-focus.Y)>75;
            if(clear)
            {
                var foot=dock.Clamp(hit.Position,hit.End);
                if(dock.DistanceTo(foot)>24)
                {
                    _pen.DrawLine(dock,foot,Op(Black,.72f),3.1f,true);
                    _pen.DrawLine(dock,foot,Op(hue,.9f),1.2f,true);
                }
                Dot(dock.X,dock.Y,11,Ink);Ring(dock.X,dock.Y,10,hue,2);Icon("navy",dock.X,dock.Y,15,hue);
            }
            bool hot=HitArea(hit,(end?"到达港 ":"出发港 ")+AtName(id),()=>CenterOn(id),"查看所在港口与周边海面");
            Bevel(x,y,172,54,hot?Worn:Op(Ink,.95f),hue);
            Flag(Game.Controller(id).Tag,x+9,y+9,38,23);
            LabelAt(x+55,y+4,AtName(id),16,Paper,111,_bold);
            string level=Game.SharesGround(Game.Controller(id))?$"   {Game.R(id).Port} 级":"";
            LabelAt(x+55,y+28,(end?trip.Assault?"登陆目标":"到达港":"出发港")+level,14,hue,111);
        }
        foreach(var id in trip.Route)
        {
            var sea=Oceans.Waters[id];
            var loc=Geo((float)sea.Longitude,(float)sea.Latitude);
            var pos=loc+new Vector2(-72,43);
            if(following && Rect(pos.X,pos.Y,144,32).Intersects(Rect(focus.X-225,focus.Y-245,450,472)))continue;
            if(!VisibleMap.HasPoint(pos) || !Reserve(Rect(pos.X,pos.Y,144,32)))continue;
            bool active=trip.Zone==id;
            bool risk=trip.Weakest==id && trip.Danger>.44;
            var rect=Rect(pos.X,pos.Y,144,32);
            bool hot=HitArea(rect,sea.Name,()=>{_followVessel=false;_map.SailTo(sea);},"左键定位海区，右键查看驻防舰队",()=>InspectSea(sea,true));
            Bevel(pos.X,pos.Y,144,32,hot?Steel:Op(Ink,.82f),risk?Red:active?Brass:Line);
            CenterText(pos.X,pos.Y+5,144,sea.Name,15,risk?Red:active?Gold:Paper,_bold);
        }
        foreach(var c in Game.Active.Where(c=>c.Def.GreatPower))
        {
            var center=_map.Project(c.Capital);
            if(!_labels.Any(b=>b.Grow(17).HasPoint(center)))City(Map[c.Capital],true);
        }
    }

    private void ConvoySignal(PassageReport trip,SeaCourse course,float time)
    {
        if(_aboard?.Convoy is not {} convoy)return;
        var location=convoy.Position(_aboard,S.Day+Math.Min(.999,_ticks));
        var pos=_map.Project((float)location.X,(float)location.Y,0);
        bool close=_map.Zoom>3;
        if(pos.X<452 || pos.X>1484 || pos.Y<107 || pos.Y>794)return;
        float r=close?109:31;
        if(!close)
        for(int n=0;n<4;n++)
        {
            float theta=n*Mathf.Pi*.5f+.33f+.075f*Mathf.Sin(time*2);
            _pen.DrawArc(pos,r,theta,theta+.57f,12,Op(Black,.63f),5.1f,true);
            _pen.DrawArc(pos,r,theta,theta+.57f,12,Gold,2.4f,true);
        }
        float x=Math.Clamp(pos.X-105,471,1162);
        float y=pos.Y-r-(close?125:65);
        if(y<116)y=pos.Y+r+9;
        Bevel(x,y,210,51,Op(Ink,.96f),Brass);
        Flag(Side.Tag,x+10,y+11,46,28);
        LabelAt(x+66,y+2,$"#{trip.Id}    {trip.Divisions} 师",16,Paper,142,_bold);
        LabelAt(x+66,y+25,Game.MaritimeName(location.Zone),15,Gold,141);
        if(_map.Zoom<.68f)Icon("navy",pos.X,pos.Y,18,Paper);
    }
}
