using Godot;
using IronFront.Core;
using System.Globalization;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private bool _englishMap=true, _atlasOnly;
    private GameState? _labelOwner;
    private int _labelRevision=-1;
    private readonly List<Inscription> _inscriptions=[];
    private readonly Dictionary<(int, char, bool), float> _advances=[];
    private readonly Dictionary<int,Vector2> _moorings=[];

    private Vector2 Mooring(Place p)
    {
        if(_moorings.TryGetValue(p.Id,out var fixedPoint))return fixedPoint;
        Vector2 start=new(p.X,p.Y);
        float shortest=float.PositiveInfinity;
        for(int r=1;r<=72 && r<shortest;r+=2)
        {
            for(int k=0;k<36;k++)
            {
                var direction=Vector2.Right.Rotated(k*Mathf.Tau/36);
                var spot=start+direction*r;
                if(_map.Id((int)spot.X,(int)spot.Y)!=0)continue;
                var end=spot+direction*4;
                if(_map.Id((int)end.X,(int)end.Y)!=0)continue;
                shortest=r;fixedPoint=end;break;
            }
        }
        return _moorings[p.Id]=fixedPoint;
    }

    private void DrawPorts()
    {
        int threshold=_map.Zoom<1.55f?3:_map.Zoom<2.05f?2:1;
        foreach(var p in Ports)
        {
            if(p.Id==0 || Game.R(p.Id).Port<threshold || !p.Port ||
                !VisibleMap.Grow(100).HasPoint(_map.Project(p.Id)))continue;
            var coast=Mooring(p);
            if(coast==Vector2.Zero)continue;
            var pos=_map.Project(coast.X,coast.Y,0);
            float size=_map.Zoom>2.3f?17:14;
            if(!Reserve(Rect(pos.X-8,pos.Y-8,16,16)))continue;
            Icon("navy",pos.X+1,pos.Y+1,size+1,Op(Black,.86f));
            Icon("navy",pos.X,pos.Y,size,Op(Paper,.79f));
        }
    }

    // Offsets are in atlas texels, so the lettering stays registered with its
    // territory at any magnification and follows the camera's foreshortening.
    private sealed record Inscription(string Tag,string Label,Vector2 Center,float Span,float Angle,float Curve,bool Detached=false)
    {
        public Vector2 Point(float t)=>Center+new Vector2(t*Span*.5f,(1-t*t)*Curve).Rotated(Angle);
        public static Inscription Parse(string[] p)
        {
            float Read(int i)=>float.Parse(p[i],CultureInfo.InvariantCulture);
            return new(p[0],p[1],new((Read(2)+180)*Width/360,(84-Read(3))*32),
                Read(4),Mathf.DegToRad(Read(5)),Read(6));
        }
    }
    private static readonly Inscription[] AtlasHeadings=Rows("Lettering").Select(Inscription.Parse).ToArray();
    private string OwnerAt(Vector2 pos)
    {
        int i=_map.Id((int)pos.X,(int)pos.Y);
        return i==0?"":Game.R(i).Control;
    }

    // If the old center falls, find a line that actually crosses the remaining
    // territory. Favor wide contiguous runs through the country's home regions.
    private Inscription? Reposition(Inscription spec,IEnumerable<int>? land=null)
    {
        float high=0;
        Inscription? winner=null;
        IEnumerable<int> sites=(land??Game.Lands(spec.Tag))
            .OrderByDescending(i=>(Map[i].Tag==spec.Tag?120:0)+(Game.C(spec.Tag).Capital==i?90:0)+Map[i].Value)
            .Take(23);
        foreach(int id in sites)
        {
            var point=new Vector2(Map[id].X,Map[id].Y);
            for(int n=-4;n<=4;n++)
            {
                float angle=n*Mathf.Pi/10;
                var axis=Vector2.Right.Rotated(angle);
                float Reach(float side)
                {
                    float distance=2;
                    while(distance<spec.Span && OwnerAt(point+axis*(distance*side))==spec.Tag)distance+=4;
                    return distance-2;
                }
                float before=Reach(-1),after=Reach(1);
                float width=before+after;
                float score=width*(1-.095f*Mathf.Abs(angle))*(Map[id].Tag==spec.Tag?1.6f:1);
                if(score<=high)continue;
                high=score;
                winner=spec with { Center=point+axis*((after-before)*.5f),Span=Math.Min(spec.Span,width*.81f),Angle=angle,Curve=0 };
            }
        }
        return winner;
    }
    // Identify detached home territories using the same adjacency graph as
    // movement. A land corridor opened by annexation removes the extra label.
    private void OutlyingTitles(Inscription spec, Inscription? main)
    {
        var remaining=Game.Lands(spec.Tag).ToHashSet();
        if(remaining.Count<=2)return;
        var work=new Stack<int>();
        var sites=new List<int>();
        while(remaining.Count>0)
        {
            int start=remaining.First();
            work.Push(start);
            sites.Clear();
            bool home=false;
            int area=0;
            while(work.TryPop(out int i))
            {
                if(!remaining.Remove(i))continue;
                if(i==Game.C(spec.Tag).Capital)home=true;
                if(Map[i].Tag==spec.Tag)
                {
                    sites.Add(i);area+=Map[i].Area;
                }
                foreach(int next in Map[i].Adjacent)
                    if(remaining.Contains(next))work.Push(next);
            }
            if(home || sites.Count<2 || area<3000)continue;
            float width=Math.Min(390,Mathf.Sqrt(area)*1.47f);
            var title=Reposition(spec with{Span=width,Detached=true},sites);
            if(title==null || title.Span<52)continue;
            if(main!=null && main.Center.DistanceTo(title.Center)<(main.Span+title.Span)*.55f)continue;
            _inscriptions.Add(title);
        }
    }
    private void RefreshInscriptions()
    {
        if(_labelRevision==S.Revision && _labelOwner==S)return;
        _inscriptions.Clear();
        _labelRevision=S.Revision;_labelOwner=S;
        foreach(var spec in AtlasHeadings)
        {
            if(!Game.C(spec.Tag).Active)continue;
            int held=0,lost=0;
            for(int j=-5;j<=5;j++)
            {
                var point=spec.Point(j*.17f);
                int id=_map.Id((int)point.X,(int)point.Y);
                if(id==0)continue;
                if(Game.R(id).Control==spec.Tag)held++;
                else if(Map[id].Tag==spec.Tag || spec.Tag=="SPA" && Map[id].Tag=="SPR")lost++;
            }
            var heading=held>0 && lost<=Math.Min(2,held/2)?spec:Reposition(spec);
            if(heading!=null)_inscriptions.Add(heading);
            OutlyingTitles(spec,heading);
        }
        _inscriptions.Sort((a,b)=>b.Span.CompareTo(a.Span));
    }

    private float GlyphWidth(Font font,char letter,int size)
    {
        var key=(size,letter,_englishMap);
        if(!_advances.TryGetValue(key,out var value))
            _advances[key]=value=Measure(font,size,letter.ToString());
        return value;
    }
    private void DrawTitles()
    {
        RefreshInscriptions();
        float pitch=Mathf.Sin(Mathf.DegToRad(_map.Tilt));
        bool themed=_map.Mode is 0 or 2 or 5;
        foreach(var header in _inscriptions)
        {
            var middle=header.Center;
            var center=_map.Project(middle.X,middle.Y,_map.Elevation(middle.X,middle.Y));
            Vector2 Flatten(Vector2 v){v=v.Rotated(Mathf.DegToRad(_map.Yaw));return new(v.X,v.Y*pitch);}
            Vector2 axis=Flatten(Vector2.Right.Rotated(header.Angle));
            float span=header.Span*_map.Zoom*axis.Length();
            if(span<45 || !VisibleMap.Grow(span*.45f).HasPoint(center))continue;
            bool large=header.Span>=140 && !header.Detached;
            if(span>700 && _map.Zoom>1.7f || _map.Zoom>3.3f && header.Span>=140 || _map.Zoom>4.9f)continue;
            string title=_englishMap?header.Label:Name(header.Tag);
            if(_englishMap && span<176 && title.Length>9)
                title=header.Tag switch {"USA"=>"USA","SOV"=>"USSR","RAJ"=>"INDIA",_=>title};
            var font=_englishMap?_display:_bold;
            float nominal=_englishMap?.76f:1.31f;
            int fs=(int)Mathf.Clamp(span/Math.Max(title.Length*nominal,_englishMap?4.45f:4.1f),11,large?64:37);
            if(fs<13 && header.Span<225 || fs<16 && !themed)continue;
            if(large)fs=Math.Max(13,fs);
            float sx=_englishMap?1.35f:1f;
            float width=0;
            foreach(char letter in title)width+=GlyphWidth(font,letter,fs)*sx;
            if(width>span*1.1f)continue;
            float gap=Math.Clamp((span-width)/Math.Max(1,title.Length-1),0,fs*(_englishMap?.51f:1.45f));
            float run=width+(title.Length-1)*gap;
            if(axis.X<0)axis=-axis;
            float rotation=axis.Angle();
            float alpha=themed?.98f:.61f;
            if(header.Detached)alpha*=.83f;
            if(_map.Zoom>=2.2f && large)alpha*=1-Mathf.SmoothStep(2.2f,3.3f,_map.Zoom);
            if(fs<18)alpha*=.93f;
            Color baseInk=_map.Mode==2?WarTable.Bloc(Game.C(header.Tag).Bloc):_map.Tint(header.Tag);
            Color ink=baseInk.Lerp(new Color("020320"),.53f);
            Color rim=baseInk.Lerp(new Color("f1f2ff"),.93f);
            int outline=fs>=45?6:fs>=25?4:3;
            var perpendicular=Flatten(Vector2.Down.Rotated(header.Angle))*_map.Zoom*header.Curve;
            var forward=axis.Normalized();
            bool vertical=!_englishMap && Mathf.Abs(rotation)>.93f;
            if(vertical && forward.Y<0)
            {
                forward=-forward;
            }
            var dir=forward*span*.5f;
            float advance=-run*.5f;
            foreach(char letter in title)
            {
                float letterWidth=GlyphWidth(font,letter,fs);
                float x=advance+letterWidth*sx*.5f;
                advance+=letterWidth*sx+gap;
                if(letter==' ')continue;
                float t=x*2/span;
                var point=center+x*forward+perpendicular*(1-t*t);
                float angle=header.Curve==0?rotation:(dir-perpendicular*(2*t)).Angle();
                if(!VisibleMap.Grow(fs).HasPoint(point))continue;
                _pen.DrawSetTransform(point,vertical?0:angle,new Vector2(sx,1));
                var anchor=new Vector2(-letterWidth*.5f,fs*(_englishMap?.34f:.37f));
                var glyph=letter.ToString();
                _pen.DrawStringOutline(font,anchor,glyph,HorizontalAlignment.Left,-1,fs,outline,Op(rim,alpha*.90f));
                _pen.DrawString(font,anchor,glyph,HorizontalAlignment.Left,-1,fs,Op(ink,alpha));
                float half=fs*.37f;
                _labels.Add(Rect(point.X-half,point.Y-half,half*2,half*2));
            }
            _pen.DrawSetTransform(Vector2.Zero);
        }
    }
}
