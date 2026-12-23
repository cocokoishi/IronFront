using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private int _districtRevision=-1,_districtLocation;
    private GameState? _districtGame;
    private Rect2 _districtBounds;
    private ImageTexture? _districtChart;
    private const int RegionSize=392;
    private void DistrictChart(Place place,int[] cells)
    {
        if(_districtRevision==S.Revision && _districtGame==S && _districtLocation==place.Id)return;
        _districtRevision=S.Revision;_districtGame=S;_districtLocation=place.Id;
        float west=cells.Min(i=>Map[i].X),east=cells.Max(i=>Map[i].X);
        float north=cells.Min(i=>Map[i].Y),south=cells.Max(i=>Map[i].Y);
        float span=Math.Max(60,Math.Max(east-west,south-north)+55);
        _districtBounds=Rect((west+east-span)*.5f,(north+south-span)*.5f,span,span);
        using var image=Image.CreateEmpty(RegionSize,RegionSize,false,Image.Format.Rgb8);
        float step=span/RegionSize;
        int[] row=new int[RegionSize];
        for(int y=0;y<RegionSize;y++)
        {
            int wy=(int)(_districtBounds.Position.Y+y*step);
            int left=0;
            for(int x=0;x<RegionSize;x++)
            {
                int wx=(int)(_districtBounds.Position.X+x*step);
                int id=_map.Id(wx,wy);
                Color tint=id==0?new("11274b"):Map[id].District==place.District?
                    _map.Tint(Game.R(id).Control):new Color("333e47");
                if(id==place.Id)tint=tint.Lerp(Gold,.82f);
                int above=row[x];
                if(id>0 && (id!=left || id!=above))tint=tint.Darkened(.47f);
                if((place.Id==id || place.Id==left || place.Id==above) && (id!=above || id!=left))tint=White;
                image.SetPixel(x,y,tint);row[x]=left=id;
            }
        }
        if(_districtChart==null)_districtChart=ImageTexture.CreateFromImage(image);
        else _districtChart.Update(image);
    }

    private void DistrictView()
    {
        var place=Map[_area>0?_area:Side.Capital];
        int[] ids=Districts[place.District];
        DistrictChart(place,ids);
        const int left=331,top=254;
        Window(290,100,1020,710,place.DistrictName+"地块总览","DISTRICT");
        var summary=ids.GroupBy(i=>Game.R(i).Control).OrderByDescending(g=>g.Count())
            .Select(g=>Name(g.Key)+" "+g.Count()).Take(5);
        LabelAt(left,198,$"共 {ids.Length} 格    /    "+string.Join("      ",summary),18,Paper,937);
        var chart=Rect(left,top,RegionSize,RegionSize);
        _pen.DrawTextureRect(_districtChart!,chart,false);
        Frame(left,top,RegionSize,RegionSize,Brass);
        foreach(int i in ids)
        {
            var p=Map[i];
            if(!p.IsHub)continue;
            var at=chart.Position+(new Vector2(p.X,p.Y)-_districtBounds.Position)/_districtBounds.Size*chart.Size;
            Dot(at.X,at.Y,4.3f,Black);
            if(p.Capital)Star(at.X,at.Y,8,Gold);
            else Dot(at.X,at.Y,2.6f,p.Value>=5?Gold:White);
        }
        void Visit(int i)
        {
            if(i<=0)return;
            Close();_area=i;Panel("area");
            _map.Focus(i,Math.Max(4.6f,_map.Zoom),new Vector2(876,430));
        }
        HitArea(chart,"地块详图",()=>
        {
            var point=_districtBounds.Position+(_pointer-chart.Position)/chart.Size*_districtBounds.Size;
            Visit(_map.Id((int)point.X,(int)point.Y));
        },"点击地图，定位到具体地块");
        Small(left,665,"星标为首府，白点为城镇，亮色为当前地块。",Muted,401);
        Button(left,706,RegionSize,49,"放大到 "+place.Name,()=>Visit(place.Id),active:true,glyph:"target");
        var items=ids.OrderByDescending(i=>i==place.Id).ThenByDescending(i=>S.Battles.Any(b=>b.To==i && CanSee(b)))
            .ThenByDescending(i=>Map[i].Value).ThenBy(i=>Distance(i,place.Id)).ToArray();
        const int per=8;
        _modalPage=Math.Clamp(_modalPage,0,(items.Length-1)/per);
        int start=per*_modalPage;
        for(int k=0;k<per && start+k<items.Length;k++)
        {
            int id=items[start+k],y=top+k*56;
            var p=Map[id];var r=Game.R(id);
            var report=Game.ReportedGround(id);
            string info=report.Shared?$"铁路 {r.Rail}   要塞 {r.Fort}":
                report.Sighting is {} photo?$"航报 {Format(photo.Day)}":
                report.MainRail?p.Port?"港口 · 铁路干线":"铁路干线":p.Port?"港口":"地方道路";
            string hint=$"#{id}  {p.Terrain}  {Game.Weather(id)}\n{p.Adjacent.Length} 个相邻地块";
            if(report.Sighting is {} seen)
                hint+=$"\n航报 {Format(seen.Day)}    铁路 {seen.Rail}    要塞 {seen.Fort}";
            bool over=HitArea(Rect(750,y,518,52),p.Name,()=>Visit(id),hint);
            Bevel(750,y,518,52,over?Steel:Ink,id==place.Id?Gold:Line);
            Flag(r.Control,762,y+12,44,28);
            LabelAt(818,y+12,p.Name,17,Paper,166,_bold);
            LabelAt(990,y+13,p.Terrain,16,Muted,62);
            LabelAt(1054,y+14,info,15,report.Sighting!=null?Gold:Brass,138);
            Right(1255,y+12,$"◆ {p.Value}",17,p.Value>0?Gold:Dim,_bold,70);
        }
        Pager(750,712,518,_modalPage,items.Length,per,v=>_modalPage=v);
    }
}
