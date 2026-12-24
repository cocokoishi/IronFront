using Godot;
using IronFront.Core;
using System.Globalization;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private bool _englishMap, _atlasOnly;
    private FontVariation? _engraved;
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
            if(p.Id==0 || !p.Port || !VisibleMap.Grow(100).HasPoint(_map.Project(p.Id)))continue;
            bool shared=Game.SharesGround(Game.Controller(p.Id));
            int level=shared?Game.R(p.Id).Port:Simulation.ChartedPort(p.Id);
            if(level<threshold)continue;
            var coast=Mooring(p);
            if(coast==Vector2.Zero)continue;
            var pos=_map.Project(coast.X,coast.Y,0);
            float size=_map.Zoom>2.3f?16:13;
            if(!BookLabel(Rect(pos.X-9,pos.Y-9,18,18)))continue;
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
        if(_labelRevision==Game.ControlChanges && _labelOwner==S)return;
        _inscriptions.Clear();
        _labelRevision=Game.ControlChanges;_labelOwner=S;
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
        _inscriptions.Sort((a,b)=>a.Detached==b.Detached?b.Span.CompareTo(a.Span):a.Detached.CompareTo(b.Detached));
    }

    private float GlyphWidth(Font font,char letter,int size)
    {
        var key=(size,letter,_englishMap);
        if(!_advances.TryGetValue(key,out var value))
            _advances[key]=value=Measure(font,size,letter.ToString());
        return value;
    }
    private readonly record struct Letter(string Text,Vector2 Center,float Angle,Vector2 Baseline,Rect2 Box);
    private sealed record CountryName(Font Face,int Size,Color Ink,Color Rim,Letter[] Glyphs)
    {
        public bool Visible=true;
    }
    private readonly List<CountryName> _countryNames=[];
    private Node2D _mapType=null!;

    // The frame under the mouse can be a translated portion of a larger
    // cached chart. Keep a whole inscription together at the screen edge.
    // Moving this layer costs no text layout, no terrain draw and no new hits.
    private void PositionCountryNames(bool changed)
    {
        var offset=_chartOffset-_startOffset;
        _mapType.Position=offset;
        foreach(var line in _countryNames)
        {
            bool visible=true;
            foreach(var letter in line.Glyphs)
            {
                if(OnPaper(new Rect2(letter.Box.Position+offset,letter.Box.Size)))continue;
                visible=false;
                break;
            }
            if(line.Visible==visible)continue;
            line.Visible=visible;
            changed=true;
        }
        if(changed)_mapType.QueueRedraw();
    }
    private void DrawCountryNames(CanvasItem layer)
    {
        foreach(var name in _countryNames)
        {
            if(!name.Visible)continue;
            foreach(var letter in name.Glyphs)
            {
                layer.DrawSetTransform(letter.Center,letter.Angle);
                layer.DrawStringOutline(name.Face,letter.Baseline,letter.Text,HorizontalAlignment.Left,-1,name.Size,
                    _map.Mode==0?Math.Max(2,Math.Min(5,Mathf.RoundToInt(name.Size*.071f))):name.Size>=29?2:1,name.Rim);
                layer.DrawString(name.Face,letter.Baseline,letter.Text,HorizontalAlignment.Left,-1,name.Size,name.Ink);
            }
        }
        layer.DrawSetTransform(Vector2.Zero);
    }

    private bool MapLight(string tag)
    {
        if(_map.Mode is not (0 or 2 or 5) || _map.Zoom>6.5f)return false;
        var tone=_map.Mode==2?WarTable.Bloc(Game.C(tag).Bloc):_map.Tint(tag);
        if(_map.Mode==5 && Player!=null)return !Player.Hostile(tag);
        return tone.R*.26f+tone.G*.60f+tone.B*.14f>.477f;
    }
    private static readonly float[] AlongOffsets=[0,-.59f,.59f,-1,1];
    private static readonly float[] CrossOffsets=[0,-.5f,.5f,-.92f,.92f,-1.3f,1.3f];
    private static readonly float[] Reductions=[1,.84f,.69f,.56f];
    private void DrawTitles()
    {
        if(_map.Zoom>=6.65f)return;
        RefreshInscriptions();
        var drawn=new HashSet<string>();
        foreach(var heading in _inscriptions)
        {
            if(heading.Detached && drawn.Contains(heading.Tag))continue;
            if(TryTitle(heading))drawn.Add(heading.Tag);
        }
        if(!UseChart)DrawCountryNames(_pen);
    }

    // Search a short part of the surveyed baseline for an unbroken run.
    // Keep the lettering on its controlling territory and clear of cities,
    // visible counters and the usable edges of every open instrument panel.
    private bool TryTitle(Inscription header)
    {
        bool large=header.Span>=140 && !header.Detached;
        bool themed=_map.Mode is 0 or 2 or 5;
        float zoom=_map.Zoom;
        if(large && zoom>5.07f || !themed && zoom>2.54f)return false;
        var middle=header.Center;
        var center=_map.Project(middle.X,middle.Y,_map.Ground(middle.X,middle.Y));
        float pitch=Mathf.Sin(Mathf.DegToRad(_map.Tilt));
        float bearing=header.Angle+Mathf.DegToRad(_map.Yaw);
        var axis=new Vector2(Mathf.Cos(bearing),Mathf.Sin(bearing)*pitch);
        float span=header.Span*zoom*axis.Length();
        if(span<43 || span>1270 && zoom>2.1f || !VisibleMap.Grow(span*.5f).HasPoint(center))return false;
        var forward=axis.Normalized();
        bool vertical=!_englishMap && Mathf.Abs(forward.Y)>.71f;
        float sign=(vertical?forward.Y:forward.X)<0?-1:1;
        forward*=sign;
        var perpendicular=new Vector2(-Mathf.Sin(bearing),Mathf.Cos(bearing)*pitch);
        var across=perpendicular.Normalized();
        var bow=perpendicular*(zoom*header.Curve);
        var atlasNormal=Vector2.Down.Rotated(header.Angle)/(zoom*perpendicular.Length());
        var title=_englishMap?header.Label:Name(header.Tag);
        if(_englishMap && span<189 && title.Length>9)
            title=header.Tag switch {"USA"=>"USA","SOV"=>"USSR","RAJ"=>"INDIA",_=>title};
        _engraved??=new FontVariation {BaseFont=_display,VariationEmbolden=.17f,
            VariationTransform=new Transform2D(1.27f,0,0,1.01f,0,0)};
        Font font=_englishMap?_engraved:_bold;
        int minimum=_englishMap?13:14;
        float nominal=_englishMap?.823f:1.29f;
        float room=Math.Max(title.Length*nominal,_englishMap?4.1f:3.68f);
        int initial=(int)Mathf.Clamp(span/room,minimum,large?66:46);
        float opacity=themed?.897f:.61f;
        if(header.Detached)opacity*=.76f;
        opacity*=1-Mathf.SmoothStep(large?3.21f:4.32f,large?5.07f:6.65f,zoom);
        if(opacity<.083f)return false;
        bool pale=MapLight(header.Tag);
        var ink=pale?new Color("252a2a"):new Color("f1ead5");
        var rim=pale?new Color("fff1cf"):new Color("0b131c");
        if(_map.Mode==0)
        {
            var tint=_map.Tint(header.Tag);
            ink=tint.Darkened(_englishMap?.555f:.62f);
            rim=tint.Lerp(new Color("fbfaff"),pale?.86f:.79f);
        }
        var glyphs=new Letter[title.Length];
        int lastSize=0;
        foreach(float shrink in Reductions)
        {
            int size=Math.Max(minimum,Mathf.RoundToInt(initial*shrink));
            if(lastSize==size)break;
            lastSize=size;
            float occupied=0;
            foreach(char c in title)occupied+=GlyphWidth(font,c,size);
            if(occupied>span*1.025f)continue;
            float gap=Math.Clamp((span*.878f-occupied)/Math.Max(1,title.Length-1),0,size*(_englishMap?.305f:1.19f));
            float run=occupied+(title.Length-1)*gap;
            float slack=Math.Max(0,(span-run)*.5f);
            foreach(float sideways in CrossOffsets)
            foreach(float along in AlongOffsets)
            {
                if(slack<4 && along!=0)continue;
                float rise=sideways*Math.Min(size+4,span*.137f);
                float offset=slack*along;
                float advance=offset-run*.5f;
                int count=0,owned=0,foreign=0,offscreen=0,narrow=0;
                bool usable=true;
                foreach(char ch in title)
                {
                    float w=GlyphWidth(font,ch,size);
                    float x=advance+w*.5f;
                    advance+=w+gap;
                    if(ch==' ')continue;
                    float t=2*x/span;
                    var pos=center+forward*x+bow*(1-t*t)+across*rise;
                    var tangent=forward-bow*(4*t/span);
                    float angle=_englishMap?tangent.Angle():vertical?0:tangent.Angle()*.46f;
                    float c=Mathf.Abs(Mathf.Cos(angle)),s=Mathf.Abs(Mathf.Sin(angle));
                    var half=new Vector2(w*c+size*s,w*s+size*c)*.5f+new Vector2(2,1);
                    var bounds=new Rect2(pos-half,half*2);
                    if(!OnPaper(bounds.Grow(5),true)){usable=false;break;}
                    if(!Full.Intersects(bounds))offscreen++;
                    foreach(var mark in _labels)
                    {
                        if(mark.Size.X<=12 && mark.Size.Y<=12)continue;
                        if(!mark.Intersects(bounds))continue;
                        usable=false;break;
                    }
                    if(!usable)break;
                    var world=header.Point(t*sign)+atlasNormal*rise;
                    string owner=OwnerAt(world);
                    if(owner==header.Tag)
                    {
                        owned++;
                        // A glyph centered just inside a boundary can still
                        // straddle the adjacent nation. Try a roomier line.
                        var extent=atlasNormal*(size*.34f);
                        if(OwnerAt(world+extent)!=owner || OwnerAt(world-extent)!=owner)narrow++;
                    }
                    else if(owner!="")foreign++;
                    glyphs[count++]=new(ch.ToString(),pos,angle,new(-w*.5f,size*(_englishMap?.354f:.379f)),bounds);
                }
                if(!usable || owned*2<=count || foreign>count/6 || offscreen>0 && offscreen<count)continue;
                if(size>minimum+1 && shrink>=.69f && narrow>count/6)continue;
                foreach(var letter in glyphs.AsSpan(0,count))_labels.Add(letter.Box.Grow(3));
                float alpha=opacity*(size<17 && !_englishMap?.925f:1);
                _countryNames.Add(new(font,size,Op(ink,alpha),Op(rim,alpha*(_map.Mode==0?.972f:pale?.44f:.71f)),glyphs[..count]));
                return true;
            }
        }
        return false;
    }
}
