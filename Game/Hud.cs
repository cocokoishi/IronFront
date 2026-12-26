using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private static readonly int[] ModesImage=[14,19,2,17,4,9,7,16,6];
    private ImageTexture? _mini;
    private int _miniChange=-1;
    private GameState? _miniOwner;
    private readonly int[] _miniCells=new int[MiniWidth*MiniHeight];
    private readonly string?[] _miniControllers=new string?[MiniWidth*MiniHeight];
    private readonly byte[] _miniAtlas=new byte[MiniWidth*MiniHeight*3];
    private bool _reports,_collapsedTheatres;
    private int _armyPage;
    private const int MiniX=1372,MiniY=731,MiniWidth=174,MiniHeight=98;
    private bool _showMini=true;
    partial void Hud()
    {
        CommandBar(Side);
        if(S.Exercise!=null)Lesson(S.Exercise);
        else if(_briefExpanded && EntryVisible && Game.OpeningStatus() is {} status)OpeningCard(status);
        else TheaterList();
        CommandStrip();
        MapTools();
        if(_order!="" && _panel!="army")
        {
            Bevel(570,669,500,36,Op(Ink,.97f),Gold);
            Badge(19,592,687,22);
            string text=_order switch {
                "line"=>_lineStart==0?"按住左键，在己方陆地拖出防线":"松开鼠标或点选防线终点",
                "border"=>"点击要防备的邻国，沿边界布防",
                "plan"=>"点选目标城市，或拖出进攻目标线",
                "thrust"=>"点选纵深目标，部队将集中突破",
                "land"=>"点击敌方港口，准备两栖登陆",
                "wingbase"=>"选择己方机场",
                "airgoal"=>"在虚线范围内点击任务目标",
                "rebasewing"=>"选择另一座有空位的己方机场",
                "relief"=>"选择受援方控制的地块",
                "support"=>"选择相邻敌格，进攻时提供火力支援",
                _=>"点击地图指定目标"};
            CenterText(610,674,448,text+"     ·     Esc 取消",16,Paper);
        }
    }

    private void TheaterList()
    {
        var side=Side;
        const float x=1354,w=239;
        float y=124;
        if(EntryVisible)
        {
            Button(x,y,w,33,"战役简报",()=>{_briefExpanded=true;_map.Invalidate();},"返回开局目标、主力和预备队",glyph:"flag",size:15);
            y+=39;
        }
        var groups=side.Armies.GroupBy(a=>a.Theatre).OrderByDescending(g=>g.Sum(a=>a.Divisions)).Take(4).ToArray();
        int height=43+(_collapsedTheatres?0:Math.Max(groups.Length,1)*57);
        Casting(x,y,w,height);
        HitArea(Rect(x,y,w,height),"");
        Flag(side.Tag,x+10,y+11,32,20);
        LabelAt(x+50,y+8,Player==null?"观察 · "+side.Name:side.Name+"战区",16,White,111,_bold);
        Right(x+194,y+9,side.Divisions+" 师",14,Gold,_bold,68);
        Button(x+w-34,y+7,26,25,"",()=>_collapsedTheatres=!_collapsedTheatres,
            _collapsedTheatres?"展开战区":"折叠战区",glyph:_collapsedTheatres?"plus":"minus");
        if(!_collapsedTheatres)
        {
            float fy=y+38;
            foreach(var group in groups)
            {
                var corps=group.ToArray();
                string opponent=group.Key;
                var featured=corps.FirstOrDefault(a=>S.Battles.Any(b=>b.Lead==a.Id))??corps[0];
                var theatre=opponent==""?(side.AtWar?"战略预备队":"本土防务"):Name(opponent)+"方向";
                var contact=S.Battles.FirstOrDefault(b=>opponent!="" && (b.Attacker==side.Tag && b.Defender==opponent ||
                    b.Attacker==opponent && b.Defender==side.Tag));
                bool hot=HitArea(Rect(x+7,fy,w-14,54),theatre,()=>{
                    if(Player==null)CenterOn(featured.At);
                    else SelectForces(corps.Select(u=>u.Id),true);
                },$"{theatre}   {corps.Length} 军 · {corps.Sum(a=>a.Divisions)} 师\n点击选中战区部队，右键定位",()=>CenterOn(contact?.To??featured.At));
                Bevel(x+7,fy,w-14,53,hot?Worn:Inset,hot?Brass:Black);
                Box(x+8,fy+1,3,50,contact!=null?Rust:Olive);
                LabelAt(x+17,fy+2,theatre,14,hot?Gold:White,129,_bold);
                Right(x+w-14,fy+3,contact!=null?AtName(contact.To):$"{corps.Length} 军",14,contact!=null?Red:Muted,_zh,88);
                int n=Math.Min(8,corps.Length);
                for(int i=0;i<n;i++)
                {
                    var a=corps[i];
                    float left=x+16+i*26;
                    bool chosen=_team.Contains(a.Id);
                    Bevel(left,fy+25,24,22,Ribbon(a.Leader).Darkened(chosen?.09f:.39f),chosen?Gold:Line,chosen);
                    CenterText(left,fy+26,24,(i==7 && corps.Length>8)?"+":a.Divisions.ToString(),13,White,_mono,2);
                    Meter(left+2,fy+44,20,4,a.Org,a.Supply<.45?Rust:Green);
                    HitArea(Rect(left,fy+25,24,23),"定位 "+a.Name,()=>FocusFormation(a),
                        $"{a.Name} · {AtName(a.At)}   {a.Divisions} 师\n组织度 {a.Org:P0}   补给 {a.Supply:P0}",()=>CenterOn(a.At));
                }
                fy+=57;
            }
            if(groups.Length==0)Button(x+10,fy+4,w-20,44,"训练第一支部队",()=>ToggleDesk("military",1),glyph:"army");
        }
        y+=height+8;
        if(Game.Fighting.Any())
        {
            var current=Game.Fighting.FirstOrDefault(f=>f.Involves(Side.Tag))??Game.Fighting.Last();
            bool hot=HitArea(Rect(x,y,w,34),"战争总览",()=>OpenWarBriefing(current),"打开战区态势   "+Binding("Alt + U","U")+"\n右键总览世界战事、损失与实力对比",()=>{_yearIndex=0;Modal("world");});
            Casting(x,y,w,34,hot?Bronze:new Color("39322b"));
            Badge(5,x+19,y+16,24,hot);
            LabelAt(x+38,y+5,Name(current.A)+"  —  "+Name(current.B),14,Bone,181,_bold);
            Icon("next",x+w-16,y+16,12,Brass);
            y+=42;
        }
        if(!_reports)y=BattleTicker(y);
        Reports(y);
    }
    private float BattleTicker(float y)
    {
        var ongoing=S.Battles.Where(LocalReport).OrderBy(b=>b.Unopposed).ThenByDescending(b=>Map[b.To].Value)
            .ThenBy(b=>b.Id).ToArray();
        var last=S.BattleReports.LastOrDefault(LocalReport);
        if(ongoing.Length==0 && (last==null || S.Day-last.Finish>16))return y;
        int rows=Math.Clamp((int)((581-y-35)/36),0,3);
        var items=ongoing.Length>0?ongoing.Take(rows).ToArray():rows>0?new[]{last!}:[];
        const float x=1354,w=239;
        float h=39+items.Length*36;
        Casting(x,y,w,h,new("222b2c"));
        HitArea(Rect(x,y,w,h),"");
        bool hover=HitArea(Rect(x+4,y+3,w-8,31),"战斗记录",()=>{BattleView(items.FirstOrDefault()?.Id??0,false);_tab=3;},
            "交战部队、攻防因素、调集增援与战损   K");
        if(hover)Box(x+4,y+4,w-8,28,Worn);
        Badge(9,x+20,y+18,22);
        LabelAt(x+38,y+6,"战斗记录",15,hover?Gold:Bone,108,_bold);
        int moving=ongoing.Count(b=>b.Unopposed);
        Right(x+w-13,y+6,ongoing.Length==0?"最近战果":moving==0?ongoing.Length+" 处交战":
            moving==ongoing.Length?$"{moving} 处推进":$"{ongoing.Length-moving} 交战 · {moving} 推进",14,Gold);
        int row=0;
        foreach(var b in items)
        {
            float top=y+34+36*row++;
            bool favor=TakingOffense(b,S.Player);
            double score=favor?b.Forecast:1-b.Forecast;
            bool advance=b.Active && b.Unopposed;
            var tone=advance?favor?Blue:Red:score<.42?Red:score>.58?Green:Gold;
            bool hot=HitArea(Rect(x+5,top,w-10,34),"交战 "+AtName(b.To),()=>BattleView(b.Id),ContactHint(b),()=>LookAtContact(b));
            Bevel(x+6,top,w-12,33,hot?Worn:Inset,hot?Gold:Black);
            Flag(favor?b.Defender:b.Attacker,x+11,top+7,29,18);
            LabelAt(x+47,top+3,AtName(b.To),15,White,99,_bold);
            string detail=advance?(favor?"推进 ":"敌进 ")+b.Progress.ToString("P0"):
                b.Active?(favor?"攻 ":"守 ")+score.ToString("P0"):ContactResult(b);
            Right(x+w-12,top+3,detail,14,tone,_bold,85);
            Meter(x+48,top+26,w-63,4,advance?b.Progress:score,tone);
        }
        return y+h+7;
    }
    private void Reports(float top)
    {
        const float x=1354,w=239;
        var last=S.News.LastOrDefault();
        if(last==null)return;
        bool expanded=_reports;
        Casting(x,top,w,41,new("262e2e"));
        bool hot=HitArea(Rect(x+4,top+2,w-42,37),"最新电讯",()=>OpenArticle(last.Id),
            last.Title+"\n查看全文，右键打开档案",()=>Panel("wire"));
        Badge(23,x+21,top+20,27,hot);
        LabelAt(x+39,top+8,last.Title,15,hot?Gold:last.Severity>=3?Red:Bone,158,_bold);
        Button(x+w-34,top+8,26,25,"",()=>_reports=!_reports,expanded?"收起简报":"展开简报",glyph:expanded?"minus":"plus");
        if(!expanded)return;
        var recent=S.News.AsEnumerable().Reverse().Where(n=>n.Severity>=2 || Game.Relevant(n,Side.Tag)).Take(top>350?3:5).ToArray();
        float y=top+43;
        Casting(x,y,w,recent.Length*48+40);
        HitArea(Rect(x,y,w,recent.Length*48+40),"");
        foreach(var news in recent)
        {
            bool over=HitArea(Rect(x+5,y+3,w-10,46),news.Title,()=>OpenArticle(news.Id),news.Title+"\n右键定位",()=>{if(news.At>0)CenterOn(news.At);});
            if(over)Box(x+7,y+4,w-14,43,Op(White,.06f));
            LabelAt(x+12,y+4,news.Category,13,news.Severity>=3?Red:Brass,86,_bold);
            Right(x+w-12,y+5,news.Timestamp[5..],13,Muted,_mono);
            LabelAt(x+12,y+22,news.Title,14,over?Gold:White,w-26);
            Rule(x+12,y+46,w-24);y+=48;
        }
        Button(x+9,y+6,w-18,27,"查看全部电讯",()=>Panel("wire"),"打开新闻档案   "+Binding("F9","F8"),size:14);
    }

    private void MiniLocator()
    {
        var north=Vector2.Up.Rotated(Mathf.DegToRad(_map.Yaw));
        var center=new Vector2(1576,633);
        var foot=north.Orthogonal()*6;
        Tri(center+north*14,center-foot,center+foot,Red);
        Tri(center-north*12,center-foot,center+foot,Bone);
        Dot(center.X,center.Y,2.5f,Brass);
        if(!_showMini)return;
        Right(MiniX+MiniWidth,MiniY-25,$"×{_map.Zoom:0.0}",14,Gold,_mono,53);
        var path=new Vector2[]{Vector2.Zero,new(1600,0),new(1600,900),new(0,900),Vector2.Zero};
        for(int i=0;i<path.Length;i++)
        {
            var p=_map.Unproject(path[i]);
            path[i]=new(MiniX+Math.Clamp(p.X/Width,0,1)*MiniWidth,MiniY+Math.Clamp(p.Y/Height,0,1)*MiniHeight);
        }
        _pen.DrawPolyline(path,Black,3.5f,true);_pen.DrawPolyline(path,White,1.45f,true);
    }
    private void MapTools()
    {
        Casting(1558,614,36,223);
        HitArea(Rect(1558,614,36,223),"");
        Dot(1576,633,15,Black);Ring(1576,633,14,Copper,1);
        HitArea(Rect(1560,616,32,34),"正北",()=>Orbit(-_map.Yaw,0),"朝北   "+Binding("Alt + Z / C","Z / C")+" 环视",ResetSurvey);
        Button(1562,652,28,28,"",()=>CenterOn(Side.Capital),"定位首都   Home",glyph:"target");
        Button(1562,682,28,28,"3D",ToggleGround,"切换近景   G\n"+Binding("Alt + Q / E 俯仰   Alt + Z / C 环视\nShift + 中键拖动   Alt + R 复位","俯仰 Q / E   环视 Z / C\nShift + 中键拖动   R 复位"),_map.Perspective,size:13);
        Button(1562,712,28,28,"",()=>Dolly(WarTable.ScreenMid,1.21f),"放大",glyph:"plus");
        Button(1562,742,28,28,"",()=>Dolly(WarTable.ScreenMid,1/1.21f),"缩小",glyph:"minus");
        Button(1562,772,28,28,"",ToggleAtlas,"左键看纯地图   "+Binding("Ctrl + F9","F10")+
            "\n右键收起界面并保留立体部队   F11\n再次右键或按 Esc 返回",glyph:"eye",secondary:ToggleFieldView);
        Button(1562,802,28,28,"M",()=>_showMini=!_showMini,"显示或收起小地图   "+Binding("Alt + M","M"),_showMini,size:14);
        if(_showTroops && _map.Mode is not (6 or WarTable.NavalMode) && _panel!="supply")
        {
            string[] labels=["敌我","全部","收牌"];
            string[] tips=["仅保留本国和交战对手的军牌","显示视野内各国军牌","暂时隐藏军牌，保留立体模型和战斗"];
            for(int i=0;i<3;i++)
            {
                int choice=i;
                Button(MiniX-7+64*i,_showMini?667:802,60,32,labels[i],i==0 && Player==null?null:()=>SetUnitFilter(choice),
                    tips[i]+"   "+Binding("M","Y")+" 切换，右键恢复自动",UnitFilter==i,size:15,secondary:()=>SetUnitFilter(-1));
            }
        }
        if(_showMini)
        {
            Casting(MiniX-8,MiniY-29,MiniWidth+16,MiniHeight+37);
            HitArea(Rect(MiniX-8,MiniY-29,MiniWidth+16,MiniHeight+37),"");
            LabelAt(MiniX,MiniY-26,WarTable.Modes[_map.Mode]+"地图",14,Paper,104,_bold);
            WorldInset();
        }
        int n=WarTable.Modes.Length;
        Casting(1594-35*n-10,841,n*35+10,54);
        HitArea(Rect(1594-35*n-10,841,n*35+10,54),"");
        for(int i=0;i<n;i++)
        {
            int mode=i;float x=1589-(n-i)*35;
            bool active=_map.Mode==mode;
            var text=WarTable.Modes[i];
            bool over=HitArea(Rect(x,845,34,46),text,()=>SetMode(mode),text+"地图   "+Binding(OverlayKeys[i]+"   ","")+"Tab 轮换");
            Bevel(x,845,34,46,active?Bronze:over?Worn:Iron,active?Brass:Black,active);
            Badge(ModesImage[i],x+17,859,23,over || active);
            CenterText(x,871,34,text,12,active?Gold:Paper,_bold);
        }
        if(_map.Mode>0 && !_toastShown && _order=="")MapLegend();
    }
    private static readonly Color MiniOcean=new("102956");
    private void WorldInset()
    {
        if(_miniOwner!=S || _mini==null || _miniChange!=Game.ControlChanges)
        {
            _miniOwner=S;_miniChange=Game.ControlChanges;
            bool changed=false;
            for(int step=0;step<_miniCells.Length;step++)
            {
                if(_mini==null)_miniCells[step]=_map.Id(step%MiniWidth*Width/MiniWidth,step/MiniWidth*Height/MiniHeight);
                int cell=_miniCells[step];
                string tag=cell==0?"":Game.R(cell).Control;
                if(_miniControllers[step]==tag)continue;
                _miniControllers[step]=tag;changed=true;
                var tint=cell==0?MiniOcean:_map.Tint(tag);
                int at=step*3;
                _miniAtlas[at]=(byte)tint.R8;_miniAtlas[at+1]=(byte)tint.G8;_miniAtlas[at+2]=(byte)tint.B8;
            }
            if(changed || _mini==null)
            {
                using var img=Image.CreateFromData(MiniWidth,MiniHeight,false,Image.Format.Rgb8,_miniAtlas);
                if(_mini==null)_mini=ImageTexture.CreateFromImage(img);else _mini.Update(img);
            }
        }
        _pen.DrawTextureRect(_mini,Rect(MiniX,MiniY,MiniWidth,MiniHeight),false);
        Frame(MiniX,MiniY,MiniWidth,MiniHeight,Op(Brass,.84f));
        HitArea(Rect(MiniX,MiniY,MiniWidth,MiniHeight),"小地图",()=>{
            _flight=null;_map.Center=new Vector2((_pointer.X-MiniX)*Width/MiniWidth,(_pointer.Y-MiniY)*Height/MiniHeight);
            _map.Orient();
        },"点击跳转至世界任意地点");
    }
    private (string name,string color)[] LegendKey()
    {
        (string name,string color)[] key=_map.Mode switch
        {
            1=>[("林地","455a46"),("平原","898c59"),("干旱区","bc965e"),("山地","b5b3aa"),("积雪","ecead7")],
            2=>[("轴心","a6584e"),("同盟","5483ae"),("共产国际","903833"),("统一战线","cca95c"),("未结盟","8a8d7f")],
            3=>[("补给不足","a74437"),("约六成","d9b15e"),("补给充足","43957a"),("干线铁路","eee2c3")],
            4=>[("产能较低","465c61"),("工业集聚","d9a14a")],
            5=>Player==null?[("未参战","777e76"),("参战国保留国色","e3c58a")]:
                [("本国","618e75"),("交战","b75245"),("盟友","628aa1"),("其他","848a7d")],
            6=>[("空军基地 · 颜色越亮容量越高","66bcce")],
            8 when PassageOpen && _trip is {AtSea:true} t && _map.Zoom>=2.95f=>
                [(AtName(t.From)+" → "+AtName(t.To),"ebc677"),("预计 "+Format(t.Arrival)+" 抵达","94c3a5")],
            8 when PassageOpen && _trip!=null=>[("已航行","94c3a5"),("计划航线","ebc677"),("遇袭风险","cd725d")],
            8=>[("航路","91c3d5"),("封闭","ed8873"),("海战","d0a95c"),("点击海面查看舰队","9fbbaa")],
            7=>[("石油","514062"),("钢铁","629cc7"),("橡胶","1a8b58"),("煤炭","493b2e"),("转运线","e3c58a"),("运输中断","ed8873")],
            _=>[]
        };
        return _map.Mode is 3 or 4 or 6 && S.Fog && Player!=null?[..key,("情报不足","737d79")]:key;
    }
    private int LegendSpacing=>WideDesk?34:44;

    // The map and the hit layer use exactly the same reservation. Long keys
    // also clear the leftmost portrait of a full seven-officer command strip.
    private Rect2 LegendFrame((string name,string color)[] key)
    {
        float width=12+key.Sum(k=>Measure(_zh,14,k.name)+LegendSpacing);
        if(_panel=="" && width<=456)return Rect(13,846,width,34);
        if(ArmyTools)return Rect(OrdersLeft+OrdersWidth-width,661,width,34);
        return Rect(1266-width,_panel==""?764:696,width,34);
    }
    private void MapLegend()
    {
        var key=LegendKey();
        var frame=LegendFrame(key);
        float x=frame.Position.X+6,top=frame.Position.Y;
        Bevel(frame.Position.X,top,frame.Size.X,frame.Size.Y,Op(Ink,.91f),Steel);
        HitArea(frame,"图例");
        foreach(var entry in key)
        {
            Box(x+10,top+10,14,14,new Color(entry.color));
            Frame(x+10,top+10,14,14,Muted);
            LabelAt(x+(WideDesk?27:32),top+6,entry.name,14,Paper);
            x+=Measure(_zh,14,entry.name)+LegendSpacing;
        }
    }
}
