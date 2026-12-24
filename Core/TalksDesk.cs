using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Desk
{
    private Reply TalkFiles()
    {
        string topic=Key(1);
        if(Simulation.Negotiations.TryGetValue(topic,out var t))
        {
            var v=Game.ReadConference(t.Key);var n=v.Note;
            string owner=t.Internal?Name(t.From):Name(t.From)+" → "+Name(t.To);
            string outcome=n==null?v.Available?$"用 negotiate {t.Key} 提交":v.Block:
                n.Pending?$"截止 {Format(n.Due,n.DueHour)}"+(n.Notice>0?" · 议题 #"+n.Notice:""):
                $"{Format(n.Closed,n.ClosedHour)}  {n.Outcome}";
            return Reply.Yes($"{t.Key}   {t.Title}   {owner}   {v.State}   发起费用 {t.Cost} 政治点\n"+
                $"{t.Text}\n{v.Evidence}\nA  {t.Sign}   B  {t.Refuse}\n{outcome}"+
                (v.Parcels.Length>0?$"\n涉及 {v.Parcels.Length} 格  "+string.Join(" ",v.Parcels.Take(12).Select(i=>"#"+i)):""),v);
        }
        bool history=topic=="history";
        string tag=history?Arg(2).ToUpperInvariant():topic=="all"?"":topic==""?S.Player:Arg(1).ToUpperInvariant();
        if(tag!="" && !S.Countries.ContainsKey(tag))return Reply.No("用 talks [国家代码|议题代码|all|history] 查看交涉");
        var files=Game.ReadConferences(tag,history)
            .OrderByDescending(x=>history?x.Note?.Closed:x.Note?.Pending==true?2:x.Available?1:0).ToArray();
        string Line(ConferenceView x)
        {
            var t=x.Terms;var n=x.Note;
            string cause=x.PublicOnly && n==null?"":history?$"{Format(n!.Closed,n.ClosedHour)}  {n.Outcome}":
                n is {Pending:true}?"截止 "+Format(n.Due,n.DueHour):x.Available?t.Cost+" 政治点":x.Block;
            return $"{t.Key}   {t.From}"+(t.Internal?"":" → "+t.To)+$"   {t.Title}   {x.State}   {cause}";
        }
        return Reply.Yes(files.Length==0?"暂无相关交涉记录":string.Join("\n",files.Select(Line)),files);
    }
}
