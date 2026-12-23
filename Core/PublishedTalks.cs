using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    // A public dossier explains the possible terms, without announcing that a
    // government has the divisions, political funds or fuel to send a note.
    // A recipient learns the parcels and deadline once the text is delivered.
    public ConferenceView ReadConference(string key)=>PublishedFile(Negotiations[key],Note(Negotiations[key].Key));

    private ConferenceView PublishedFile(Negotiation t,DiplomaticNote? file)
    {
        if(SharesGround(C(t.From)))
            return file is {Pending:false}?new(t,file.Outcome,file.Context,file.At,file.Parcels,file):Conference(t.Key);
        bool cabinet=t.Internal || file?.State==NoteStatus.Draft;
        if(t.Key is "huangpu" or "songhu" || file==null || file.Pending && cabinet || file.Sent<0 && file.State!=NoteStatus.Signed)
            return new(t,"尚未公开","",0,[],null){PublicOnly=true};
        bool closed=!file.Pending;
        string outcome=file.State==NoteStatus.Lapsed?"原有条款不再生效":file.Outcome;
        var press=new DiplomaticNote{Key=t.Key,At=file.At,State=file.State,Opened=file.Sent>=0?file.Sent:file.Closed,
            Due=file.Due,Sent=file.Sent,Closed=file.Closed,Outcome=outcome,
            Notice=Player?.Tag==t.To?file.Notice:0,Parcels=[..file.Parcels]};
        string detail=ParcelText(press.Parcels);
        return new(t,closed?outcome:"",detail,press.At,press.Parcels,press){PublicOnly=true};
    }

    public IEnumerable<ConferenceView> ReadConferences(string tag="",bool closed=false)
    {
        foreach(var t in Negotiations.Values)
        {
            if(tag!="" && !t.Includes(tag))continue;
            if(closed && Note(t.Key) is not {Pending:false})continue;
            var file=ReadConference(t.Key);
            if((file.Note is {Pending:false})==closed)yield return file;
        }
        if(!closed)yield break;
        foreach(var past in S.PriorNotes)
        {
            var t=Negotiations[past.Key];
            if(tag!="" && !t.Includes(tag))continue;
            var file=PublishedFile(t,past);
            if(file.Note!=null)yield return file;
        }
    }

    private string AcceptanceEffect(Negotiation t,DiplomaticNote n)
    {
        string effect=t.Key switch
        {
            "crete"=>"船团需抵达伊拉克利翁，途中仍会遭遇海上拦截。",
            "regency"=>"立即中止柏林协定并动员，德国仍须另行部署兵力。",
            "belgrade"=>"不准德军过境，也不用派兵。国内反对者可能发动政变。",
            "sofia"=>"仅限南斯拉夫和希腊方向。保加利亚保留参战决定权。",
            "mission"=>"通行许可不含对苏开战权，油田仍由罗方控制。",
            "budapest" or "bucharest"=>"加入阵营后，东线参战仍须另行表决。",
            "aegean"=>"英方提供保证，增援必须沿可用航道抵达。",
            "backa" when HungarianPledge()!=null=>"毁约额外损失 14 稳定度和 8 战争支持度。",
            "northpatrol"=>"矿运损失取决于当地舰队实力，改派舰队会改变效果。",
            "belts"=>"德军实际抵达后接管本土。北大西洋各岛仍属丹方。",
            "tallinn" or "riga" or "kaunas"=>"苏军需要实际进入基地，条款不会转移主权。",
            "danube" or "marita" or "epirus" or "weser" or "ljubljana" or "adriatic" or "jutland" or
                "romrecall" or "hunentry" or "sovpressure" or "green" or "continuation"=>
                "立即开战。部队仍须夺取并守住目标地区。",
            _=>ParcelText(n.Parcels)
        };
        return (t.Internal && t.Cost>0?$"政治点 −{t.Cost}  ":"")+effect;
    }

    private string RefusalEffect(Negotiation t)
    {
        if(t.Internal)return t.Cost>0?$"保留 {t.Cost} 政治点，本轮提案结案。":"本轮提案结案。";
        if(t.Key is "athens" or "tirana" or "norway" or "belts" or "belgrade" or "sudeten" or "prague" or "danzig")
            return "保留现状。对方可能改用武力，拒绝本身不会触发宣战。";
        return "本轮不执行条款，双边关系将受影响。";
    }
}
