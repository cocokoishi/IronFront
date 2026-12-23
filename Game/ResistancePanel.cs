using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private ResistanceFile[] _districtReports=[];
    private (GameState State,int Day,int Revision,string Player,bool Fog,int Actions) _dispatchStamp;
    private string _contactTag="",_authorizeReturn="";

    private void ResistancePanel()
    {
        var now=(S,S.Day,S.Revision,S.Player,S.Fog,S.Resistance.Count);
        if(now!=_dispatchStamp)
        {
            if(_dispatchStamp.State!=S || _dispatchStamp.Player!=S.Player)_contactTag=Opt("foreign","");
            _dispatchStamp=now;_districtReports=Game.ResistanceFiles();
            _authorizeReturn="";
        }
        Button(Left,239,118,38,"返回守备",()=>{_tab=4;_page=0;},glyph:"prev",size:16);
        Section(Left+136,242,Pane-136,"敌后联络","RESISTANCE");
        int count=_districtReports.Length;
        if(count==0)
        {
            Picture(7,Rect(Left,308,Pane,187));
            Para(Left,536,Pane,"暂无联络记录。战败后留在本土的人员可以组织抵抗。占领军驻守交通站能降低风险，敌对国家则可以派出飞机运送物资。",17,Bone,6);
            return;
        }
        int index=Math.Max(0,Array.FindIndex(_districtReports,f=>f.Tag==_contactTag));
        var file=_districtReports[index];_contactTag=file.Tag;
        void Browse(int delta)
        {
            _authorizeReturn="";
            _contactTag=_districtReports[(index+count+delta)%count].Tag;
        }
        Button(Left,309,39,45,"",count==1?null:()=>Browse(-1),"上一份地区报告",glyph:"prev");
        Button(End-39,309,39,45,"",count==1?null:()=>Browse(1),"下一份地区报告",glyph:"next");
        Flag(file.Tag,Left+53,308,76,47);
        LabelAt(Left+143,300,Name(file.Tag),20,Paper,217,_bold);
        LabelAt(Left+144,333,file.Status,16,file.Ready?Green:Gold,132);
        Right(End-56,334,$"{index+1}/{count}",15,Muted,_mono,67);
        Bevel(Left,381,Pane,93,Inset,Black);
        LabelAt(Left+10,392,file.Activity,16,Paper,Pane-20,_bold);
        LabelAt(Left+10,433,file.Stock,15,file.People==null?Muted:Gold,Pane-20);
        void Inspect(int at)
        {
            _area=at;_map.Selected=at;CenterOn(at);
        }
        Button(Left,488,201,37,Map[file.Seat].Name,()=>Inspect(file.Seat),"定位原首都",glyph:"target",size:16);
        Button(Left+210,488,201,37,"最近行动",file.LastAt==0?null:()=>Inspect(file.LastAt),"定位最近报告的地点",glyph:"target",size:16);
        if(file.Occupier)
        {
            Section(Left,554,Pane,"运输线警戒","SECURITY");
            Para(Left+2,600,Pane-4,"让部队驻守铁路、港口和仓库，能阻止当地抵抗组织选中这些地点，也能使敌方空运无法交付。点击最近行动查看受影响地区。",16,Bone,5);
            Button(Left,787,Pane,53,"检查守备任务",()=>{_tab=4;_page=0;},active:true,glyph:"army");
            return;
        }
        Section(Left,550,Pane,"空运支援",file.Delivered>0?$"累计收到 {file.Delivered:N0}":"AIRLIFT");
        string detail=file.EnRoute!=null || file.Drop!=null?file.Transport:
            Player==null?"观察模式下可查看联络情况。接管支援国后可安排空运。":"需要与占领方交战并联络到当地组织。";
        Para(Left+2,592,Pane-4,detail,16,Bone,2);
        Button(Left,651,Pane,45,file.EnRoute!=null?"定位起飞机场":"安排空运    −12 政治点",
            file.EnRoute is {} flight?()=>Inspect(flight.From):file.Drop?.Available==true?
                ()=>RunFor("airdrop "+file.Tag):null,"从库存中扣除 240 单位步兵装备，12 架飞机与机组在返航前不能派作他用。",
            active:file.EnRoute!=null || file.Drop?.Available==true,glyph:"air",size:16);
        var offer=file.Restore;
        string reason=offer is {Available:true}?
            $"交还 {offer.Territory.Length} 格，地方防卫队编入 {offer.Soldiers:N0} 人。其他占领区仍按当前控制线处理。":
            offer?.Block??"收复并守住原首都后，可以把相连地区交还当地政府。";
        Para(Left+2,719,Pane-4,reason,16,offer?.Available==true?Gold:Muted,3);
        bool confirm=_authorizeReturn==file.Tag;
        Button(Left,802,Pane,46,confirm?"确认交还 · "+Name(file.Tag):"恢复政府    −24 政治点",offer?.Available!=true?null:()=>
        {
            if(!confirm){_authorizeReturn=file.Tag;_paused=true;return;}
            _authorizeReturn="";RunFor("restoregov "+file.Tag);
        },reason,active:offer?.Available==true,glyph:"flag",size:16);
    }
}
