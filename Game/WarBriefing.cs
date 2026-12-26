using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private int _warNumber;
    private bool _warObjectives;
    private string _warDeskTag="";
    private Simulation.Objective[] _warTargets=[];
    private void StaffView(War war,string tag,bool objectives)
    {
        _warObjectives=objectives && (!S.Fog || Player==null || Game.Allies(Side,Game.C(tag)));
        _warDeskTag=tag;_mappedWar=null;_modalPage=0;
        if(_warObjectives)_warTargets=Game.Objectives(Game.C(tag),Game.C(war.Other(tag))).Take(18).ToArray();
        else _warTargets=[];
        RequestRedraw();
    }
    private ImageTexture? _warChart;
    private readonly Rect2 _warPlate=new(527,217,546,294);
    private Rect2 _warRange;
    private War? _mappedWar;
    private int _mappedDay=-1,_mappedVersion=-1,_mappedPage=-1;
    private Simulation.SectorPosture? _sectorLeft,_sectorRight;
    private int[] _contactAreas=[];
    private static readonly Color WestInk=new("b56648"),EastInk=new("488da4");

    private War[] Theatres()=>Game.Fighting.OrderByDescending(w=>w.Involves(Side.Tag))
        .ThenByDescending(w=>Game.C(w.A).Def.GreatPower && Game.C(w.B).Def.GreatPower)
        .ThenByDescending(w=>w.LastBattle).ThenBy(w=>w.Id).ToArray();

    private void OpenWarBriefing(War? chosen=null)
    {
        var target=chosen??Theatres().FirstOrDefault();
        if(target==null){Modal("world");_yearIndex=0;return;}
        _warNumber=target.Id;_mappedWar=null;
        StaffView(target,target.Involves(Side.Tag)?Side.Tag:target.A,false);
        if(_modal=="world")SubWindow("war");
        else Modal("war");
    }
    private void ChangeTheatre(int direction)
    {
        var list=Theatres();
        if(list.Length==0)return;
        int index=Array.FindIndex(list,w=>w.Id==_warNumber);
        _warNumber=list[(Math.Max(0,index)+direction+list.Length)%list.Length].Id;
        var chosen=S.Wars.First(w=>w.Id==_warNumber);
        StaffView(chosen,chosen.Involves(Side.Tag)?Side.Tag:chosen.A,false);
    }
    private void UpdateWarChart(War war,Country a,Country b,Engagement[] active)
    {
        int page=_warObjectives?_modalPage:-1;
        if(_mappedWar==war && _mappedDay==S.Day && _mappedVersion==S.Revision && page==_mappedPage)return;
        _mappedPage=page;
        _mappedWar=war;_mappedDay=S.Day;_mappedVersion=S.Revision;
        _sectorLeft=Game.InspectSector(a,b.Tag);
        _sectorRight=Game.InspectSector(b,a.Tag);
        var area=new HashSet<int>();
        foreach(int id in Game.Lands(a.Tag))
        {
            foreach(int n in Map[id].Adjacent)
            {
                if(Game.Controller(n)!=b)continue;
                area.Add(id);area.Add(n);
            }
        }
        foreach(var battle in active){area.Add(battle.From);area.Add(battle.To);}
        _contactAreas=area.ToArray();
        if(area.Count==0)
        {
            foreach(var beach in new[]{war.CrossingA,war.CrossingB})
            {
                if(beach.From<=0 || beach.To<=0)continue;
                if(S.Fog && Player!=null && !Game.Allies(Side,Game.Controller(beach.From)))continue;
                area.Add(beach.From);area.Add(beach.To);
            }
            if(area.Count==0){area.Add(a.Capital);area.Add(b.Capital);}
        }
        int focus=active.FirstOrDefault()?.To??area.MinBy(i=>Distance(a.Capital,i)+Distance(b.Capital,i));
        if(_contactAreas.Length>8)
        {
            // A remote island landing must not shrink a continental front
            // to a single pixel. Other contacts remain accessible below.
            var continental=area.Where(i=>Distance(i,focus)<2550).ToArray();
            if(continental.Length>6)area=[..continental];
        }
        if(_warObjectives)
        {
            var selected=new HashSet<int>();
            var op=war.For(_warDeskTag);
            if(op.Active && page==0)
            {
                selected.Add(op.Goal);selected.Add(op.Staging);selected.UnionWith(op.Path);
            }
            foreach(var o in _warTargets.Skip(page*2).Take(2))
            {
                selected.Add(o.At);selected.UnionWith(o.Path);
                if(o.Axis>0)selected.Add(o.Axis);
            }
            if(selected.Count>0)
            {
                area.RemoveWhere(i=>!selected.Any(n=>Distance(i,n)<255));
                area.UnionWith(selected);
            }
        }
        float west=area.Min(i=>Map[i].X),east=area.Max(i=>Map[i].X);
        float north=area.Min(i=>Map[i].Y),south=area.Max(i=>Map[i].Y);
        var extent=new Vector2(east-west,south-north);
        var middle=new Vector2((east+west)/2,(north+south)/2);
        float step=Math.Max((extent.X+65)/_warPlate.Size.X,(extent.Y+53)/_warPlate.Size.Y)*1.2f;
        var size=_warPlate.Size*step;
        _warRange=new Rect2(middle-size*.5f,size);
        const int width=546,height=294;
        var rgb=new byte[width*height*3];
        var palette=new Color[Map.Length];
        var tint=new byte[Map.Length];
        palette[0]=new("142b3d");
        for(int i=1;i<Map.Length;i++)
        {
            var host=Game.Controller(i);
            var color=host==a?WestInk:host==b?EastInk:
                Game.Allies(a,host)?WestInk.Darkened(.31f):Game.Allies(b,host)?EastInk.Darkened(.32f):new Color("65695c");
            tint[i]=host==a?(byte)1:host==b?(byte)2:(byte)3;
            palette[i]=color;
        }
        var above=new int[width];
        int k=0;
        for(int y=0;y<height;y++)
        {
            int previous=-1;
            float cy=_warRange.Position.Y+step*y;
            for(int x=0;x<width;x++)
            {
                float cx=_warRange.Position.X+x*step;
                int id=_map.Id((int)cx,(int)cy);
                var color=palette[id];
                if(id>0)
                {
                    float slope=_map.Elevation(cx+2,cy+2)-_map.Elevation(cx-2,cy-2);
                    color*=Math.Clamp(.98f+slope*.10f,.65f,1.29f);
                    if(Game.R(id).Control!=Game.R(id).Owner && (x+y)%10<2)color=color.Lightened(.12f);
                    if(previous!=id || above[x]!=id)
                    {
                        if(previous>=0 && tint[previous]!=tint[id] || tint[above[x]]!=tint[id])
                            color=color.Darkened(.68f);
                        else if(step<.85)color=color.Darkened(.17f);
                    }
                }
                previous=id;above[x]=id;
                rgb[k++]=(byte)color.R8;rgb[k++]=(byte)color.G8;rgb[k++]=(byte)color.B8;
            }
        }
        using var image=Image.CreateFromData(width,height,false,Image.Format.Rgb8,rgb);
        if(_warChart==null)_warChart=ImageTexture.CreateFromImage(image);
        else _warChart.Update(image);
    }
    private Vector2 WarPoint(int i)=>_warPlate.Position+
        (new Vector2(Map[i].X,Map[i].Y)-_warRange.Position)/_warRange.Size*_warPlate.Size;
    private void VisitWarField(int id)
    {
        if(id<=0)return;
        Close();_area=id;Panel("area");_flight=null;
        _map.Focus(id,Math.Clamp(_map.Zoom,3.4f,7.8f),new(913,445));
    }

    private void DrawWarMap(War war,Engagement[] active)
    {
        var plate=_warPlate;
        _pen.DrawTextureRect(_warChart!,plate,false);
        Frame(plate.Position.X-1,plate.Position.Y-1,plate.Size.X+2,plate.Size.Y+2,Brass,2);
        HitArea(plate,"战区地图",()=>
        {
            var p=_warRange.Position+(_pointer-plate.Position)/plate.Size*_warRange.Size;
            VisitWarField(_map.Id((int)p.X,(int)p.Y));
        },"点击查看具体地块。斜纹为占领区。");
        var occupied=new List<Rect2>();
        if(_warObjectives)ObjectiveMarkers(war,occupied);
        foreach(var battle in active)
        {
            var p=WarPoint(battle.To);
            if(!plate.Grow(-15).HasPoint(p))continue;
            var marker=Rect(p.X-14,p.Y-14,28,28);
            if(occupied.Any(r=>r.Intersects(marker)))continue;
            occupied.Add(marker);
            Dot(p.X,p.Y,13,Black);Dot(p.X,p.Y,11,battle.Attacker==war.A?WestInk:EastInk);
            Ring(p.X,p.Y,10,Paper,1);Icon("army",p.X,p.Y,15,White);
            HitArea(marker,"战区交战 "+AtName(battle.To),()=>{Close();BattleView(battle.Id);},ContactHint(battle));
        }
        int shown=0;
        IEnumerable<Place> priorityLabels=_warObjectives?_warTargets.Skip(2*_modalPage).Take(2).Select(o=>Map[o.At]):[];
        var labels=priorityLabels.Concat(active.Select(t=>Map[t.To])).Concat(
            Hubs.Where(p=>p.Value>=3 && _warRange.HasPoint(new Vector2(p.X,p.Y)))
                .OrderByDescending(p=>p.Capital).ThenByDescending(p=>p.Value)).DistinctBy(p=>p.Id);
        foreach(var p in labels)
        {
            var at=WarPoint(p.Id);
            if(!plate.Grow(-10).HasPoint(at))continue;
            var contact=active.FirstOrDefault(e=>e.To==p.Id);
            bool covered=occupied.Any(r=>r.HasPoint(at));
            bool objective=_warObjectives && _warTargets.Skip(_modalPage*2).Take(2).Any(o=>o.At==p.Id);
            if(contact==null && covered && !p.Capital && p.Value<7 && !objective)continue;
            float gap=covered?19:8;
            float w=Math.Min(154,Measure(_bold,14,p.Name)+9);
            Rect2 rect=default;
            foreach(var candidate in new[]{Rect(at.X+gap,at.Y-11,w,22),Rect(at.X-gap-w,at.Y-11,w,22),
                Rect(at.X-w*.5f,at.Y-gap-22,w,22),Rect(at.X-w*.5f,at.Y+gap,w,22),
                Rect(at.X-w-20,at.Y-36,w,22),Rect(at.X+20,at.Y+14,w,22)})
            {
                if(!plate.Encloses(candidate) || occupied.Any(r=>r.Intersects(candidate.Grow(2))))continue;
                rect=candidate;break;
            }
            if(rect.Size==Vector2.Zero)continue;
            occupied.Add(rect.Grow(3));
            if(!covered)
            {
                if(p.Capital)Star(at.X,at.Y,8,Gold);
                else {Dot(at.X,at.Y,4,Black);Dot(at.X,at.Y,2.7f,Paper);}
            }
            LabelAt(rect.Position.X,rect.Position.Y,p.Name,14,contact==null?White:Gold,w,_bold,outline:3);
            HitArea(rect,p.Name,()=>
            {
                if(contact==null)VisitWarField(p.Id);
                else {Close();BattleView(contact.Id);}
            },contact==null?Name(Game.R(p.Id).Control)+"  ·  查看地块":ContactHint(contact));
            if(++shown==12)break;
        }
    }

    private void ObjectiveMarkers(War war,List<Rect2> occupied)
    {
        var op=war.For(_warDeskTag);
        void Path(int start,int[] route,Color ink,float width)
        {
            if(start<=0 || route.Length==0)return;
            var points=route.Prepend(start).Select(WarPoint).ToArray();
            if(points.Any(p=>!_warPlate.Grow(-1).HasPoint(p)))return;
            _pen.DrawPolyline(points,Op(Black,.77f),width+2.5f,true);
            _pen.DrawPolyline(points,ink,width,true);
            for(int k=0;k<points.Length;k+=2)Dot(points[k].X,points[k].Y,width*.9f,ink);
        }
        foreach(var entry in _warTargets.Skip(2*_modalPage).Take(2))
            if(entry.At!=op.Goal)Path(entry.Axis,entry.Path,Op(Paper,.78f),1.6f);
        if(op.Active && op.Staging!=0 && _modalPage==0)
        {
            var start=WarPoint(op.Staging);var end=WarPoint(op.Goal);
            if(op.Path.Length>0)Path(op.Staging,op.Path,Gold,3.4f);
            else Arrow(start,end,Gold,!op.Advancing);
            Dot(start.X,start.Y,6,Dark);Dot(start.X,start.Y,4,Gold);
            Ring(end.X,end.Y,15,Gold,2);
            HitArea(Rect(end.X-14,end.Y-14,28,28),"主攻目标",()=>VisitWarField(op.Goal),op.Reason);
        }
        for(int i=0;i<2 && _modalPage*2+i<_warTargets.Length;i++)
        {
            int n=_modalPage*2+i;var target=_warTargets[n];
            var loc=WarPoint(target.At);
            if(!_warPlate.Grow(-11).HasPoint(loc))continue;
            var marker=Rect(loc.X-12,loc.Y-12,24,24);
            if(occupied.Any(r=>r.Intersects(marker)))continue;
            occupied.Add(marker);
            Dot(loc.X,loc.Y,12,Black);Dot(loc.X,loc.Y,10,n==_modalPage*2?Gold:Bone);
            CenterText(loc.X-11,loc.Y-8,22,(n+1).ToString(),14,Black,_mono);
            HitArea(marker,"候选目标 "+target.Name,()=>VisitWarField(target.At),target.Reason);
        }
    }
    private void ObjectiveDesk(War war)
    {
        var actor=Game.C(_warDeskTag);
        string next=war.Other(_warDeskTag);
        var op=war.For(_warDeskTag);
        bool known=Game.SharesGround(Game.C(next));
        Button(832,519,242,36,actor.Name+"  ·  切换视角",known?()=>StaffView(war,next,true):null,
            known?"从对方参谋部查看候选方向":"战争迷雾下无法查看对方作战计划",glyph:"flag",size:15);
        Bevel(527,563,546,54,Inset,Line);
        bool requested=actor.Priority>0 && Game.Controller(actor.Priority).Tag==next && (!op.IsOrder || op.Goal!=actor.Priority);
        string route=requested?"待下达 · "+AtName(actor.Priority):op.Active?
            $"{op.Stage}   {AtName(op.Staging)} → {AtName(op.Goal)}":op.LastResult.Length>0?op.LastResult:"等待战役计划";
        LabelAt(541,568,route,16,Paper,410,_bold);
        string status=requested?"参谋部将在下次战区评估时调整集结地":
            op.Active && op.Waiting!=""?$"准备 {op.Preparation:P0}    {op.Waiting}":op.Active?
            $"准备 {op.Preparation:P0}    推进 {op.ProgressKm:0} km    累计油耗 {op.FuelCost:0}":
            "目标根据铁路、补给、地形和前线兵力排序";
        LabelAt(541,592,status,14,Muted,407);
        if(op.Active && !requested)
        {
            var quote=Simulation.OperationFuel(actor,next,op);
            HitArea(Rect(535,565,414,49),"战役用油",hint:quote.Summary+
                $"\n战区陆军日常用油 {quote.DailyGround:0.0}，本次战役累计追加 {op.FuelCost:0.0}"+
                "\n只计本战区地面部队。集结受运输限制，等待战机时停止追加用油。");
        }
        if(actor==Player && actor.Priority>0 && Game.Controller(actor.Priority).Tag==next)
            Button(961,572,101,34,"撤销主攻",()=>Send("priority off"),"停止以此处为全军优先目标",size:14);
        else if(op.Active)
        {
            bool hot=HitArea(Rect(958,567,107,45),"查看集结地",()=>VisitWarField(op.Staging),op.Reason+"\n点击查看集结地");
            CenterText(959,570,102,"集结地",14,hot?White:Gold,_bold);
            Meter(968,596,85,7,op.Preparation,Green);
        }
        _modalPage=Math.Clamp(_modalPage,0,Math.Max(0,(_warTargets.Length-1)/2));
        if(_warTargets.Length==0)
            Para(541,645,514,"参谋部尚未找到有陆上通路的候选目标。先检查战区兵力和补给，海外行动需另行准备登陆。",16,Muted,3);
        for(int i=0;i<2 && _modalPage*2+i<_warTargets.Length;i++)
        {
            int number=_modalPage*2+i;
            var entry=_warTargets[number];int y=624+i*63;
            bool priority=actor.Priority==entry.At || op.Active && entry.At==op.Goal;
            string tip=entry.Reason+(entry.Axis>0?$"\n途经 {entry.Path.Length} 格  ·  部队准备 {entry.Readiness:P0}    出发地到货 {entry.Transport:P0}":"");
            bool hot=HitArea(Rect(527,y,423,57),entry.Name+"方向",()=>VisitWarField(entry.At),tip);
            Bevel(527,y,546,57,hot?Steel:Gun,priority?Gold:Line);
            Dot(548,y+28,13,i==0?Gold:Bone);CenterText(535,y+18,26,(number+1).ToString(),15,Black,_mono);
            LabelAt(571,y+3,entry.Name,17,White,157,_bold);
            Right(946,y+5,$"评分 {entry.Score:0.0}   {(entry.Axis>0?"折算":"直线")} {entry.Distance:0} km",14,Muted,_zh,215);
            string text=entry.Axis==0?entry.Reason:
                $"{entry.Reason.Split('，')[0]}   从{AtName(entry.Axis)}出发   到货 {entry.Transport:P0}";
            LabelAt(571,y+30,text,14,priority?Gold:Bone,372,_zh);
            if(actor==Player)Button(960,y+10,103,36,entry.At==actor.Priority?"优先目标":"指定主攻",
                entry.At!=actor.Priority?()=>Send($"priority {entry.At}"):null,
                "设定本国参谋部的优先方向。亲自指挥时仍需给部队下令。",size:14,active:entry.At==actor.Priority);
            else Button(960,y+10,103,36,"查看地块",()=>VisitWarField(entry.At),tip,size:14);
        }
    }

    private void CombatantColumn(War war,Country c,Simulation.SectorPosture posture,int x,bool left)
    {
        const int w=331;
        var ink=left?WestInk:EastInk;
        var enemy=war.Other(c.Tag);
        bool own=Player==c;
        bool known=Game.SharesGround(c);
        var formations=c.Armies.Where(u=>u.Theatre==enemy).ToArray();
        var losses=left?war.LossA:war.LossB;
        int assigned=formations.Sum(u=>u.Divisions);
        double Mean(Func<Army,double> val)=>formations.Sum(u=>u.Divisions*val(u))/Math.Max(1,assigned);
        Bevel(x,138,w,611,Inset,Black,true);
        Bevel(x+2,140,w-4,74,ink.Darkened(.69f),Black);
        Box(x+3,140,w-6,3,ink);
        Flag(c.Tag,x+14,157,70,42);
        LabelAt(x+96,145,c.Name,20,White,220,_bold);
        LabelAt(x+96,177,c.Bloc==""?"未加入阵营":c.Bloc,15,Paper,149);
        Right(x+w-11,177,left?"进攻方":"防守方",15,ink.Lightened(.45f),_zh,70);
        void Info(int y,string text,string value,Color? tint=null,string hint="")
        {
            LabelAt(x+16,y,text,16,Muted,146);
            Right(x+w-15,y,value,16,tint??White,_bold,164);
            if(hint!="" && HitArea(Rect(x+9,y-2,w-18,30),text,null,hint))Box(x+9,y-2,w-18,30,Op(Bone,.06f));
        }
        Section(x+15,229,w-30,"本战区",known?posture.Assessment:"侦察受限");
        Info(269,"已分配",known?assigned+" 师":"情报不足",Gold);
        Info(302,"前沿 / 可机动",known?$"{posture.OnLine} / {posture.Fit} 师":"—",null,
            "可机动部队要在前沿待命，有足够组织度和物资，且未接到手动命令。");
        Info(335,"在途 / 轮休",known?$"{posture.InTransit} / {posture.Reorganizing} 师":"—");
        Info(368,"断供",known?posture.CutOff+" 师":"—",known && posture.CutOff>0?Red:null,
            "没有通往后方的有效补给路线。随军物资消耗完后，战力会大幅降低。");
        Info(401,"军事损失",K(losses)+" 人",Red);
        double org=Mean(u=>u.Org),supply=Mean(u=>u.Supply);
        void Readout(int y,string name,double value,Color bar)
        {
            Small(x+16,y,name,Muted,80);
            Meter(x+91,y+6,153,10,known?value:0,bar);
            Right(x+w-15,y,known && assigned>0?value.ToString("P0"):"—",14,known && value<.33?Red:Bone,_mono,60);
        }
        Readout(436,"组织度",org,Green);Readout(464,"补给",supply,Blue);
        Section(x+15,506,w-30,"国家动员",c.Name);
        Info(544,"现役 / 后备",known?K(c.Fielded)+" / "+K(c.Reserves):"—");
        if(known)Info(578,"军工 / 船坞",$"{c.Mills} / {c.Yards:0}");
        else Info(578,"军工估计",Game.Intelligence(Side,c).Mills.Display);
        Info(612,"丧失胜利点",c.VictoryLoss.ToString("P0"),c.VictoryLoss>.32?Red:White);
        Meter(x+15,643,w-30,9,c.VictoryLoss/Game.BreakingPoint(c),ink);
        Small(x+15,659,$"预计崩溃线 {Game.BreakingPoint(c):P0}    战争支持 {c.Support:0}%",Muted,w-30);
        HitArea(Rect(x+11,637,w-22,48),"崩溃进度",null,"胜利点按本土估算。首都失守、海上封锁和有生力量枯竭也会影响投降。");
        if(own)
        {
            Button(x+14,697,149,39,"选择战区部队",assigned==0?null:()=>
            {
                Close();SelectForces(formations.Select(u=>u.Id),true);
            },"选中本战区所有已分配部队",true,size:15);
            var vulnerable=formations.MinBy(u=>u.Issued);
            Button(x+169,697,148,39,"检查最弱补给",vulnerable==null?null:()=>
            {
                Close();OpenSupplies(vulnerable.At,true);
            },"追查当日收到物资比例最低的部队",size:15);
        }
        else
        {
            Button(x+15,697,145,39,"外交",()=>{Close();_foreign=c.Tag;Panel("diplomacy");},glyph:"world",size:16);
            Button(x+169,697,148,39,"定位首都",()=>VisitWarField(c.GovernmentAt),glyph:"target",size:16);
        }
    }

    private void WarReport()
    {
        var wars=Theatres();
        int n=Array.FindIndex(wars,w=>w.Id==_warNumber);
        if(n<0){WorldView();return;}
        var war=wars[n];var a=Game.C(war.A);var b=Game.C(war.B);
        var active=S.Battles.Where(e=>e.War==war.Id && CanSee(e)).OrderByDescending(e=>Map[e.To].Value).ThenBy(e=>e.Id).ToArray();
        var recent=S.BattleReports.Where(e=>e.War==war.Id && CanSee(e)).Reverse().ToArray();
        UpdateWarChart(war,a,b,active);
        Window(142,48,1316,800,"战区态势",$"{n+1} / {wars.Length}     THEATRE");
        CenterText(490,67,620,a.Name+"   —   "+b.Name,22,White,_bold);
        CombatantColumn(war,a,_sectorLeft!,172,true);
        CombatantColumn(war,b,_sectorRight!,1097,false);
        Bevel(527,138,546,66,Gun,Black);
        CenterText(537,143,526,war.Reason,17,Bone,_bold);
        CenterText(537,173,526,$"{Format(war.Start,war.StartHour)}  开战     第 {S.Day-war.Start+1:N0} 天     接触地块 {_contactAreas.Length}",15,Muted);
        DrawWarMap(war,active);
        var lines=active.Concat(recent).ToArray();
        bool known=Game.SharesGround(Game.C(_warDeskTag));
        bool shared=Game.SharesGround(a) || Game.SharesGround(b);
        Button(527,519,118,36,"近期战况",()=>StaffView(war,_warDeskTag,false),active:!_warObjectives,size:15);
        Button(653,519,118,36,"主攻方向",known?()=>StaffView(war,_warDeskTag,true):null,
            known?"查看战役目标、准备度和集结地":"需要己方或盟军情报",active:_warObjectives,size:15);
        if(!_warObjectives)Right(1071,527,(shared?"":"目视 ")+active.Length+" 处正在交战",15,Muted);
        if(_warObjectives)ObjectiveDesk(war);
        else if(lines.Length==0)
        {
            var side=war.Involves(Side.Tag)?Side:a;
            var op=war.For(side.Tag);
            var crossing=war.Crossing(side.Tag);
            string state=op.Active && (!S.Fog || Player==null || side==Player)?
                $"{op.Stage}    {AtName(op.Staging)} → {AtName(op.Goal)}":
                !shared?"暂无可核实的战报":_contactAreas.Length==0?"双方没有接壤地块":"前沿暂未交火";
            CenterText(539,598,522,state,19,Paper,_bold);
            if(crossing.Status!="" && (!S.Fog || Player==null || side==Player))
                CenterText(539,640,522,crossing.Status,16,Muted);
        }
        if(!_warObjectives)_modalPage=Math.Clamp(_modalPage,0,Math.Max(0,(lines.Length-1)/3));
        for(int i=0;!_warObjectives && i<3 && _modalPage*3+i<lines.Length;i++)
        {
            var item=lines[_modalPage*3+i];
            int y=563+i*61;
            bool over=HitArea(Rect(527,y,546,56),"战区战报 "+AtName(item.To),
                ()=>{Close();BattleView(item.Id);if(!item.Active)_tab=5;},ContactHint(item));
            Bevel(527,y,546,56,over?Steel:Gun,over?Brass:Line);
            Flag(item.Attacker,540,y+15,39,25);
            LabelAt(590,y+3,AtName(item.To)+"  ·  "+ContactResult(item),16,White,279,_bold);
            if(Game.GroundBattleShared(item))
            {
                Small(590,y+29,Format(item.Active?item.Begin:item.Finish)+"   双方损失 "+K(item.LossA+item.LossB),Muted,271);
                Right(1056,y+6,$"推进 {item.Progress:P0}",15,Gold,_bold,151);
                Meter(883,y+34,173,8,item.Progress,item.Attacker==war.A?WestInk:EastInk);
            }
            else
            {
                Small(590,y+29,"双方尚未共享战报",Muted,271);
                Right(1056,y+18,"目视接触",15,Gold,_bold,151);
            }
        }
        Button(174,774,158,44,"上一战区",n>0?()=>ChangeTheatre(-1):null,"←",glyph:"prev",size:16);
        Button(340,774,161,44,"下一战区",n+1<wars.Length?()=>ChangeTheatre(1):null,"→",glyph:"next",size:16);
        if(_warObjectives)Pager(532,777,536,_modalPage,_warTargets.Length,2,page=>_modalPage=page);
        else if(lines.Length>3)Pager(532,777,536,_modalPage,lines.Length,3,page=>_modalPage=page);
        else CenterText(533,783,534,"点击地图进入地块，点击战报查看逐日战况",16,Muted);
        Button(1098,774,160,44,"世界局势",()=>{Modal("world");_yearIndex=0;},glyph:"world",size:16);
        Button(1266,774,160,44,"返回地图",Close,"关闭态势图",true,"target",16);
    }
}
