using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private const int Left=33,Pane=410,End=Left+Pane;
    private static readonly Dictionary<string,(string title,string icon)> Titles=new()
    {
        ["command"]=("将领与编组","army"),
        ["nation"]=("国家与内阁","policy"),["industry"]=("工业与贸易","factory"),["build"]=("工程建设","build"),
        ["research"]=("技术研究","science"),["military"]=("陆军司令部","army"),["diplomacy"]=("外交事务","world"),
        ["fleet"]=("海空指挥部","navy"),["wire"]=("前线电讯","news"),["army"]=("野战指挥","army"),["area"]=("地块详情","target"),["waters"]=("海区情报","navy")
    };
    partial void SidePanel()
    {
        if(_panel is "battle" or "forecast"){BattlePanel();return;}
        if(_panel=="army"){OrdersPanel();return;}
        if(!Titles.TryGetValue(_panel,out var title))return;
        Plate(14,106,448,779);
        HitArea(Rect(14,106,448,779),"");
        Bevel(20,112,435,54,Gun,Black);
        int stamp=Array.FindIndex(Offices,i=>i.panel==_panel);
        int image=stamp>=0?Offices[stamp].image:_panel=="area"?19:_panel=="waters"?6:5;
        Badge(image,49,139,33);
        LabelAt(75,121,title.title,22,Paper,248,_bold);
        if(_panel!="area")
        {
            string flag=_panel=="diplomacy"?Selected.Tag:Side.Tag;
            Flag(flag,339,124,52,31);
        }
        Button(406,122,36,34,"",()=>Panel(""),"关闭面板   Esc",glyph:"close");
        switch(_panel)
        {
            case "command":OfficerPanel();break;
            case "nation":CabinetPane();break;
            case "industry":IndustryPane();break;
            case "build":BuildPane();break;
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
            Button(Left+n*width,179,width-5,38,names[n],()=>{_tab=i;_page=_offset=0;_category="";},active:n==_tab,size:16);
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
        float top=focus?234:185;
        Section(Left,top,Pane,focus?"当前任务":"研究席位",focus?"10 PP":$"{c.Studies.Count} / {c.ResearchSlots}");
        if(focus)
        {
            if(c.Focus!="")
            {
                var current=lib[c.Focus];
                LabelAt(Left,top+38,current.Name,18,Paper,230,_bold);
                Meter(Left,top+72,295,6,c.FocusProgress/current.Days,Green);
                Button(End-108,top+39,108,35,"取消",()=>RunFor("focus cancel"),"已投入的时间和政治点不返还",size:15);
            }
            else Small(Left,top+43,"选择任务后，将消耗政治点并持续投入行政资源。",Muted,Pane);
        }
        else
        {
            for(int k=0;k<c.ResearchSlots;k++)
            {
                int index=k;float y=top+37+42*k;
                if(index>=c.Studies.Count)
                {
                    Bevel(Left,y,Pane,35,Ink,Steel);
                    LabelAt(Left+12,y+6,"空闲席位  "+(index+1),15,Brass);
                    continue;
                }
                var study=c.Studies[index];var t=lib[study.Id];
                LabelAt(Left+2,y,t.Name,16,Paper,215,_bold);
                Right(End-61,y,$"余 {Math.Ceiling((t.Days-study.Progress)/Simulation.ResearchSpeed(c))} 天",15,Muted,_zh,165);
                Meter(Left,y+26,353,6,study.Progress/t.Days,Green);
                Button(End-39,y,39,31,"",()=>RunFor("cancel research "+t.Id),"取消研究，已投入的时间不返还",glyph:"close");
            }
        }
        float ytop=focus?top+100:top+46+c.ResearchSlots*42;
        string[] options=focus?["可选","全部","已完成"]:["可研究","全部","已掌握"];
        string choice=options[Math.Clamp(_offset,0,2)];
        Selector(ytop,options,s=>{_offset=Array.IndexOf(options,s);_page=0;},choice,3);
        ytop+=47;
        var content=lib.Values.Where(t=>_offset==0?Game.AvailableProgram(c,t,focus) && c.Focus!=t.Id && !c.Studies.Any(s=>s.Id==t.Id):_offset==1 || c.Has(t.Id))
            .OrderBy(t=>t.Group).ThenBy(t=>t.Days).ToArray();
        int count=Math.Clamp((int)((818-ytop)/91),3,6);
        int first=LimitPage(content.Length,count);
        for(int k=0;k<count && first+k<content.Length;k++)
        {
            var t=content[first+k];float y=ytop+k*91;
            bool complete=c.Has(t.Id),available=Game.AvailableProgram(c,t,focus),inQueue=c.Focus==t.Id || c.Studies.Any(s=>s.Id==t.Id);
            bool ready=available && !inQueue && (focus?c.Focus=="":c.Studies.Count<c.ResearchSlots);
            string needs=string.Join("、",t.Needs.Where(n=>!c.Has(n)).Select(n=>lib[n].Name));
            string tip=t.Name+"  /  "+t.Days+" 天\n"+t.Effect+(needs==""?"":"\n先决条件  "+needs);
            bool hot=HitArea(Rect(Left,y,Pane,83),t.Name,ready?()=>RunFor((focus?"focus ":"research ")+t.Id):null,tip);
            Bevel(Left,y,Pane,83,hot&&ready?Steel:Gun,hot?Brass:Line);
            LabelAt(Left+12,y+7,t.Name,17,complete?Green:Paper,230,_bold);
            string right=complete?"已完成":inQueue?"进行中":!available?"未解锁":t.Days+" 天";
            Right(End-13,y+9,t.Group+"  ·  "+right,14,ready?Gold:Muted,_zh,160);
            LabelAt(Left+12,y+35,needs!=""?"前置："+needs:t.Effect,15,needs!=""?Dim:White,Pane-24);
            Box(Left+12,y+66,5,6,complete?Green:ready?Gold:Dim);
            LabelAt(Left+24,y+58,ready?(focus?"点击执行":"点击研究"):t.Role,13,ready?Gold:Muted,218);
            if(ready)Icon("next",End-19,y+66,12,Brass);
        }
        if(content.Length==0)CenterText(Left,ytop+37,Pane,"本页暂无项目",17,Muted);
        PageControls(content.Length,count);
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

