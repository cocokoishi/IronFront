using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private int _regionFilter,_navigated;
    private bool _alphabetic;
    private static readonly string[] CountryGroups=["全部","主要","东亚","欧洲","亚洲","美洲","非洲","大洋洲"];
    private static readonly Dictionary<string,string> EnglishIndex=Rows("Lettering").ToDictionary(row=>row[0],row=>row[1]);

    private static int RegionOf(Country c)=>c.Tag switch
    {
        "CHI" or "JAP" or "PRC" or "MAN" or "MON" or "TAN" or "SIK" or "TIB" or "SHX" or "GXC" or
            "YUN" or "XSM" or "EHB" or "YUE" or "NIN" or "SIC"=>2,
        "RAJ" or "INS" or "MAL" or "PHI" or "SIA" or "NEP" or "BHU" or "AFG" or "PER" or "IRQ" or
            "SAU" or "OMA" or "YEM" or "TUR"=>4,
        "USA" or "CAN" or "MEX" or "BRA" or "ARG" or "CHL" or "COL" or "VEN" or "PRU" or "ECU" or
            "BOL" or "PAR" or "URG" or "CUB" or "DOM" or "HAI" or "GUA" or "HON" or "ELS" or
            "NIC" or "COS" or "PAN"=>5,
        "ETH" or "EGY" or "LIB" or "SAF"=>6,
        "AST" or "NZL"=>7,
        _=>3
    };

    private Country[] DirectoryEntries()
    {
        string phrase=_input.Text.Trim();
        var rows=Game.Active.Where(c=>_regionFilter switch
        {
            0=>true,1=>c.Def.GreatPower,4=>RegionOf(c) is 2 or 4,_=>RegionOf(c)==_regionFilter
        });
        if(phrase!="")rows=rows.Where(c=>c.Tag.Contains(phrase,StringComparison.OrdinalIgnoreCase) ||
            c.Name.Contains(phrase) || c.Def.Capital.Contains(phrase) ||
            EnglishIndex.GetValueOrDefault(c.Tag,"").Contains(phrase,StringComparison.OrdinalIgnoreCase));
        if(_alphabetic)rows=rows.OrderBy(c=>c.Tag,StringComparer.Ordinal);
        if(phrase!="")rows=rows.OrderByDescending(c=>c.Tag.Equals(phrase,StringComparison.OrdinalIgnoreCase) ||
            c.Name==phrase || c.Def.Capital==phrase);
        return rows.ToArray();
    }

    private void SelectFromDirectory(Country c)
    {
        Close();
        if(_screen==Screen.Setup)
        {
            Pick(c.Tag);
            int offset=Array.FindIndex(Game.Active.Where(t=>!t.Def.GreatPower).ToArray(),t=>t==c);
            if(offset>=0)_countryPage=offset/12;
            return;
        }
        _foreign=c.Tag;_area=c.Capital;_countrySet=0;
        if(_panel!="diplomacy")Panel("diplomacy");
        _tab=0;_page=0;CenterOn(c.Capital);
    }

    private void BrowseCountry(int shift)
    {
        var matches=DirectoryEntries();
        if(matches.Length==0)return;
        _navigated=Math.Clamp(_navigated+shift,0,matches.Length-1);
        if(shift==0)SelectFromDirectory(matches[_navigated]);
        RequestRedraw();
    }

    private void CountryDirectory()
    {
        const int left=64;
        bool start=_screen==Screen.Setup;
        var list=DirectoryEntries();
        _navigated=Math.Clamp(_navigated,0,Math.Max(0,list.Length-1));
        Window(42,26,1516,848,start?"选择政权":"外交名录",start?"CAMPAIGN   /   1936":"DIPLOMACY   /   "+Format(S.Day));
        for(int n=0;n<CountryGroups.Length;n++)
        {
            int k=n;
            Button(507+n*103,111,97,42,CountryGroups[n],()=>
            {
                _regionFilter=k;_navigated=0;_input.GrabFocus();
            },active:n==_regionFilter,size:16);
        }
        Button(1343,111,191,42,_alphabetic?"按代号排列":"按开局次序",()=>
        {
            _alphabetic=!_alphabetic;_navigated=0;_input.GrabFocus();
        },"切换开局顺序与三字代号顺序",glyph:"list",size:16);
        Rule(left,167,1471);
        string current=start?_pickedTag:Selected.Tag;
        Country? preview=list.Length>0?list[_navigated]:null;
        if(list.Length==0)
        {
            CenterText(left,365,1471,"没有符合条件的政权",24,Paper,_bold);
            Button(684,424,232,49,"清除筛选",()=>
            {
                _input.Text="";_regionFilter=_navigated=0;_input.GrabFocus();
            },glyph:"prev");
        }
        for(int i=0;i<list.Length;i++)
        {
            var c=list[i];
            int x=left+185*(i%8),y=180+55*(i/8);
            bool hot=HitArea(Rect(x,y,178,50),c.Name,()=>SelectFromDirectory(c),
                c.Name+"   /   "+EnglishIndex.GetValueOrDefault(c.Tag,c.Tag)+"\n"+(start?"查看开局情况":"转到外交事务"));
            if(hot)preview=c;
            bool chosen=current==c.Tag;
            bool focus=i==_navigated && !chosen;
            Bevel(x,y,178,50,chosen?Olive:hot?Worn:Gun,hot || focus?Brass:chosen?Gold:Black);
            Flag(c.Tag,x+9,y+10,47,29);
            LabelAt(x+65,y+3,c.Name,16,hot || chosen?Gold:Paper,109,_bold);
            LabelAt(x+65,y+27,c.Tag,13,Brass,35,_mono);
            LabelAt(x+102,y+25,c.Def.Capital,c.Def.Capital.Length>5?12:14,Muted,73);
        }
        Rule(left,798,1471);
        if(preview is {} p)
        {
            Flag(p.Tag,left+3,815,57,36);
            LabelAt(left+75,820,p.Name,20,Paper,177,_bold);
            string detail=start?$"{p.Government}    {p.Divisions} 师    军工 {p.Mills}    民工 {p.Factories}    船坞 {p.Yards:0}":
                $"{p.Government}    {(p.Bloc==""?"未结盟":p.Bloc)}    {(p.AtWar?"交战":"和平")}";
            LabelAt(313,821,detail,17,Bone,591);
        }
        Right(1523,822,$"共 {list.Length} 个   ·   方向键浏览   Enter 选择   Esc 返回",16,Muted,_zh,605);
    }
}
