using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private int _warNumber;
    private ImageTexture? _warChart;
    private readonly Rect2 _warPlate=new(527,217,546,294);
    private Rect2 _warRange;
    private War? _mappedWar;
    private int _mappedDay=-1,_mappedVersion=-1;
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
        if(_modal=="world")SubWindow("war");
        else Modal("war");
    }
    private void ChangeTheatre(int direction)
    {
        var list=Theatres();
        if(list.Length==0)return;
        int index=Array.FindIndex(list,w=>w.Id==_warNumber);
        _warNumber=list[(Math.Max(0,index)+direction+list.Length)%list.Length].Id;
        _modalPage=0;RequestRedraw();
    }
    private void UpdateWarChart(War war,Country a,Country b,Engagement[] active)
    {
        if(_mappedWar==war && _mappedDay==S.Day && _mappedVersion==S.Revision)return;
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
        var labels=active.Select(t=>Map[t.To]).Concat(
            Hubs.Where(p=>p.Value>=3 && _warRange.HasPoint(new Vector2(p.X,p.Y)))
                .OrderByDescending(p=>p.Capital).ThenByDescending(p=>p.Value)).DistinctBy(p=>p.Id);
        foreach(var p in labels)
        {
            var at=WarPoint(p.Id);
            if(!plate.Grow(-10).HasPoint(at))continue;
            var contact=active.FirstOrDefault(e=>e.To==p.Id);
            bool covered=occupied.Any(r=>r.HasPoint(at));
            if(contact==null && covered && !p.Capital && p.Value<7)continue;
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

    private void CombatantColumn(War war,Country c,Simulation.SectorPosture posture,int x,bool left)
    {
        const int w=331;
        var ink=left?WestInk:EastInk;
        var enemy=war.Other(c.Tag);
        bool own=Player==c;
        bool known=!S.Fog || Player==null || Game.Allies(Side,c);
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
        Info(578,"军工 / 船坞",$"{c.Mills} / {c.Yards:0}");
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
        var active=S.Battles.Where(e=>e.War==war.Id).OrderByDescending(e=>Map[e.To].Value).ThenBy(e=>e.Id).ToArray();
        var recent=S.BattleReports.Where(e=>e.War==war.Id).Reverse().ToArray();
        UpdateWarChart(war,a,b,active);
        Window(142,48,1316,800,"战区态势",$"{n+1} / {wars.Length}     THEATRE");
        CenterText(490,67,620,a.Name+"   —   "+b.Name,22,White,_bold);
        CombatantColumn(war,a,_sectorLeft!,172,true);
        CombatantColumn(war,b,_sectorRight!,1097,false);
        Bevel(527,138,546,66,Gun,Black);
        CenterText(537,143,526,war.Reason,17,Bone,_bold);
        CenterText(537,173,526,$"{Format(war.Start)}  开战     第 {S.Day-war.Start+1:N0} 天     接触地块 {_contactAreas.Length}",15,Muted);
        DrawWarMap(war,active);
        var lines=active.Concat(recent).ToArray();
        Section(528,528,546,"近期战况",active.Length+" 处正在交战");
        if(lines.Length==0)
        {
            var side=war.Involves(Side.Tag)?Side:a;
            var op=war.For(side.Tag);
            var crossing=war.Crossing(side.Tag);
            string state=op.Active && (!S.Fog || Player==null || side==Player)?
                $"{op.Stage}    {AtName(op.Staging)} → {AtName(op.Goal)}":
                _contactAreas.Length==0?"双方没有接壤地块":"前沿暂未交火";
            CenterText(539,598,522,state,19,Paper,_bold);
            if(crossing.Status!="" && (!S.Fog || Player==null || side==Player))
                CenterText(539,640,522,crossing.Status,16,Muted);
        }
        _modalPage=Math.Clamp(_modalPage,0,Math.Max(0,(lines.Length-1)/3));
        for(int i=0;i<3 && _modalPage*3+i<lines.Length;i++)
        {
            var item=lines[_modalPage*3+i];
            int y=563+i*61;
            bool over=HitArea(Rect(527,y,546,56),"战区战报 "+AtName(item.To),
                ()=>{Close();BattleView(item.Id);if(!item.Active)_tab=5;},ContactHint(item));
            Bevel(527,y,546,56,over?Steel:Gun,over?Brass:Line);
            Flag(item.Attacker,540,y+15,39,25);
            LabelAt(590,y+3,AtName(item.To)+"  ·  "+ContactResult(item),16,White,279,_bold);
            Small(590,y+29,Format(item.Active?item.Begin:item.Finish)+"   双方损失 "+K(item.LossA+item.LossB),Muted,271);
            Right(1056,y+6,$"推进 {item.Progress:P0}",15,Gold,_bold,151);
            Meter(883,y+34,173,8,item.Progress,item.Attacker==war.A?WestInk:EastInk);
        }
        Button(174,774,158,44,"上一战区",n>0?()=>ChangeTheatre(-1):null,"←",glyph:"prev",size:16);
        Button(340,774,161,44,"下一战区",n+1<wars.Length?()=>ChangeTheatre(1):null,"→",glyph:"next",size:16);
        if(lines.Length>3)Pager(532,777,536,_modalPage,lines.Length,3,page=>_modalPage=page);
        else CenterText(533,783,534,"点击地图进入地块，点击战报查看逐日战况",16,Muted);
        Button(1098,774,160,44,"世界局势",()=>{Modal("world");_yearIndex=0;},glyph:"world",size:16);
        Button(1266,774,160,44,"返回地图",Close,"关闭态势图",true,"target",16);
    }
}
