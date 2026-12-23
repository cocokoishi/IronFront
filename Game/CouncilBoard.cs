using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;
public partial class IronFront
{
    private (GameState? World,string Tag,int Day,int Revision) _councilStamp;
    private string _councilKey="";
    private CabinetNote[] _council=[];
    private CabinetNote[] CouncilNotes(Country c)
    {
        var stamp=(S,c.Tag,S.Day,S.Revision);
        if(stamp!=_councilStamp)
        {
            _council=Game.Council(c);
            if(_council.Length==0)_council=[new("review","暂无可执行的命令",
                "当前政府已无法调度资源。","可以在观察模式中查看其他国家的局势。","查看世界","","world",0)];
            _councilStamp=stamp;
        }
        return _council;
    }
    private static int CabinetArt(CabinetNote issue)=>issue.Panel switch
    {
        "build"=>3,"pockets"=>13,"ammo"=>4,"trade"=>15,"supply"=>17,"research"=>1,
        "laws"=>0,"diplomacy"=>2,"military"=>5,_=>21
    };
    private void CouncilList(Country c)
    {
        var notes=CouncilNotes(c);
        Section(Left,239,Pane,"当前局势",DateCn(S.Day));
        int first=LimitPage(notes.Length,6);
        if(!notes.Skip(first).Take(6).Any(n=>n.Key==_councilKey))_councilKey=notes[first].Key;
        for(int k=0;k<6 && k+first<notes.Length;k++)
        {
            var note=notes[first+k];
            bool hot=HitArea(Rect(Left,283+k*86,Pane,79),"选择 "+note.Title,()=>_councilKey=note.Key,
                note.Title+"\n"+note.Evidence+"\n右键直接查看相关部门",()=>VisitCouncilOffice(note));
            int y=283+k*86;bool chosen=_councilKey==note.Key;
            Bevel(Left,y,Pane,79,chosen?Olive:hot?Worn:Gun,chosen?Gold:Line);
            Box(Left+2,y+4,3,71,note.Priority>=87?Red:note.Priority>0?Brass:Green);
            Badge(CabinetArt(note),Left+37,y+39,44);
            LabelAt(Left+71,y+10,note.Title,18,Paper,257,_bold);
            Right(End-14,y+13,note.Priority>=87?"紧急":note.Priority>0?"建议":"正常",14,note.Priority>=87?Red:Gold,_bold,64);
            LabelAt(Left+72,y+42,note.Action,16,chosen?White:Muted,301);
            Icon("next",End-18,y+52,15,Brass);
        }
        if(notes.Length<=3)
        {
            float y=306+86*notes.Length;
            Rule(Left,y,Pane);
            Para(Left+3,y+21,Pane-6,"这里的建议随国情更新。点击条目核对影响，右键打开对应部门。也可以保持现状，直接推进时间。",16,Muted,4);
        }
        PageControls(notes.Length,6);
    }
    private static string OfficeCaption(CabinetNote note)=>note.Panel switch
    {
        "build"=>"另选建设地点","trade"=>"比较其他供应方","research"=>"更换研究课题",
        "ammo"=>"调整生产定额",_=>note.Action
    };

    private void VisitCouncilOffice(CabinetNote n)
    {
        switch(n.Panel)
        {
            case "laws":_tab=2;_levy=n.Key=="draft";_billLevel=n.Amount;_page=0;break;
            case "ammo":OpenAmmunition();break;
            case "decision":_issue=n.Amount;Modal("decision");break;
            case "trade":
                Panel("industry");_tab=1;_goods=n.Key;_source=n.Partner;_quantity=Math.Max(1,n.Amount);
                int index=Array.FindIndex(Game.Suppliers(Side,_goods).ToArray(),s=>s.Tag==_source);
                _page=Math.Max(0,index/4);break;
            case "build":_area=n.Place;Panel("build");break;
            case "pockets":InspectPocket(n.Place);break;
            case "diplomacy":_foreign=n.Partner;Panel("diplomacy");break;
            case "supply":OpenSupplies(n.Place,true);break;
            case "world":Modal("world");break;
            default:Panel(n.Panel);break;
        }
        RequestRedraw();
    }

    private void CouncilDetail(Country c)
    {
        var notes=CouncilNotes(c);
        var note=notes.FirstOrDefault(n=>n.Key==_councilKey)??notes[0];
        bool direct=note.Command!="";
        Section(476,184,325,"内阁简报",c.AtWar?"战时":"平时");
        int plate=note.Panel switch {"research"=>9,"trade"=>3,"pockets" or "military"=>2,
            "supply"=>17,"ammo"=>34,"build"=>1,"diplomacy"=>4,_=>0};
        Picture(plate,Rect(476,230,325,148));
        Box(476,230,325,148,Op(Black,.27f));
        Box(476,328,325,50,Op(Black,.73f));
        LabelAt(486,341,note.Title,19,White,307,_bold,outline:2);
        Para(477,402,322,note.Evidence,17,Paper,5);
        Section(476,549,325,direct?"代价与收益":"可选行动");
        Para(477,590,322,note.Tradeoff,16,Muted,5);
        if(direct)
        {
            Button(476,747,325,52,note.Action,Player==null?null:()=>
            {
                if(Send(note.Command).Ok){_councilKey="";_page=0;}
            },note.Tradeoff+"\n"+note.Command,active:true,glyph:"check");
        }
        Button(476,direct?810:790,325,direct?46:61,OfficeCaption(note),()=>VisitCouncilOffice(note),
            "打开相关部门查看详情",active:!direct,glyph:"next");
    }
}
