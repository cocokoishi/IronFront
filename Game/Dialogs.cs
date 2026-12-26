using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private readonly ConfigFile _prefs=new();
    private const string PrefFile="user://ironfront.cfg";
    partial void LoadPrefs()
    {
        _prefs.Load(PrefFile);
        _classicKeys=Has("smoke") || Opt("keys") switch
        {
            "classic"=>true,"legacy"=>false,_=>_prefs.GetValue("input","classic",true).AsBool()
        };
        _englishMap=Opt("labels") switch {"zh"=>false,"en"=>true,_=>_prefs.GetValue("map","english",false).AsBool()};
        _showNames=_prefs.GetValue("map","names",true).AsBool();
        _showTroops=_prefs.GetValue("map","pieces",true).AsBool();
        _stopAttack=_prefs.GetValue("clock","on_contact",false).AsBool();
        _stopMajor=_prefs.GetValue("clock","bulletins",true).AsBool();
        _autoSave=_prefs.GetValue("clock","auto_save",true).AsBool();
        _quality=Has("quality")?_quality:Math.Clamp(_prefs.GetValue("map","quality",1).AsInt32(),0,2);
        _music=_prefs.GetValue("audio","music",true).AsBool();
        _sfx=_prefs.GetValue("audio","effects",true).AsBool();
    }
    private void SettingsChanged()
    {
        _prefs.SetValue("input","classic",_classicKeys);
        _prefs.SetValue("map","names",_showNames);
        _prefs.SetValue("map","english",_englishMap);
        _prefs.SetValue("map","pieces",_showTroops);
        _prefs.SetValue("map","quality",_quality);
        _prefs.SetValue("clock","on_contact",_stopAttack);
        _prefs.SetValue("clock","bulletins",_stopMajor);
        _prefs.SetValue("clock","auto_save",_autoSave);
        _prefs.SetValue("audio","music",_music);
        _prefs.SetValue("audio","effects",_sfx);
        if(!Has("no-save"))_prefs.Save(PrefFile);
        if(_map!=null)
        {
            _map.SetQuality(_quality);_models.Enabled=_showTroops;_map.Invalidate();
        }
        SoundStart();
        RequestRedraw();
    }
    private void Window(float x,float y,float w,float h,string title,string caption="",bool dismiss=true)
    {
        Plate(x,y,w,h);
        Bevel(x+6,y+6,w-12,60,Gun,Op(Steel,.9f));
        Box(x+7,y+64,w-14,1,Brass);
        LabelAt(x+25,y+17,title,24,Paper,w-90,_bold);
        if(caption!="")Right(x+w-76,y+27,caption,14,Brass,_mono,w*.46f);
        if(dismiss)Button(x+w-53,y+18,34,33,"",Back,"返回   Esc",glyph:"close");
        HitArea(Rect(x,y+66,3,h-66),"");
    }
    private void SubWindow(string modal)
    {
        string before=_modal;
        Modal(modal);_returnTo=before;
    }
    partial void DrawModal()
    {
        switch(_modal)
        {
            case "designer":DivisionEditor();break;
            case "programs":ProgramChart();break;
            case "school":School();break;
            case "openings":ChooseOpening();break;
            case "score":LessonResult();break;
            case "article":PaperView();break;
            case "district":DistrictView();break;
            case "decision":DecisionView();break;
            case "console":ConsoleView();break;
            case "countries":CountryDirectory();break;
            case "search":SearchView();break;
            case "archive":SearchPapers();break;
            case "help":Guide();break;
            case "options":Preferences();break;
            case "load":case "save":Saves();break;
            case "pause":PauseView();break;
            case "end":SummaryView();break;
            case "world":WorldView();break;
            case "war":WarReport();break;
            case "exit":
                Window(554,290,492,273,"离开 IronFront","EXIT");
                Para(588,389,418,_resume?"要退出游戏吗？尚未保存的进度将会丢失。":"要退出游戏吗？",18,Paper,2);
                Button(585,478,195,49,"继续游戏",Back,active:true);
                Button(812,478,201,49,"退出",()=>Shutdown());
                break;
            case "title":
                Window(548,287,504,292,"返回主菜单","COMMAND");
                Para(580,386,430,"当前战局仍保留在内存中。选择新战局或读档将替换当前进度。",18,Paper,3);
                Button(580,487,208,51,"保存并返回",()=>{SaveSlot("quick");if(_modal=="")Title();},active:true);
                Button(806,487,210,51,"直接返回",Title);
                break;
        }
    }
    private void Title(){Close();_screen=Screen.Title;_paused=true;_slot=_desk.Saves().FirstOrDefault()??"";}
    private void PauseView()
    {
        Window(564,120,472,655,"系统菜单","IRONFRONT");
        const float x=603,w=394;
        CenterText(x,208,w,DateCn(S.Day)+"     ·     "+Name(S.Player),18,Gold,_bold);
        Button(x,253,w,50,"返回战局",Close,"Esc",true,"play",19);
        Button(x,314,w,46,"保存战局",()=>SubWindow("save"),"快速保存   "+Binding("Ctrl + F5","F5"),glyph:"news");
        Button(x,369,w,46,"读取存档",()=>SubWindow("load"),"快速读档   "+Binding("Ctrl + L","F9"),glyph:"news");
        Button(x,424,w,46,"世界局势",()=>SubWindow("world"),glyph:"globe");
        Button(x,479,w,46,"设置",()=>SubWindow("options"),glyph:"gear");
        Button(x,534,w,46,"玩法与快捷键",()=>SubWindow("help"),glyph:"search");
        Rule(x,602,w);
        Button(x,625,w,46,"返回主菜单",()=>SubWindow("title"));
        Button(x,681,w,46,"退出游戏",()=>SubWindow("exit"));
    }
    private void Preferences()
    {
        Window(477,52,646,796,"设置","PREFERENCES");
        void Toggle(int y,string text,bool enabled,Action change,string hint)
        {
            LabelAt(515,y+5,text,18,White,365,_bold);
            Small(515,y+35,hint,Muted,425);
            Button(960,y+8,118,39,enabled?"开启":"关闭",()=>{change();SettingsChanged();},hint,enabled);
            Rule(515,y+70,561);
        }
        Section(515,152,561,"三维地形画质","LOD");
        string[] choices=["性能优先","均衡","精细"];
        for(int i=0;i<3;i++)
        {
            int index=i;
            Button(515+190*i,192,178,40,choices[i],()=>{_quality=index;SettingsChanged();},active:i==_quality);
        }
        Toggle(242,"城市与政权名称",_showNames,()=>_showNames=!_showNames,Binding("Alt + L 切换语言，Ctrl + F9 纯地图。","按 L 切换国名语言，F10 切换纯地图。"));
        Button(787,249,154,40,_englishMap?"英文国名":"中文国名",()=>{_englishMap=!_englishMap;SettingsChanged();},"切换中文或英文国名   "+Binding("Alt + L","L"),size:16);
        Toggle(320,"立体模型与部队标记",_showTroops,()=>_showTroops=!_showTroops,"关闭后仍能从陆军列表下达指令。");
        Toggle(398,"重大新闻自动展开",_stopMajor,()=>_stopMajor=!_stopMajor,"观察员模式始终连续推演。");
        Toggle(476,"主动接敌时暂停",_stopAttack,()=>_stopAttack=!_stopAttack,"手动进攻或登陆在接敌时暂停，战役计划照常执行。");
        Toggle(554,"自动保存",_autoSave,()=>_autoSave=!_autoSave,"每 90 天轮替写入 autosave 存档。");
        Toggle(632,"经典键位",_classicKeys,()=>_classicKeys=!_classicKeys,
            Binding("Q 至 I 直达各部，Z 前线，X 进攻线。关闭使用旧键位。","F2 至 F8 切换部门，WASD 平移，X 防线，P 进攻。"));
        Button(515,719,270,44,_music?"配乐   开":"配乐   关",()=>{_music=!_music;SettingsChanged();},"原创配乐《站台夜班》",_music);
        Button(804,719,274,44,_sfx?"音效   开":"音效   关",()=>{_sfx=!_sfx;SettingsChanged();},"按钮声、时钟与来电提示",_sfx);
        Small(515,792,"当前渲染器   "+RenderingServer.GetVideoAdapterName(),Muted,556);
    }
    private void Saves()
    {
        bool write=_modal=="save";
        Window(425,99,750,704,write?"保存战局":"读取战局",write?"SAVE":"LOAD");
        var available=_desk.Saves();
        var slots=write?new[]{"quick","slot_1","slot_2","slot_3","slot_4","slot_5","slot_6","slot_7"}:available;
        _modalPage=Math.Clamp(_modalPage,0,Math.Max(0,(slots.Length-1)/6));
        if(slots.Length==0)
        {
            CenterText(464,360,676,"尚无存档",24,Gold,_bold);
            CenterText(464,407,676,"进入战局后可按 "+Binding("Ctrl + F5","F5")+" 快速保存。",18,Muted);
        }
        foreach(var (slot,i) in slots.Skip(_modalPage*6).Take(6).Select((s,j)=>(s,j)))
        {
            int y=201+i*77;
            bool exists=available.Contains(slot);
            Bevel(455,y,690,67,Ink,Steel);
            LabelAt(474,y+7,slot,20,Paper,384,_mono);
            Small(474,y+35,exists?File.GetLastWriteTime(_desk.PathFor(slot)).ToString("yyyy-MM-dd   HH:mm:ss"):"空白存档位");
            Button(970,y+11,155,43,write?(exists?"覆盖存档":"保存"):"读取",()=>{if(write)SaveSlot(slot);else LoadSlot(slot);},active:!write || !exists);
        }
        Pager(459,688,679,_modalPage,slots.Length,6,v=>_modalPage=v);
        LabelAt(460,750,_desk.DirectoryPath,14,Muted,685,_mono);
    }
    private void SearchPapers()
    {
        Window(488,157,624,563,"检索新闻","ARCHIVE");
        Small(522,232,"多个关键词同时匹配    ·    Enter 筛选当前版面",Muted,570);
        var matches=Game.Archive(_input.Text,_tab,Side.Tag).Take(6).ToArray();
        if(matches.Length==0)CenterText(522,453,558,"没有找到符合条件的报道",17,Muted);
        for(int i=0;i<matches.Length;i++)
        {
            var story=matches[i];int y=325+i*51;
            bool hover=HitArea(Rect(518,y,564,46),story.Title,()=>
            {
                _archiveQuery=_input.Text.Trim();_page=0;
                OpenArticle(story.Id,true);
            },story.Text);
            Bevel(518,y,564,46,hover?Steel:Ink,hover?Gold:Line);
            LabelAt(533,y+11,story.Timestamp[5..],14,Brass,110,_mono);
            LabelAt(646,y+9,story.Title,16,Paper,421);
        }
        Button(518,652,192,41,"清除",()=>{_input.Text="";_input.GrabFocus();},size:16);
        Button(720,652,362,41,"筛选本栏",()=>Submitted(_input.Text),active:true,glyph:"search");
    }

    private void SearchView()
    {
        Window(488,157,624,563,"地图检索","FIND");
        var txt=_input.Text.Trim();
        var places=(txt==""?KeyPowers.Select(t=>Map[Capitals[t]]):Map.Skip(1).Where(p=>p.Name.Contains(txt)||
            p.Tag==txt.ToUpperInvariant()||p.Id.ToString()==txt.TrimStart('#')||Name(p.Tag).Contains(txt))).Take(7).ToArray();
        for(int i=0;i<places.Length;i++)
        {
            var p=places[i];int y=328+i*50;
            bool hover=HitArea(Rect(518,y,564,45),p.Name,()=>{Close();CenterOn(p.Id);Select(p.Id);});
            Bevel(518,y,564,45,hover?Steel:Ink,hover?Brass:Steel);
            Flag(Game.R(p.Id).Control,531,y+10,40,25);
            LabelAt(586,y+8,p.Name,18,White,188,_bold);
            LabelAt(787,y+10,Name(Game.R(p.Id).Control)+"  /  "+p.Terrain,15,Muted,174);
            Right(1064,y+12,"#"+p.Id,15,Brass,_mono,94);
        }
        if(places.Length==0)CenterText(522,404,558,"没有符合条件的地区",18,Muted);
    }
    private Incident? CurrentQuestion()=>S.Choices.Find(q=>q.Id==_issue && q.Tag==S.Player)
        ??S.Choices.FirstOrDefault(q=>q.Tag==S.Player);
    private void AnswerQuestion(string key)
    {
        if(CurrentQuestion() is not {} item)return;
        if(!Send($"decide {item.Id} {key}").Ok)return;
        Close();
        if(S.Choices.FirstOrDefault(q=>q.Tag==S.Player) is {} next){_issue=next.Id;Modal("decision");}
    }

    private void DecisionView()
    {
        var item=CurrentQuestion();
        if(item==null){Close();return;}
        var review=Game.Examine(item);var p=review.Decision;
        Window(407,133,786,634,"内阁待议","CABINET    /    "+Game.Timestamp);
        const float x=445,w=710;
        Flag(item.Tag,x,223,78,49);
        bool locate=item.At>0 && item.At<Map.Length;
        LabelAt(x+96,216,p.Title,25,Paper,w-(locate?247:100),_bold);
        if(locate)
            Button(x+w-137,224,137,41,"查看地图",()=>
            {
                Close();Panel("");_area=item.At;_paused=true;CenterOn(item.At);
            },"定位 "+AtName(item.At)+"，保留议题并暂停时间",glyph:"target",size:16);
        string expiry=review.Expiry==""?"到期撤回":"到期执行 "+review.Expiry.ToUpperInvariant();
        Small(x+97,257,"截止 "+Format(item.Expire,item.ExpireHour)+(item.Other!=""?"    涉及 "+Name(item.Other):"")+"    ·    "+expiry,Gold,w-99);
        Rule(x,300,w);
        Para(x+1,318,w-1,p.Body,19,White,4,7);
        void Item(bool first,float y)
        {
            string key=first?"a":"b";
            string label=first?p.First:p.Second;
            string blocked=review.Block(first);
            bool live=blocked=="",suggested=review.Recommended==key && live;
            string detail=first?review.FirstDetail:review.SecondDetail;
            if(detail==label)detail="";
            if(!live)detail=blocked+(detail!=""?"  ·  "+detail:"");
            bool hot=HitArea(Rect(x,y,w,96),label,live?()=>AnswerQuestion(key):null,
                label+"\n"+(suggested?review.Reason+"\n":"")+detail);
            SwitchFace(x,y,w,96,live,suggested,hot,null);
            Bevel(x+16,y+23,48,48,live?Gun:Ink,live?Brass:Steel);
            CenterText(x+16,y+29,48,key.ToUpperInvariant(),24,live?Gold:Dim,_mono);
            LabelAt(x+83,y+(detail==""?31:12),label,19,live?Paper:Muted,w-162,_bold);
            if(detail!="")Para(x+83,y+45,w-100,detail,16,live?White:Red,2,3);
            if(suggested)Right(x+w-17,y+15,"建议",16,Gold,_bold,58);
        }
        Item(true,434);Item(false,542);
        Icon("policy",x+14,676,24,Brass);
        LabelAt(x+34,661,"内阁意见  ·  "+review.Reason,17,Bone,w-40,_bold);
        CenterText(x,714,w,"A / B 选择方案    ·    Esc 留待稍后，可从顶栏「内阁待议」返回",15,Muted);
    }

    private void PaperView()
    {
        var news=Game.Article(_article)??S.News.Last();
        const float x=441,y=35,w=718,h=830;
        Color page=new("dacdad"),print=new("322d26"),red=new("853e31");
        Box(x+8,y+10,w,h,Op(Black,.68f));
        Box(x,y,w,h,page);Frame(x,y,w,h,new Color("b4a171"),2);
        _pen.DrawTextureRect(_grain,Rect(x,y,w,h),true,Op(White,.12f));
        Box(x+26,y+22,w-52,2,print);
        bool internalNote=S.Journal.Contains(news);
        LabelAt(x+38,y+32,internalNote?"军  政  日  志":"前  线  电  讯",36,print,360,_bold);
        Right(x+w-38,y+35,internalNote?"STAFF JOURNAL":"THE FRONT DISPATCH",19,print,_serif,321);
        Right(x+w-38,y+64,"No. "+news.Id.ToString("D4")+"     /     "+news.Timestamp,14,print,_mono,344);
        Box(x+26,y+94,w-52,3,print);Box(x+26,y+100,w-52,1,print);
        Box(x+33,y+117,77,28,red);
        CenterText(x+33,y+119,77,news.Category,15,Paper,_bold);
        LabelAt(x+126,y+118,news.Zone>=0?Game.MaritimeName(news.Zone)+" 电":
            news.At>0?(internalNote?Map[news.At].Name:Simulation.DispatchPlace(news.At))+" 电":"国际部",16,print,250);
        Right(x+w-35,y+119,"推演新闻    /    第 "+(news.Day+1)+" 天",15,print,_zh,274);
        int fs=Math.Min(31,(int)(636/Math.Max(1,news.Title.Length)));
        CenterText(x+26,y+153,w-52,news.Title,fs,print,_bold);
        Box(x+31,y+213,w-62,305,print);
        var frame=Rect((news.Photo%3)*512+3,(news.Photo%12/3)*256+3,506,250);
        _pen.DrawTextureRectRegion(Sheet(news.Photo),Rect(x+34,y+216,w-68,299),frame,new Color("fff0d4"));
        LabelAt(x+33,y+525,"本报插图    /    模拟战时新闻，非历史档案",13,new Color("746550"),480);
        bool proof=news.Evidence.Length>0;
        int size=news.Text.Length>190?16:news.Text.Length>152?17:19;
        int pitch=size==19?25:size+4;
        Para(x+40,y+552,w-80,news.Text,size,print,(proof?140:178)/pitch,pitch-size);
        if(proof)
        {
            Box(x+35,y+694,w-70,31,new Color("c8b995"));
            var active=news.Conflict>0?S.Wars.Find(war=>war.Id==news.Conflict && war.Active):null;
            LabelAt(x+48,y+698,news.Evidence,15,print,active==null?w-100:w-204,_bold);
            if(active!=null)
            {
                bool hot=HitArea(Rect(x+w-145,y+692,110,35),"查看战区",()=>
                {
                    OpenWarBriefing(active);_returnTo="article";
                },news.Evidence+"\n查看当前战况，按 Esc 返回本期电讯");
                Right(x+w-45,y+698,"查看战区  ›",15,hot?print:red,_bold,98);
            }
        }
        Box(x+30,y+735,w-60,1,print);
        int index=Array.IndexOf(_editions,news.Id);
        if(index>=0)Right(x+w-35,y+525,(_bulletinSet?"本期要闻  ":"")+$"{index+1}  /  {_editions.Length}",14,print,_bulletinSet?_zh:_mono,155);
        Button(x+32,y+755,61,44,"",index>0?()=>TurnEdition(-1):null,"上一期    ←",glyph:"prev");
        Button(x+101,y+755,61,44,"",index+1<_editions.Length?()=>TurnEdition(1):null,"下一期    →",glyph:"next");
        if(news.Battle>0 && KnownContact(news.Battle)!=null)
            Button(x+178,y+755,170,44,"查阅战报",()=>{Close();BattleView(news.Battle);},glyph:"target");
        else if(news.Zone>=0)
            Button(x+178,y+755,170,44,"查看海区",()=>{
                Close();_order="";SetMode(WarTable.NavalMode);InspectSea(Oceans.Waters[news.Zone],true);_tab=2;
            },glyph:"navy");
        else Button(x+178,y+755,170,44,"定位事发地",news.At>0?()=>{Close();Panel("");CenterOn(news.At);Select(news.At);}:null,glyph:"target");
        bool pinned=S.Clippings.Contains(news.Id);
        Button(x+360,y+755,140,44,pinned?"取消收藏":"收藏",
            ()=>Send((pinned?"unclip ":"clip ")+news.Id,false),"收藏的电讯会跟随存档保留",active:pinned,size:16);
        bool more=_bulletinSet && index+1<_editions.Length;
        Button(x+513,y+755,171,44,more?"下一则要闻":"已阅",ReadBulletin,more?"空格继续阅读   Esc 返回地图":"空格 / Esc",true,more?"next":"check",18);
    }
}

