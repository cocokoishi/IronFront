using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Desk
{
    private object FieldSummary(int id)
    {
        var p=Map[id];var r=Game.R(id);
        var contact=Game.ReportedGround(id);
        return new {
            id,p.Name,p.District,p.DistrictName,p.Hub,p.IsHub,p.Terrain,p.Value,p.Adjacent,
            r.Owner,r.Control,contact,rail=contact.Shared?(int?)r.Rail:null,fort=contact.Shared?(int?)r.Fort:null,
            airfield=contact.Shared?(int?)r.Airfield:null,port=contact.Shared?(int?)r.Port:null,
            harbor=p.Port,p.River,p.Coastal,rivers=Rivers.At(id),crossings=Rivers.Exits(id),
            latitude=Math.Round(p.Latitude,4),longitude=Math.Round(p.Longitude,4),
            activeBattle=S.Battles.Any(b=>b.To==id && Game.GroundBattleVisible(b))
        };
    }
    private int RegionOf(int arg)
    {
        string key=Arg(arg);
        if(int.TryParse(key.TrimStart('#'),out int id) && Districts.ContainsKey(id))return id;
        foreach(var group in Districts)
        {
            var first=Map[group.Value[0]];
            if(first.DistrictName==key || first.Province!="" && first.Province+"省"==key)return group.Key;
        }
        return Map[Loc(arg)].District;
    }

    private Reply ReadFields(string caption,IEnumerable<int> source)
    {
        var ids=source.ToArray();
        string line=$"{caption} · 共 {ids.Length} 个地块";
        foreach(int id in ids.Take(55))
        {
            var p=Map[id];var r=Game.R(id);
            bool shared=Game.SharesGround(Game.Controller(id));
            line+=$"\n#{id} {p.Name}  {r.Control}  {p.Terrain}"+
                (shared && r.Port>0?$" 港{r.Port}":p.Port?" 港口":"")+(shared && r.Fort>0?$" 堡{r.Fort}":"")+(p.Value>0?$" 胜利点{p.Value}":"");
        }
        if(ids.Length>55)line+="\n更多地块可用 --json 获取";
        return Reply.Yes(line,ids.Select(FieldSummary).ToArray());
    }

    private Reply Survey(string verb)
    {
        switch(verb)
        {
            case "tiles" or "cells":
                int district=RegionOf(1);
                return ReadFields(Map[Districts[district][0]].DistrictName,Districts[district]);
            case "catchment":
                int source=Map[Loc(1)].Hub;
                return ReadFields(AtName(source)+"补给区",Catchments[source]);
            case "districts":
                var side=_args.Length>1?NationAt(1):Game.Player;
                var groups=Districts.Values.Where(ids=>side==null || ids.Any(i=>Game.R(i).Control==side.Tag))
                    .Select(items=>new {
                        id=Map[items[0]].District,name=Map[items[0]].DistrictName,tiles=items.Length,
                        held=side==null?items.Length:items.Count(i=>Game.R(i).Control==side.Tag),
                        victoryPoints=items.Sum(i=>Map[i].Value),
                        controllers=items.Select(i=>Game.R(i).Control).Distinct().ToArray()
                    }).ToArray();
                return Reply.Yes(string.Join("\n",groups.Select(r=>$"#{r.id} {r.name}  {r.held}/{r.tiles}  {string.Join('/',r.controllers)}")),groups);
            case "district":
                int area=RegionOf(1);
                var cells=Districts[area];
                var first=Map[cells[0]];
                var holdings=cells.GroupBy(i=>Game.R(i).Control).Select(g=>new{
                    tag=g.Key,tiles=g.Count(),land=g.Sum(i=>Map[i].Area),
                    rail=Game.SharesGround(Game.C(g.Key))?(double?)Math.Round(g.Average(i=>Game.R(i).Rail),1):null,
                    victory=g.Sum(i=>Map[i].Value),harbors=g.Count(i=>Map[i].Port),
                    factories=Game.SharesGround(Game.C(g.Key))?(int?)g.Sum(i=>Game.R(i).Industry+Game.R(i).Arsenal):null,
                    ports=Game.SharesGround(Game.C(g.Key))?(int?)g.Sum(i=>Game.R(i).Port):null
                }).OrderByDescending(x=>x.tiles).ToArray();
                var keyPoints=cells.Where(i=>Map[i].IsHub).OrderByDescending(i=>Map[i].Value).ToArray();
                return Reply.Yes($"{first.DistrictName}  #{area} · {cells.Length} 个地块，{keyPoints.Length} 处据点\n"+
                    string.Join("\n",holdings.Select(g=>$"{Name(g.tag)} {g.tiles} 格  胜利点{g.victory}"+(g.rail!=null?$"  铁路均值{g.rail:0.0}":"  铁路状况未明")))+
                    "\n"+string.Join(" · ",keyPoints.Take(15).Select(AtName)),
                    new {id=area,name=first.DistrictName,holdings,centers=keyPoints,tiles=cells});
            case "neighbors" or "adjacent":
                int near=Loc(1);
                return ReadFields(Map[near].Name+"邻地",Map[near].Adjacent);
            case "nearby":
                int center=Loc(1);
                int radius=Number(2,1,1000,100);
                return ReadFields($"{AtName(center)}周围 {radius} 公里",
                    Map.Skip(1).Where(p=>center!=p.Id && Distance(center,p.Id)<=radius)
                        .OrderBy(p=>Distance(center,p.Id)).Select(p=>p.Id));
            case "distance":
                int from=Loc(1),to=Loc(2);
                var km=Math.Round(Distance(from,to),1);
                return Reply.Yes($"{AtName(from)} → {AtName(to)} · 直线距离 {km:0.0} 公里",
                    new{from,to,km,adjacent=Map[from].Adjacent.Contains(to)});
            case "border":
                var home=NationAt(1);
                string other=_args.Length>2?NationAt(2).Tag:"";
                return ReadFields($"{home.Name}前沿",Game.Lands(home.Tag).Where(i=>Map[i].Adjacent.Any(j=>
                    other==""?Game.R(j).Control!=home.Tag:Game.R(j).Control==other)));
            case "ports":
                var fleet=NationAt(1,Game.Player);
                if(!Game.SharesGround(fleet))return ReadFields($"{fleet.Name}公开港址",
                    Game.Lands(fleet.Tag).Where(i=>Map[i].Port).OrderBy(i=>i));
                return ReadFields($"{fleet.Name}港口",Game.Lands(fleet.Tag).Where(i=>Game.R(i).Port>0)
                    .OrderByDescending(i=>Game.R(i).Port));
            default:return Reply.No("未知的地图查询");
        }
    }
    private static string AtName(int id)=>Map[id].Name;
}
