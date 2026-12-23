using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private const int Left=33,Pane=410,End=Left+Pane;
    private static readonly Dictionary<string,(string title,string icon)> Titles=new()
    {
        ["pockets"]=("退路与解围","target"),["command"]=("将领与编组","army"),["supply"]=("后勤运输","truck"),
        ["nation"]=("国家与内阁","policy"),["industry"]=("工业与贸易","factory"),["build"]=("工程建设","build"),
        ["research"]=("技术研究","science"),["military"]=("陆军司令部","army"),["diplomacy"]=("外交事务","world"),
        ["fleet"]=("海空指挥部","navy"),["wire"]=("前线电讯","news"),["army"]=("野战指挥","army"),["area"]=("地块详情","target"),["waters"]=("海区情报","navy")
    };
    partial void SidePanel()
    {
        if(_panel is "battle" or "forecast"){BattlePanel();return;}
        if(_panel=="army"){OrdersPanel();return;}
        if(FactoryOpen){ProductionBoard();return;}
        if(ArmyOpen){ArmyBoard();return;}
        if(ForeignOpen){ForeignBoard();return;}
        if(_panel=="build"){WorksBoard();return;}
        if(!Titles.TryGetValue(_panel,out var title))return;
        Plate(14,106,448,779);
        HitArea(Rect(14,106,448,779),"");
        Bevel(20,112,435,54,Gun,Black);
        int stamp=Array.FindIndex(Offices,i=>i.panel==_panel);
        int image=stamp>=0?Offices[stamp].image:_panel=="area"?19:_panel=="waters"?6:_panel=="supply"?17:5;
        Badge(image,49,139,33);
        LabelAt(75,121,PassageOpen?"海军 · 运兵调度":title.title,22,Paper,248,_bold);
        if(_panel!="area")
        {
            string flag=_panel=="diplomacy"?Selected.Tag:Side.Tag;
            Flag(flag,339,124,52,31);
        }
        Button(406,122,36,34,"",()=>Panel(""),"关闭面板   Esc",glyph:"close");
        switch(_panel)
        {
            case "supply":SupplyPane();break;
            case "command":OfficerPanel();break;
            case "nation":CabinetPane();break;
            case "pockets":PocketsPane();break;
            case "industry":IndustryPane();break;
            case "research":ProgramsPane(false);break;
            case "wire":NewsPane();break;
            case "area":RegionPane();break;
            case "military":ArmyPane();break;
            case "diplomacy":DiplomacyPane();break;
            case "fleet":AirNavalPane();break;
            case "waters":OceanPane();break;
        }
    }
    private void Tabs(params string[] names)
    {
        float width=(float)(Pane+5)/names.Length;
        for(int n=0;n<names.Length;n++)
        {
            int i=n;
            Button(Left+n*width,179,width-5,38,names[n],()=>{_tab=i;_page=_offset=0;_category="";if(_order=="rallypoint")_order="";},active:n==_tab,size:16);
        }
    }
    private void KeyValue(float y,string label,string text,Color? color=null,float valueWidth=225)
    {
        LabelAt(Left+3,y,label,16,Muted,Pane-valueWidth-6);
        Right(End-4,y-1,text,17,color??White,_bold,valueWidth);
    }
    private void Picture(int photo,Rect2 rect,Color? tint=null)
    {
        float width=rect.Size.X/rect.Size.Y;
        float h=width>=2?502/width:246;
        float w=h*width;
        var uv=Rect((photo%3)*512+256-w/2,(photo%12/3)*256+128-h/2,w,h);
        _pen.DrawTextureRectRegion(Sheet(photo),rect,uv,tint??new Color("cebfa6"));
        _pen.DrawRect(rect,Black,false,1);
    }
    private int LimitPage(int count,int perPage)
    {
        _page=Math.Clamp(_page,0,Math.Max(0,(count-1)/perPage));
        return _page*perPage;
    }
    private void PageControls(int count,int perPage)=>Pager(Left,829,Pane,_page,count,perPage,v=>_page=v);
    private void Selector(float y,string[] entries,Action<string> choose,string selected,int rowLength=4,float h=32)
    {
        int count=Math.Min(entries.Length,rowLength);
        float w=(Pane+4)/(float)count;
        for(int i=0;i<entries.Length;i++)
        {
            string entry=entries[i];
            Button(Left+(i%count)*w,y+(i/count)*(h+5),w-4,h,entry,()=>choose(entry),active:selected==entry,size:15);
        }
    }
    private void CabinetPane()
    {
        var c=Side;
        Tabs("概况","国家任务","法令","内阁","战时");
        if(_tab==4){EvacuationPane();return;}
        if(_tab==1){ProgramsPane(true);return;}
        if(_tab==2){LawPanel();return;}
        if(_tab==3)
        {
            Section(Left,244,Pane,"待议事项","CABINET");
            var choices=S.Choices.Where(q=>q.Tag==c.Tag).ToArray();
            if(choices.Length==0)Small(Left,293,"暂无待处理议题。新议题出现时会暂停时间。",Muted,Pane);
            for(int i=0;i<Math.Min(3,choices.Length);i++)
            {
                var q=choices[i];
                Button(Left,283+i*55,Pane,46,Simulation.ChoiceDetails(q).Title+"  ·  "+Format(q.Expire),()=>{_issue=q.Id;Modal("decision");},active:true);
            }
            Section(Left,477,Pane,"自动决策","AI");
            Para(Left,519,Pane,c.Auto?"该国内阁管理生产、科研、征召、建设和外交。":"你在指挥该国。可以单独委托前线作战，或开启内阁 AI 代为治理。",16,White,3);
            Button(Left,606,Pane,42,c.Auto?"停用本国内阁 AI":"委托内阁 AI",()=>Send("ai "+c.Tag),active:c.Auto);
            Button(Left,663,Pane,42,Player==null?"接管 "+c.Name:"进入观察模式",()=>Send(Player==null?"tag "+c.Tag:"observe"),glyph:"eye");
            Section(Left,733,Pane,"当前评估");
            Para(Left,774,Pane,c.PlanReason!=""?c.PlanReason:"尚未进入下一轮内阁会议。",16,Muted,3);
            return;
        }
        Picture(0,Rect(Left,236,Pane,120));
        Box(Left,236,Pane,120,Op(Black,.37f));
        Flag(c.Tag,Left+18,260,98,60);
        LabelAt(Left+138,250,c.Name,26,Paper,251,_bold,outline:3);
        LabelAt(Left+138,295,c.Government+"  /  "+(c.Bloc==""?"未结盟":c.Bloc),17,Paper,257,_zh,outline:3);
        KeyValue(374,"政府所在地",Map[c.GovernmentAt].Name);
        KeyValue(408,"人口",K(c.Population));
        KeyValue(442,"国土控制",Game.Lands(c.Tag).Count+" 个地区");
        KeyValue(476,"现行学说",c.Doctrine);
        KeyValue(510,"稳定度 / 战争支持",$"{c.Stability:0}%   /   {c.Support:0}%",Green);
        KeyValue(544,"战时疲劳",$"{c.Fatigue:0.0}%");
        Section(Left,589,Pane,"国家任务",$"{c.Policies.Count:00} / {Simulation.Focuses.Count:00}");
        if(c.Focus!="")
        {
            var f=Simulation.Focuses[c.Focus];
            LabelAt(Left,633,f.Name,19,White,272,_bold);
            Right(End,634,$"余 {Math.Ceiling(f.Days-c.FocusProgress)} 天",16,Green);
            Meter(Left,670,Pane,8,c.FocusProgress/f.Days,Green);
            Para(Left,697,Pane,f.Effect,16,Paper,2);
        }
        else Para(Left,634,Pane,"暂未执行国家任务。选择一项长期目标，在内政、生产、军备与外交之间作出取舍。",17,Muted,3);
        Button(Left,760,Pane,49,c.Focus!=""?"查看国家任务":"制定国家任务",()=>{_tab=1;_page=0;},active:true,glyph:"policy");
        Button(Left,820,Pane,41,"查看世界排名与战争",()=>Modal("world"),glyph:"globe");
    }
    private void LawPanel()
    {
        var c=Side;
        void Law(int y,bool draft)
        {
            var labels=draft?Simulation.DraftNames:Simulation.EconomyNames;
            int current=draft?c.Conscription:c.Economy;
            Section(Left,y,Pane,draft?"兵役制度":"经济动员",draft?"SERVICE":"ECONOMY");
            for(int i=0;i<labels.Length;i++)
            {
                int level=i;int top=y+38+i*39;
                bool legal=level==current;
                float cost=35+Math.Abs(level-current)*15;
                LabelAt(Left+4,top+4,labels[i],16,legal?Gold:White,150,legal?_bold:_zh);
                var text=draft?$"{Simulation.DraftRates[i]*100:0.#}% 人口":$"军工 ×{.61+i*.17:0.00}";
                LabelAt(Left+158,top+6,text,14,Muted,137);
                Button(End-103,top,103,32,legal?"现行":cost+" 点",legal?null:()=>RunFor($"law {(draft?"draft":"economy")} {level}"),"调整幅度越大，政治点消耗越高",legal,size:15);
            }
        }
        Law(239,true);Law(530,false);
        Para(Left,789,Pane,"深度动员会降低稳定度并挤占民用劳力。战时经济需要至少 65% 战争支持或已参战。",15,Muted,3,6);
    }

    private void ProgramsPane(bool focus)
    {
        var c=Side;
        var lib=focus?Simulation.Focuses:Simulation.Techs;
        var goals=Simulation.Targets(c,focus);
        int top=focus?232:180;
        Button(Left,top,246,46,focus?"打开国家任务树":"打开科技树",()=>OpenTree(focus),
            "查看各分支的解锁条件并规划长期目标",true,focus?"flag":"science",18);
        Button(Left+253,top,157,46,"排期   "+goals.Count,()=>OpenTree(focus,schedule:true),"按时间查看执行顺序",glyph:"policy",size:16);
        top+=64;
        Section(Left,top,Pane,focus?"当前任务":"研究席位",focus?$"{c.Power:0} 政治点":$"{c.Studies.Count} / {c.ResearchSlots}");
        top+=38;
        int count=focus?1:c.ResearchSlots;
        for(int n=0;n<count;n++)
        {
            int y=top+n*52;
            string id=focus?c.Focus:c.Studies.ElementAtOrDefault(n)?.Id??"";
            if(id=="")
            {
                Button(Left,y,Pane,45,focus?"选择国家任务   ·   10 政治点":"空闲席位   "+(n+1),()=>OpenTree(focus),
                    "进入分支图，或直接点击下方可用项目",glyph:"plus",size:16);
                continue;
            }
            var p=lib[id];
            bool hot=HitArea(Rect(Left,y,Pane-44,46),"查看 "+p.Name,()=>OpenTree(focus,p.Id),p.Effect);
            Bevel(Left,y,Pane-45,45,hot?Steel:Gun,Line);
            ProjectArt(p.Id,Rect(Left+4,y+3,39,39));
            LabelAt(Left+50,y+3,p.Name,16,White,200,_bold);
            Right(End-56,y+4,$"余 {Simulation.Remaining(c,focus,p)} 天",15,Gold,_zh,119);
            Meter(Left+50,y+31,302,6,Simulation.Completion(c,focus,p),PlanGreen);
            Button(End-39,y,39,45,"",Player!=null?()=>RunFor(focus?"focus cancel":"cancel research "+p.Id):null,
                "取消项目会清除当前进度和依赖它的目标，已付政治点不退还",glyph:"close");
        }
        top+=count*52+9;
        string[] options=focus?["可选","全部","已完成"]:["可研究","全部","已掌握"];
        Selector(top,options,s=>{_offset=Array.IndexOf(options,s);_page=0;},options[Math.Clamp(_offset,0,2)],3,34);
        var content=lib.Values.Where(t=>_offset==0?Game.AvailableProgram(c,t,focus) && !Simulation.Working(c,focus,t.Id):
            _offset==1 || c.Has(t.Id)).OrderBy(t=>t.Group).ThenBy(t=>t.Days).ToArray();
        top+=47;
        int pageSize=Math.Max(1,(819-top)/83);
        int first=LimitPage(content.Length,pageSize);
        for(int k=0;k<pageSize && first+k<content.Length;k++)
        {
            var p=content[first+k];
            int y=top+k*83;
            bool active=Simulation.Working(c,focus,p.Id),done=c.Has(p.Id);
            bool ready=Player!=null && Game.AvailableProgram(c,p,focus) && !active &&
                (focus?c.Focus=="" && c.Power>=10:c.Studies.Count<c.ResearchSlots);
            string state=ready?(focus?"执行":"研究"):StateOf(c,p,focus);
            string tip=p.Name+"  /  "+p.Days+" 天\n"+p.Effect+"\n"+(ready?"左键直接开始，右键查看路线":"点击查看路线");
            bool hover=HitArea(Rect(Left,y,Pane,76),p.Name,ready?()=>RunFor((focus?"focus ":"research ")+p.Id):
                ()=>OpenTree(focus,p.Id),tip,()=>OpenTree(focus,p.Id));
            Bevel(Left,y,Pane,76,hover?Steel:Gun,hover?Brass:Line);
            ProjectArt(p.Id,Rect(Left+6,y+7,62,62),!done && !active && !Game.AvailableProgram(c,p,focus));
            LabelAt(Left+79,y+7,p.Name,17,done?Green:Paper,211,_bold);
            Right(End-11,y+8,ready?$"{p.Days} 天   {state}":state,15,ready?Gold:Muted,_zh,125);
            LabelAt(Left+79,y+40,p.Effect,15,White,Pane-88);
        }
        if(content.Length==0)CenterText(Left,top+40,Pane,"本页暂无项目",17,Muted);
        PageControls(content.Length,pageSize);
    }

    private void NewsPane()
    {
        Tabs("全部","本国","要闻","社会","收藏");
        var list=Game.Archive(_archiveQuery,_tab,Side.Tag).ToArray();
        int first=LimitPage(list.Length,6);
        bool filtered=_archiveQuery!="";
        Button(Left,234,filtered?293:347,42,filtered?_archiveQuery:"检索新闻",()=>Modal("archive"),"Ctrl + F    搜索标题、正文、地区、政权与日期",glyph:"search",size:16);
        if(filtered)Button(Left+298,234,49,42,"",()=>{_archiveQuery="";_page=0;},"清除搜索",glyph:"close");
        Right(End-4,244,list.Length.ToString(),15,Brass,_mono,58);
        for(int k=0;k<6 && first+k<list.Length;k++)
        {
            var item=list[first+k];int y=293+k*82;
            bool over=HitArea(Rect(Left,y,Pane,76),item.Title,()=>OpenArticle(item.Id,true),item.Title+"\n右键定位",()=>{if(item.At>0)CenterOn(item.At);});
            Bevel(Left,y,Pane,76,over?Gun:Ink,over?Brass:Steel);
            Picture(item.Photo,Rect(Left+9,y+10,105,56));
            if(S.Clippings.Contains(item.Id))Star(Left+218,y+18,7,Gold);
            LabelAt(Left+125,y+8,item.Category,14,item.Severity>=3?Red:Brass,118);
            Right(End-10,y+9,Format(item.Day),13,Muted,_mono,124);
            Para(Left+125,y+30,Pane-132,item.Title,15,Paper,2,5,_bold);
        }
        if(list.Length==0)CenterText(Left,359,Pane,"本栏暂无电讯",17,Muted);
        PageControls(list.Length,6);
    }
}

