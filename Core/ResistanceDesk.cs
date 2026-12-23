using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed record ResistanceFile(string Tag,string Invader,int Since,int Actions,int LastAt,int LastAction,
    int? People,int? Arms,int? Organization,int? Delivered,int Seat,bool Occupier,
    AirliftOffer? Drop,ReturnMandate? Restore,SupplyFlight? EnRoute)
{
    public bool Ready=>Drop?.Available==true || Restore?.Available==true;
    public string Status=>EnRoute!=null?"空运中":Occupier?"本方管区":Restore?.Available==true?"可交还":
        Drop?.Available==true?"可空运":Actions>0?"活动中":"联络中";
    public string Activity=>Actions==0?"尚无行动记录":$"{Actions} 次 · 最近 {Map[LastAt].Name}  {Format(LastAction)}";
    public string Stock=>People==null?"当地人员与物资尚无法核实":$"人员 {People:N0}  装备 {Arms:N0}  协调度 {Organization}%";
    public string Transport=>EnRoute is {} f?$"{Map[f.From].Name}起飞，预计 {Format(f.Return)} 返航":
        Drop is {Available:true,Flight:{} p}?$"{Map[p.From].Name} · {p.Planes} 架 · {p.Fuel} 燃料 · {p.Cargo} 装备":
        Drop?.Block??"未申请空运";
}

public sealed partial class Simulation
{
    // An occupying command can read the incident log but not a concealed
    // cache, a donor's airfield or the coordinates of a planned drop.
    public ResistanceFile[] ResistanceFiles(string filter="")
    {
        var player=Player;
        var files=new List<ResistanceFile>();
        foreach(var m in S.Resistance.Values)
        {
            if(filter!="" && m.Home!=filter)continue;
            var capital=Capitals.GetValueOrDefault(m.Home);
            if(capital==0 || C(m.Home).Active)continue;
            bool occupier=player!=null && OccupationalAuthority(m,player);
            bool backing=player!=null && AgainstOccupation(player,m);
            bool open=player==null || !S.Fog || player.Tag==m.Sponsor || player.Tag==m.Home;
            bool held=player!=null && Controller(capital)==player && R(capital).Owner==m.Home;
            if(!open && !held && !occupier && !backing && m.Actions==0)continue;
            var sortie=player==null?Active.FirstOrDefault(c=>c.Drop?.Home==m.Home)?.Drop:
                player.Drop?.Home==m.Home?player.Drop:null;
            var drop=backing?PlanDrop(player!,m.Home):null;
            var review=held && !occupier?Recovery(player!,m.Home):null;
            files.Add(new(m.Home,m.Invader,m.Formed,m.Actions,m.LastAt,m.LastAction,
                open?m.People:null,open?m.Weapons:null,open?(int)Math.Round(m.Organization):null,
                open?m.Received:null,capital,occupier,drop,review,sortie));
        }
        return files.OrderByDescending(r=>r.EnRoute!=null).ThenByDescending(r=>r.Restore?.Available==true)
            .ThenByDescending(r=>r.Ready).ThenByDescending(r=>r.Occupier)
            .ThenByDescending(r=>r.LastAction).ThenBy(r=>r.Tag,StringComparer.Ordinal).ToArray();
    }
}

public sealed partial class Desk
{
    private Reply ResistanceDesk(string verb)
    {
        if(_args.Length>2)return Reply.No("每次请选择一个政权");
        if(verb=="airdrop")return Game.SupportResistance(Me,NationAt(1).Tag);
        if(verb=="restoregov")return Game.RestoreGovernment(Me,NationAt(1).Tag);
        var files=Game.ResistanceFiles(_args.Length==1?"":NationAt(1).Tag);
        if(files.Length==0)return Reply.Yes("尚无可查阅的占领区抵抗记录",files);
        return Reply.Yes(string.Join("\n",files.Select(r=>r.Tag+"  "+Name(r.Tag)+" · "+r.Status+"  "+r.Activity+
            (files.Length==1?"\n"+r.Stock:"")+(r.Drop!=null || r.EnRoute!=null?"\n"+r.Transport:"")+
            (r.Restore is {} offer?"\n"+(offer.Available?$"restoregov {r.Tag}  可交还 {offer.Territory.Length} 格，编入 {offer.Soldiers:N0} 人":offer.Block):""))),files);
    }
}
