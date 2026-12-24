using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private bool ForeignOpen=>_screen==Screen.Campaign && _panel=="diplomacy" && (_tab<3 || _tab==5) && !_atlasOnly;
    private int _countrySet;
    private bool _studyPath;
    private CampaignWindow? _staging;
    private ForceEstimate? _intelligence;
    private (GameState State,int Day,int Revision,string Actor,string Target) _fileKey;

    private void ForeignBook()
    {
        var key=(S,S.Day,S.Revision,Side.Tag,Selected.Tag);
        if(key!=_fileKey)
        {
            if(_fileKey.Target!=Selected.Tag)_studyPath=false;
            _fileKey=key;
            _intelligence=Game.Intelligence(Side,Selected,Player==null || !S.Fog);
            _staging=Game.StudyCampaign(Side,Selected);
        }
    }

    private void ForeignBoard()
    {
        if(_tab!=5)ForeignBook();
        var a=Side;var b=Selected;
        Plate(14,104,806,781);
        HitArea(Rect(14,104,806,781),"");
        Casting(22,112,790,54,Iron,true);
        Badge(2,51,139,36);
        LabelAt(80,121,"外交事务",22,Paper,135,_bold);
        Button(188,122,43,33,"",()=>Modal("countries"),"打开外交名录    F",glyph:"search");
        if(_tab==5)
        {
            Flag(a.Tag,251,125,46,28);
            LabelAt(309,125,a.Name,17,Bone,137,_bold);
            CenterText(425,126,160,"外交谈判记录",16,Muted,_bold);
            int outstanding=S.Notes.Count(n=>n.Pending && Simulation.Negotiations[n.Key].Includes(a.Tag));
            Right(735,125,$"待处理   {outstanding}",17,outstanding>0?Gold:Muted,_bold,138);
        }
        else
        {
            Flag(a.Tag,251,125,46,28);
            LabelAt(309,125,a.Name,17,Bone,137,_bold);
            CenterText(448,126,120,a.Hostile(b.Tag)?"交战":Game.Allies(a,b)?"友方":"双边关系",16,
                a.Hostile(b.Tag)?Red:Game.Allies(a,b)?Green:Muted,_bold);
            Right(677,125,b.Name,17,Bone,_bold,118);
            Flag(b.Tag,693,125,46,28);
        }
        Button(760,122,39,33,"",()=>Panel(""),"关闭外交   "+Binding("E","F7"),glyph:"close");
        DiplomacyPane();
        Box(458,179,1,682,Black);Box(459,179,1,682,Op(Copper,.39f));
        if(_tab==5)return;
        IntelligenceSheet(a,b,_intelligence!);
        StudyDesk(a,b,_staging!);
    }

    private void IntelligenceSheet(Country a,Country b,ForceEstimate item)
    {
        Section(476,183,325,item.Shared?"军情通报":"军力研判",item.Shared?"已核实":$"覆盖 {item.Confidence:P0}");
        Meter(477,220,323,7,item.Confidence,item.Shared?Green:Blue);
        HitArea(Rect(476,180,325,54),"情报来源",null,item.Evidence+
            "\n接壤、协定、贸易、现场观察与近期航报都会影响估计范围。");
        Small(477,235,item.Evidence,Muted,324);
        string[] labels=["现役师","可用战机","舰艇","军工"];
        StrengthBand[] abroad=[item.Divisions,item.Airframes,item.Fleet,item.Mills];
        int[] ours=[a.Divisions,(int)Simulation.ReadyPlanes(a),(int)a.Ships,a.Mills];
        int[] marks=[5,14,6,4];
        LabelAt(483,264,"对比",15,Muted,84);
        Right(657,264,a.Name,15,Paper,_bold,90);
        Right(791,264,b.Name,15,Gold,_bold,124);
        for(int n=0;n<4;n++)
        {
            int y=287+n*40;
            Box(476,y,325,37,n%2==0?Gun:Ink);
            Badge(marks[n],492,y+18,22);
            LabelAt(511,y+7,labels[n],15,Muted,78);
            Right(655,y+6,ours[n].ToString("N0"),16,Paper,_mono,77);
            Right(791,y+6,abroad[n].Display,16,abroad[n].Low>ours[n]?Red:Gold,_mono,133);
        }
        string label=item.Shared?"可见部队":"目视确认";
        Small(477,456,$"{label} {item.Visible} 师",Paper,157);
        Button(642,450,159,36,$"航报  {item.Photos}",item.Photos>0?()=>PhotoDesk(a.Reports.Last(r=>r.Target==b.Tag)):null,
            "查看最近的空中侦察记录",active:item.Photos>0,glyph:"eye",size:15);
    }

    private void StudyDesk(Country a,Country b,CampaignWindow report)
    {
        Section(476,505,325,"陆上展开评估",a.Tag+"  /  "+b.Tag);
        if(report.Staging==0)
        {
            Picture(a==b?0:4,Rect(477,546,323,126));
            Para(477,690,323,a==b?"在「各国」中选另一政权，评估本方展开条件。":report.Wait,17,Paper,3);
            if(a==b || !b.Active)Button(477,799,323,50,"选择其他政权",()=>{_tab=1;_page=0;},glyph:"world");
            else Button(477,799,323,50,"查看海上通路",()=>{Panel("fleet");_tab=4;SetMode(WarTable.NavalMode);},glyph:"navy");
            return;
        }
        string axis=AtName(report.Staging);
        Button(477,540,323,39,axis+"  →  "+AtName(report.Approach[^1]),()=>StudyCamera(report),
            "按实际道路显示参谋部测绘的通路。未下达进攻或宣战命令。",active:_studyPath,glyph:"target",size:16);
        void Read(float y,string key,string value,Color color,string tip)
        {
            bool hover=HitArea(Rect(477,y-3,322,30),key,null,tip);
            if(hover)Box(477,y-3,322,30,Worn);
            LabelAt(480,y,key,15,Muted,170);
            Right(795,y,value,16,color,_bold,150);
        }
        Read(590,"可战 / 建议",$"{report.Ready} / {report.Needed} 师",report.Ready>=report.Needed?Green:Red,
            "距接触线 215 千米以内，排除正在交火、整补和缺乏给养的单位");
        Read(620,"前沿到货",report.Delivery.ToString("P0"),report.Delivery>.53?Green:Gold,
            "部队实收比例和随军储备的加权值");
        Read(650,"当前道路",report.Roads.ToString("P0"),Paper,"当天沿途的天气对通行的影响");
        Read(680,$"{report.Horizon} 天道路展望",report.Seasonal.ToString("P0"),report.Seasonal>.84?Green:Gold,
            $"按沿途地区的季节气候评估，折算距离 {report.Distance:N0} 千米");
        Read(710,"预计燃料保障",report.ReserveDays>=365?"一年以上":$"{report.ReserveDays:0} 天",
            report.ReserveDays>40?Green:Red,$"预计日需 {report.FuelDemand:N1}，可靠供应 {report.AssuredOil:N1}\n开战后会中断的进口已扣除");
        Bevel(477,746,323,57,Inset,Black,true);
        Para(487,752,305,report.Available?"具备展开条件。仍需评估外交和侧翼风险。":report.Wait,16,
            report.Available?Green:Gold,2,1);
        Button(477,814,157,43,"定位集结地",()=>CenterOn(report.Staging),glyph:"target",size:16);
        Button(642,814,158,43,"检查补给",()=>OpenSupplies(report.Staging,true),glyph:"truck",size:16);
    }

    private void StudyCamera(CampaignWindow window)
    {
        _studyPath=!_studyPath;
        _flight=null;
        if(_studyPath)
        {
            var start=Map[window.Staging];
            var end=Map[window.Approach[^1]];
            float dx=Math.Abs(start.X-end.X),dy=Math.Abs(start.Y-end.Y);
            float scale=Math.Clamp(Math.Min(426/Math.Max(1,dx),532/Math.Max(1,dy)),.48f,5.1f);
            var center=new Vector2((start.X+end.X)*.5f,(start.Y+end.Y)*.5f);
            _map.FramePoint(center,new Vector2(1083,448),scale,69,0);
        }
        RequestRedraw();
    }

    private void StudyChart()
    {
        if(!_studyPath || !ForeignOpen || _staging is not {Staging:>0} review ||
            review.Actor!=Side.Tag || review.Target!=Selected.Tag || review.Approach.Length==0)return;
        int[] route=[review.Staging,..review.Approach];
        Trail(route,new Color("e7bd74"),true);
        var here=_map.Project(route[0]);
        var there=_map.Project(route[^1]);
        foreach(bool end in new[]{false,true})
        {
            var loc=end?there:here;
            if(!VisibleMap.HasPoint(loc))continue;
            int point=end?route[^1]:route[0];
            float x=Math.Clamp(loc.X-109,827,1126);
            float y=Math.Clamp(loc.Y+(end?27:-77),125,708);
            var box=Rect(x,y,218,47);
            bool over=HitArea(box,(end?"测绘目标 ":"集结地点 ")+AtName(point),()=>CenterOn(point),
                "仅用于评估，不会下令调动部队");
            _labels.Add(box);
            Bevel(x,y,218,47,over?Worn:Ink,Brass);
            CenterText(x+3,y+2,212,(end?"勘测终点":"集结地")+" · "+AtName(point),14,Bone,_bold);
            CenterText(x+3,y+23,212,end?"折算 "+review.Distance+" 千米":$"到货 {review.Delivery:P0}",14,Gold);
        }
        Bevel(853,755,462,36,Op(Ink,.94f),Copper);
        CenterText(855,761,458,"参谋测绘    ·    路线仅供评估    ·    未下达行动命令",15,Gold,_bold);
    }

    private void CountryIndex(Country a,Country selected)
    {
        string[] options=["全部","邻国","盟友","交战"];
        for(int n=0;n<options.Length;n++)
        {
            int k=n;
            Button(Left+104*n,231,98,32,options[n],()=>{_countrySet=k;_page=0;},active:n==_countrySet,size:15);
        }
        var neighbors=Game.Neighbors(a.Tag).ToHashSet();
        var countries=Game.Active.Where(t=>_countrySet switch
        {
            1=>neighbors.Contains(t.Tag),2=>t!=a && Game.Allies(a,t),3=>a.Hostile(t.Tag),_=>true
        }).OrderByDescending(t=>a.Hostile(t.Tag)).ThenByDescending(t=>neighbors.Contains(t.Tag))
            .ThenByDescending(t=>t.Def.GreatPower).ThenBy(t=>t.Tag).ToArray();
        int start=LimitPage(countries.Length,9);
        if(countries.Length==0)CenterText(Left,377,Pane,"本组暂无政权",18,Muted);
        for(int n=0;n<9 && n+start<countries.Length;n++)
        {
            var t=countries[n+start];
            int y=276+n*60;
            bool over=HitArea(Rect(Left,y,Pane,55),t.Name,()=>
            {
                _foreign=t.Tag;_tab=0;_page=0;_area=t.Capital;CenterOn(_area);
            },t.Tag+" · "+t.Government+"\n点击展开双边关系，右键在地图上查看",()=>CenterOn(t.Capital));
            Bevel(Left,y,Pane,55,t==selected?Olive:over?Steel:Gun,t==selected?Brass:Black);
            Flag(t.Tag,Left+12,y+12,49,30);
            LabelAt(Left+72,y+3,t.Name,17,Paper,202,_bold);
            Small(Left+73,y+28,t.Bloc==""?"未结盟":t.Bloc,Muted,155);
            string relation=a==t?"本国":a.Hostile(t.Tag)?"交战":Game.Allies(a,t)?"盟友":t.Opinion(a.Tag).ToString("+0;-0;0");
            Right(End-77,y+16,relation,16,a.Hostile(t.Tag)?Red:Paper,_bold,75);
            Right(End-12,y+16,t.Tag,16,Gold,_mono,55);
        }
        PageControls(countries.Length,9);
    }

    private void PublishedIntent(Country subject,ForceEstimate report)
    {
        Section(Left,332,Pane,"公开动向","情报有限");
        var names=subject.Rivals.Select(Catalog.Name).Take(5).ToArray();
        string status=subject.AtWar?"交战对象  "+string.Join("、",names):"尚未处于战争状态";
        Para(Left,378,Pane,status,17,Gold,3);
        KeyValue(468,"接触地块",report.Adjacent+" 个");
        KeyValue(504,"可见部队",report.Visible+" 师");
        KeyValue(540,"近期航报",report.Photos+" 份");
        Section(Left,596,Pane,"最近的公开电讯","WIRE");
        var reports=S.News.Concat(Game.JournalEntries()).OrderByDescending(n=>n.Id).Where(n=>(n.Actor==subject.Tag || n.Other==subject.Tag) &&
            n.Severity>=2 && n.Topic!="photo").Take(2).ToArray();
        if(reports.Length==0)Small(Left+2,659,"暂未收到相关报道。");
        for(int i=0;i<reports.Length;i++)
        {
            var news=reports[i];int y=642+i*66;
            bool hot=HitArea(Rect(Left,y,Pane,60),news.Title,()=>OpenArticle(news.Id),news.Title);
            Bevel(Left,y,Pane,60,hot?Worn:Gun,Black);
            Small(Left+10,y+5,Format(news.Day),Gold);
            LabelAt(Left+10,y+27,news.Title,16,Paper,Pane-18,_bold);
        }
        Para(Left,787,Pane,"战争迷雾下无法查阅对方内阁的预定目标和调兵计划。",16,Muted,3);
    }
}
