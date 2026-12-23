using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private int _buildCount=1;
    private bool WideDesk=>FactoryOpen || ArmyOpen || ForeignOpen || NationOpen || _panel=="build";
    private static readonly string[] WorksTabs=["新建工程","施工队列","仓库选址"];
    private (Country? Actor,int Day,int Revision) _yardStamp;
    private Simulation.WarehouseSite[] _estimates=[];
    private Simulation.WarehouseSite[] SiteList()
    {
        var stamp=(Side,S.Day,S.Revision);
        if(stamp!=_yardStamp)
        {
            _estimates=Game.WarehouseOptions(Side);
            _yardStamp=stamp;
        }
        return _estimates;
    }
    private static string WorksArt(string key)=>key switch
    {
        "civil"=>"construction","arms"=>"arsenal","rail"=>"logistics","fort"=>"defense","depot"=>"depots",
        "refinery"=>"synthetic","airfield"=>"aviation","port"=>"shipbuilding","radar"=>"radar","aa"=>"artillery",
        _=>"repair"
    };
    private void WorksTab(int n)
    {
        _tab=n;_page=0;
        if(n==2)FrameYards(0);
        _map.Dirty=true;
    }
    private void FrameYards(int page)
    {
        _page=page;
        var places=SiteList().Skip(page*4).Take(4).Select(s=>s.At).ToArray();
        if(places.Length==0)return;
        _flight=null;_area=places[0];_map.Selected=_area;
        var local=places.Where(id=>Distance(id,_area)<1400).Select(id=>new Vector2(Map[id].X,Map[id].Y)).ToArray();
        var low=new Vector2(local.Min(p=>p.X),local.Min(p=>p.Y));
        var high=new Vector2(local.Max(p=>p.X),local.Max(p=>p.Y));
        var span=high-low;
        float zoom=Math.Clamp(485/Math.Max(1,Math.Max(span.X,span.Y*1.16f)),.67f,6.2f);
        _map.FramePoint(low.Lerp(high,.5f),new(1037,414),zoom,57,0);
        _map.Dirty=true;
    }
    private void ChooseSite(int at)
    {
        _area=at;_map.Selected=at;_map.Dirty=true;
        CenterOn(at);
    }
    private void WorksBoard()
    {
        var c=Side;
        if(_area<=0 || Game.Controller(_area)!=c)_area=c.Capital;
        Plate(14,104,675,781);HitArea(Rect(14,104,675,781),"");
        Casting(22,112,659,54,Iron,true);
        Badge(3,51,139,35);
        LabelAt(80,121,"工程建设",22,Paper,123,_bold);
        LabelAt(206,126,$"{c.Factories} 座民用厂     {Game.CivilCapacity(c)*1.38:0.0} 工时 / 日",16,Bone,273,_zh);
        Right(548,126,$"在列 {c.Building.Count} 项",15,Muted,_zh,108);
        Flag(c.Tag,560,123,51,31);
        Button(626,121,39,34,"",()=>Panel(""),"关闭建设   B",glyph:"close");
        for(int i=0;i<3;i++)
        {
            int tab=i;
            Button(Left+214*i,177,207,39,WorksTabs[i],()=>WorksTab(tab),active:tab==_tab,size:16);
        }
        if(_tab==1)WorkSchedule(c);
        else if(_tab==2)ProposedYards(c);
        else SiteDesign(c);
    }

    private void SiteDesign(Country c)
    {
        var r=Game.R(_area);
        var tile=Map[_area];
        Bevel(Left,227,634,68,Inset,Line,true);
        Badge(19,Left+33,261,40);
        LabelAt(Left+65,232,tile.Name,19,Paper,240,_bold);
        Small(Left+65,263,$"{tile.Terrain}    铁路 {r.Rail}    损坏 {r.Damage:P0}    补给 {Game.SupplyAt(c,_area):P0}",Muted,353);
        Button(461,241,191,39,"定位工地",()=>CenterOn(_area),"点击任意己方地块变更工地",glyph:"target",size:16);
        int slot=0;
        foreach(var spec in Simulation.Buildings.Values)
        {
            int column=slot%3,row=slot/3;
            int x=Left+column*214,y=305+row*73;
            var reason=Game.CanBuild(c,spec.Id,_area);
            int current=Simulation.Level(r,spec.Id);
            int pending=c.Building.Count(b=>b.At==_area && b.Kind==spec.Id);
            bool hot=HitArea(Rect(x,y,207,66),spec.Name,()=>{_build=spec.Id;_buildCount=1;},
                $"{spec.Name} · {spec.Cost} 工时\n{spec.Hint}"+(reason.Ok?"":"\n"+reason.Message));
            bool picked=_build==spec.Id;
            Bevel(x,y,207,66,picked?Olive:hot?Steel:reason.Ok?Gun:Inset,picked?Gold:Line);
            ProjectArt(WorksArt(spec.Id),Rect(x+6,y+6,54,54),!reason.Ok);
            LabelAt(x+70,y+5,spec.Name,16,reason.Ok?White:Muted,133,_bold);
            string level=spec.Id=="repair"?$"损坏 {r.Damage:P0}":$"{current} / {spec.Max}"+(pending==0?"":$"  +{pending}");
            LabelAt(x+70,y+32,level,14,pending>0?Gold:Muted,130,_zh);
            double fill=spec.Id=="repair"?r.Damage:(double)current/spec.Max;
            Meter(x+70,y+55,122,5,fill,spec.Id=="repair"?Rust:Green);
            slot++;
        }
        Button(Left+428,524,207,66,"建议建仓地点",()=>WorksTab(2),"查看装卸瓶颈与预计送达距离",glyph:"truck",size:16);

        var work=Simulation.Buildings[_build];
        int levelNow=Simulation.Level(r,_build);
        int queued=c.Building.Count(b=>b.At==_area && b.Kind==_build);
        int cap=Math.Min(work.Max-levelNow-queued,60-c.Building.Count);
        _buildCount=Math.Clamp(_buildCount,1,Math.Max(1,cap));
        var allowed=Game.CanBuild(c,_build,_area,_buildCount);
        Bevel(Left,607,634,150,Inset,Line,true);
        LabelAt(Left+16,618,work.Name,19,Paper,194,_bold);
        Small(Left+16,651,work.Hint,Muted,402);
        Right(649,650,$"{_buildCount*work.Cost:N0} 工时",16,Bone,_zh,182);
        Button(483,615,42,33,"",_buildCount>1?()=>_buildCount--:null,"减少一项",glyph:"minus",secondary:()=>_buildCount=1);
        CenterText(531,619,68,"× "+_buildCount,17,Gold,_mono);
        Button(607,615,42,33,"",_buildCount<cap?()=>_buildCount++:null,"增加一项，右键补满可用槽位",glyph:"plus",
            secondary:_buildCount<cap?()=>_buildCount=cap:null);
        Rule(Left+15,685,604);
        if(allowed.Ok)
        {
            var extra=Game.ConstructionSchedule(c,_build,_area,_buildCount)[^1];
            string eta=extra.Days<=36500?Format(S.Day+extra.Days):"超过百年";
            Small(Left+16,699,$"预计交付 {eta}    约 {extra.Days} 天",Gold,367);
            Small(Left+16,727,"按当前产能和排队顺序估算",Muted,331);
            if(_build=="depot" && r.Rail+c.Building.Count(b=>b.At==_area && b.Kind=="rail")<3)
                Button(437,702,212,37,"补齐铁路并建仓",()=>RunFor($"warehouse {_area}"),
                    "先排入必要的铁路工程，再建仓库",glyph:"plus",size:15);
            else Right(649,703,$"首日分配 {extra.Daily:0.0} 工时",15,Muted,_zh,225);
        }
        else LabelAt(Left+16,704,allowed.Message,17,Red,593,_zh);
        Button(Left,773,408,48,"在"+AtName(_area)+"开工",allowed.Ok?()=>RunFor($"build {_build} {_area} {_buildCount}"):null,
            "向队列末尾加入所选工程",active:allowed.Ok,glyph:"build");
        Button(454,773,213,48,"查看施工队列",()=>WorksTab(1),size:16);
        Small(Left,838,"点地图切换工地，点建设类型查看工期。每项每日最多投入 20 工时。",Muted,632);
    }

    private void WorkSchedule(Country c)
    {
        var work=Game.ConstructionSchedule(c);
        int active=work.Count(item=>item.Daily>0);
        Section(Left,237,634,$"施工中 {active} 项    等待 {work.Length-active} 项","实际投入  /  交付日期");
        int start=LimitPage(work.Length,5);
        if(work.Length==0)
        {
            Picture(12,Rect(Left,279,634,233));
            Para(Left+5,540,620,"目前没有工程。选择一块己方控制的地块，可以建厂、修筑堡垒或为大型战役准备铁路与仓库。",17,Muted,3);
        }
        for(int k=0;k<5 && k+start<work.Length;k++)
        {
            var item=work[k+start];int y=281+k*94;
            string kind=Simulation.Buildings[item.Kind].Name;
            string name=AtName(item.At);
            bool hot=HitArea(Rect(Left,y,520,86),kind+"工程",()=>ChooseSite(item.At),
                $"{name}    {kind}    第 {item.Number} 项\n约 {item.Days} 天后交工，按当前产能与队列估算。\n点击定位，右键继续在该地选建。",()=>
                { ChooseSite(item.At);_build=item.Kind;WorksTab(0); });
            Bevel(Left,y,634,86,hot?Steel:Gun,item.At==_area?Brass:Line);
            ProjectArt(WorksArt(item.Kind),Rect(Left+9,y+9,67,67),item.Daily<=0);
            LabelAt(Left+92,y+7,name+" · "+kind,17,White,277,_bold);
            LabelAt(Left+92,y+36,$"{item.Done:N0} / {item.Budget:N0} 工时",15,Bone,257,_zh);
            Right(Left+506,y+9,item.Daily>0?$"每日 {item.Daily:0.0}":"等待产能",15,item.Daily>0?Green:Gold,_zh,125);
            Right(Left+506,y+37,item.Days<=36500?Format(S.Day+item.Days):"超过百年",15,Muted,_mono,150);
            Meter(Left+92,y+66,414,8,item.Done/item.Budget,Green);
            Button(Left+523,y+21,44,42,"↑",item.Number==1?null:()=>RunFor("prioritize "+item.Number),
                "调到队首，原有进度保留");
            Button(Left+577,y+21,44,42,"",()=>RunFor("cancel build "+item.Number),"取消工程，已投入的工时不会返还",glyph:"close");
        }
        Button(Left,762,306,48,"新增建设",()=>WorksTab(0),glyph:"plus",size:16);
        Button(Left+320,762,314,48,"查看全国运力",()=>OpenSupplies(),glyph:"truck",size:16);
        Pager(Left,827,634,_page,work.Length,5,v=>_page=v);
    }

    private void ProposedYards(Country c)
    {
        var sites=SiteList();
        int first=LimitPage(sites.Length,4);
        int depots=Game.Lands(c.Tag).Count(i=>Game.R(i).Depot>0);
        Section(Left,234,634,"前线补给仓库",$"已建 {depots} 座    候选 {sites.Length} 处");
        Small(Left+2,273,"按满负荷试算，优先推荐可分担干线运量的位置。建设指令包括缺少的铁路。",Muted,629);
        if(sites.Length==0)
        {
            Picture(34,Rect(Left,317,634,210));
            Para(Left+2,555,627,"现在没有需要优先增设仓库的地点。你仍然可以在「新建工程」选择补给仓库，提前为下一场战役备货。",17,Muted,4);
        }
        for(int row=0;row<4 && row+first<sites.Length;row++)
        {
            int n=row+first;
            var site=sites[n];int y=308+row*108;
            var live=Game.TraceSupply(c,site.At);
            var price=site.RailNeeded*Simulation.Buildings["rail"].Cost+Simulation.Buildings["depot"].Cost;
            bool over=HitArea(Rect(Left,y,474,102),site.Name+"选址",()=>ChooseSite(site.At),
                $"现在线路到货 {live.Delivery:P0}\n缩短后的折算距离按仓库建成并恢复作业计算。\n点击定位，右键追查线路。",
                ()=>OpenSupplies(site.At,true));
            Bevel(Left,y,634,102,over?Steel:Gun,_area==site.At?Gold:Line);
            Dot(Left+31,y+28,17,site.Exposed?Rust:Brass);
            CenterText(Left+14,y+17,34,(n+1).ToString(),16,site.Exposed?White:Black,_mono);
            LabelAt(Left+62,y+8,site.Name,18,White,205,_bold);
            Right(Left+446,y+9,site.Exposed?"与敌相邻":"后方地块",15,site.Exposed?Red:Green,_bold,165);
            Small(Left+62,y+39,$"运量 {site.Demand:0.#} / {site.Capacity:0.#}    折算 {site.CurrentKm:0} → {site.ProjectedKm:0} km",Bone,406);
            Small(Left+62,y+70,site.RailNeeded==0?"铁路就绪，可直接建仓":$"还需补齐 {site.RailNeeded} 级铁路",Muted,330);
            Button(Left+474,y+13,144,43,"安排建仓",Player==null?null:()=>RunFor($"warehouse {site.At}"),
                $"加入队列  ·  总工时 {price:N0}",active:_area==site.At && Player!=null,glyph:"build",size:15);
            CenterText(Left+474,y+65,144,$"{price:N0} 工时",15,Gold,_zh);
        }
        Button(Left,761,307,48,"手动选择地点",()=>{_build="depot";_buildCount=1;WorksTab(0);},
            "在任意己方控制区选择新仓库位置",glyph:"target",size:16);
        Button(Left+322,761,312,48,"查看施工队列",()=>WorksTab(1),glyph:"build",size:16);
        Pager(Left,827,634,_page,sites.Length,4,FrameYards);
    }

    private void WorksMap()
    {
        if(_tab==2)
        {
            var sites=SiteList();
            int first=Math.Clamp(_page,0,Math.Max(0,(sites.Length-1)/4))*4;
            for(int n=first;n<first+4 && n<sites.Length;n++)
            {
                var site=sites[n];
                var pos=_map.Project(site.At);
                if(!VisibleMap.HasPoint(pos))continue;
                var rect=Slot(pos,34,34,Vector2.Right,3);
                if(rect.Size.X==0)continue;
                MapLeader(pos,rect,Gold);
                pos=rect.GetCenter();
                Dot(pos.X,pos.Y,17,Black);Dot(pos.X,pos.Y,15,site.Exposed?Rust:Gold);
                CenterText(pos.X-16,pos.Y-10,32,(n+1).ToString(),16,site.Exposed?White:Black,_mono);
                HitArea(rect,"候选仓库 "+site.Name,()=>ChooseSite(site.At),
                    $"{site.Name} · 折算缩短 {site.CurrentKm-site.ProjectedKm:0} km",tile:site.At);
            }
        }
        foreach(var job in Side.Building.DistinctBy(b=>b.At))
        {
            var pos=_map.Project(job.At);
            if(!VisibleMap.HasPoint(pos))continue;
            var rect=Slot(pos,44,42,Vector2.Up,3);
            if(rect.Size.X==0)continue;
            MapLeader(pos,rect,Gold);
            pos=rect.Position+new Vector2(22,60);
            var work=Simulation.Buildings[job.Kind];
            Bevel(pos.X-22,pos.Y-60,44,42,Inset,Brass);
            ProjectArt(WorksArt(job.Kind),Rect(pos.X-15,pos.Y-58,30,30));
            Meter(pos.X-18,pos.Y-26,36,5,job.Done/work.Cost,Green);
            HitArea(rect,"工地 "+AtName(job.At),()=>
            {
                ChooseSite(job.At);WorksTab(1);_page=Side.Building.IndexOf(job)/5;
            },$"{AtName(job.At)} · {work.Name}  {job.Done/work.Cost:P0}  点击查看队列",tile:job.At);
        }
    }
}
