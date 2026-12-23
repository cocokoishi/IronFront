using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private string _noteKey="",_signing="";
    private int _talkSet;
    private (GameState State,int Day,int Revision,string Subject,int Filter,int Records,int Choices) _talkStamp;
    private ConferenceView[] _negotiations=[];

    private void TalksPanel()
    {
        string[] filters=[Player==null?"观察国":"本国","世界","已归档"];
        for(int i=0;i<filters.Length;i++)
        {
            int k=i;
            Button(Left+138*k,231,133,34,filters[k],()=>
            {
                _talkSet=k;_page=0;_noteKey=_signing="";
            },active:_talkSet==i,size:16);
        }
        string tag=Side.Tag;
        var stamp=(S,S.Day,S.Revision,tag,_talkSet,S.Notes.Count,S.Choices.Count);
        if(_talkStamp!=stamp)
        {
            bool archive=_talkSet==2;
            var files=Game.Conferences(_talkSet==0?tag:"",archive)
                .Where(x=>Player==null || x.Terms.Includes(tag) || x.Note?.State!=NoteStatus.Draft);
            _negotiations=files.OrderByDescending(x=>archive?x.Note?.Closed:
                x.Note?.Notice>0?5:x.Note?.Pending==true?4:x.Available && x.Terms.From==tag?3:x.Available?2:0).ToArray();
            _talkStamp=stamp;
        }
        int start=LimitPage(_negotiations.Length,7);
        var page=_negotiations.Skip(start).Take(7).ToArray();
        if(!page.Any(t=>t.Terms.Key==_noteKey)){_noteKey=page.FirstOrDefault()?.Terms.Key??"";_signing="";}
        var current=page.FirstOrDefault(v=>v.Terms.Key==_noteKey);
        for(int i=0;i<page.Length;i++)
        {
            var v=page[i];var t=v.Terms;
            int y=278+i*78;
            bool selected=t.Key==_noteKey;
            bool hover=HitArea(Rect(Left,y,Pane,72),t.Title,()=>{_noteKey=t.Key;_signing="";},
                t.Text+"\n"+(v.Note?.Outcome is {Length:>0} done?done:v.Block!=""?v.Block:v.Evidence));
            Bevel(Left,y,Pane,72,selected?Olive:hover?Steel:Gun,selected?Gold:Line);
            Flag(t.From,Left+10,y+11,43,27);
            if(!t.Internal)Flag(t.To,Left+30,y+31,43,27);
            LabelAt(Left+86,y+8,t.Title,17,Paper,310,_bold);
            string owner=t.Internal?Name(t.From)+"内阁":Name(t.From)+" → "+Name(t.To);
            Small(Left+86,y+38,owner,Muted,213);
            Right(End-11,y+36,v.State,15,v.Note?.Pending==true?Gold:v.Available?Green:Muted,_bold,90);
        }
        PageControls(_negotiations.Length,7);
        if(current==null)
        {
            CenterText(Left,409,Pane,_talkSet==2?"还没有结案的交涉":"本国目前没有专门议题",17,Muted);
            if(_talkSet!=1)Button(Left+66,461,278,45,"查看世界议题",()=>{_talkSet=1;_page=0;},glyph:"world");
            Picture(0,Rect(476,190,325,159));
            Para(477,379,321,"外交照会由边境形势、物资和条约触发。通过或否决后，可以在「已归档」查看当时的决定。",17,Paper,6);
            return;
        }
        NoteDetails(current);
    }

    private void NoteDetails(ConferenceView v)
    {
        var t=v.Terms;var n=v.Note;
        const int x=476,w=325;
        Section(x,179,w,t.Internal?"内阁授权":"外交照会",n==null?"":Format(n.Opened));
        LabelAt(x,232,t.Title,19,Gold,w,_bold);
        Flag(t.From,x,270,39,25);
        Small(x+48,271,t.Internal?Name(t.From)+"内阁":Name(t.From)+" → "+Name(t.To),Paper,230);
        if(!t.Internal)Flag(t.To,x+w-39,270,39,25);
        Para(x,313,w,t.Text,16,Bone,5,5);
        Rule(x,427,w);
        string heading=n?.State switch
        {
            NoteStatus.Sent or NoteStatus.Draft=>"截止 "+Format(n.Due),
            null=>$"发起费用  {t.Cost} 政治点",_=>Format(n.Closed)
        };
        LabelAt(x,441,v.State,17,v.Available?Green:Gold,98,_bold);
        Right(x+w,440,heading,16,Muted,_zh,225);
        string why=n?.Outcome is {Length:>0} reason?reason+"。"+n.Context:
            v.Block!=""?v.Block:v.Evidence;
        Para(x,479,w,why,16,Paper,4,4);
        Rule(x,573,w);
        Para(x,590,w,"通过    "+t.Sign,16,Green,2,4);
        Para(x,643,w,"拒绝    "+t.Refuse,16,Bone,2,4);
        string mapName=v.At>0?Map[v.At].Name:"";
        if(v.At>0)
            Button(x,705,w,41,"定位 "+mapName+(v.Parcels.Length>0?$"   ·   {v.Parcels.Length} 个地块":""),
                ()=>{_area=v.At;CenterOn(v.At);},string.Join("、",v.Parcels.Select(i=>Map[i].Hub).Distinct().Select(i=>Map[i].Name)),glyph:"target",size:16);
        if(n?.Notice>0 && S.Choices.Any(q=>q.Id==n.Notice && q.Tag==S.Player))
        {
            Button(x,798,w,51,"答复照会",()=>{_issue=n.Notice;Modal("decision");},active:true,glyph:"policy");
            return;
        }
        if(!v.Available || t.From!=S.Player)
        {
            string status=n!=null?n.Pending?"等待内阁答复":"议案已结案":
                !v.Available?"条件尚未满足":Name(t.From)+"可以发起";
            Button(x,798,w,51,status,null,v.Block);
            return;
        }
        void Issue()
        {
            _signing="";
            if(!Send("negotiate "+t.Key).Ok)return;
            if(S.Choices.FirstOrDefault(q=>q.Key=="negotiation" && q.Brief==t.Key && q.Tag==S.Player) is {} reply)
            {_issue=reply.Id;Modal("decision");}
        }
        if(t.Internal)Button(x,798,w,51,"提请内阁表决",Issue,active:true,glyph:"policy");
        else if(_signing!=t.Key)Button(x,798,w,51,"拟发照会",()=>_signing=t.Key,"确认后扣除政治点，仍需对方答复。",true,"flag");
        else
        {
            Button(x,798,112,51,"取消",()=>_signing="");
            Button(x+120,798,w-120,51,$"确认发出   −{t.Cost}",Issue,active:true,glyph:"policy");
        }
    }
}
