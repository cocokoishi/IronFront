using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    private static bool AdriaticIssue(string key)=>key is "friendship" or "backa" or "ljubljana" or "hellas" or "crete" or "thessaly";

    private Relation? HungarianPledge()
    {
        var file=Note("friendship");
        return file?.State==NoteStatus.Signed?S.Agreements.FirstOrDefault(r=>r.Kind=="pact" &&
            r.Matches("HUN","YUG") && r.Start==file.Closed && r.Until>D):null;
    }
    private bool SouthernIntervention(Country side)
    {
        var germany=C("GER");var yug=C("YUG");
        if(!side.Active || !yug.Active || !germany.Active || !germany.Hostile(yug.Tag) ||
            !Allies(side,germany) || Allies(side,yug) || side.Hostile(yug.Tag) ||
            side.Overlord!="" || side.Guarantees.Contains(yug.Tag) || side.VictoryLoss>.09 ||
            Agreement(side.Tag,"YUG","truce") || !Contact(side,yug))return false;
        if(side.Tag=="ITA")return ItalianReach() && MayFight(side,yug) &&
            (Signed("steel") || side.Hostile("GRE"));
        if(side.Tag!="HUN" || !Signed("budapest") || side.Hostile("ROM") || side.Hostile("SOV"))return false;
        if(MayFight(side,yug))return true;
        // Only the agreement explicitly before this cabinet can be revoked.
        // A player-created pact or a separate ceasefire remains in force.
        return HungarianPledge()!=null && S.Agreements.Count(r=>r.Kind=="pact" && r.Matches("HUN","YUG"))==1 &&
            Lands("GER").Any(i=>Map[i].Tag=="YUG" && R(i).Owner=="YUG");
    }

    private static bool ItalianAdriaticDistrict(Place p)=>p.Hub==996 ||
        p.Hub==992 && p.Latitude<=46.12 ||
        p.Hub==994 && (p.Port || p.Longitude<16.25+(44.2-p.Latitude)*1.02);

    private static bool ThracianDistrict(Place p)=>p.Hub==1004 && p.Longitude<26.02 ||
        p.Hub==999 && p.Longitude>23.86 && p.Latitude>40.63;

    // The harbour at Athens, the northern railway terminus, and the eastern
    // border are strategic. The other areas can be administered by Rome.
    private static bool GermanGreekZone(Place p)=>p.Hub is 999 or 1004 or 1005 ||
        p.Hub==998 && p.Longitude<24.13 || p.Hub==1000 && p.Longitude<24.95;

    private int[] GreekChanges()
    {
        var ger=C("GER");var ita=C("ITA");
        if(!ger.Active || !ita.Active || !Allies(ger,ita) || !MainlandOccupied() ||
            !S.Wars.Any(w=>w.Involves("GER") && w.Involves("GRE")) ||
            !S.Wars.Any(w=>w.Involves("ITA") && w.Involves("GRE")))return [];
        if(Controller(998)!=ita && Controller(998)!=ger)return [];
        return Origins["GRE"].Where(i=>R(i).Owner=="GRE" && !Pinned(i) &&
            Controller(i)==(GermanGreekZone(Map[i])?ita:ger) &&
            !Map[i].Adjacent.Any(j=>Controller(i).Hostile(R(j).Control))).ToArray();
    }

    private NegotiatingPosition AdriaticTerms(Negotiation t)
    {
        var a=C(t.From);var b=C(t.To);var yug=C("YUG");
        switch(t.Key)
        {
            case "thessaly":
                // The Italian push can close every Bulgarian crossing before
                // the German staff has assembled. Ask Rome for access to the
                // *current* front, including positions captured in Greece.
                var h=C("GRE");
                if(!GreekFront() || !Allies(a,b) || !b.Hostile(h.Tag) || !MayFight(a,h) ||
                    LaunchRight(a,b,h) || Agreement(b.Tag,h.Tag,"truce") ||
                    MainlandOccupied() || !Held("ITA",999) && !Held("ITA",993))
                    return new("需要意军仍在希腊作战并掌握萨洛尼卡或斯科普里，德方仍能介入","",999,[]);
                var bases=Border(b,h).Where(e=>Map[e.From].Tag is "GRE" or "ALB" or "YUG" &&
                    Friendly(a,e.From) && double.IsFinite(TransitKm(a,e.From))).Select(e=>e.From).Distinct().ToArray();
                if(bases.Length==0)return new("意军前沿没有可达的补给通路","",999,[]);
                int terminal=Held("ITA",999)?999:993;
                return new("",$"意军掌握 {bases.Length} 处可达的前沿阵地。进攻仍需德军实际集结和内阁授权。",terminal,[]);
            case "crete":return IslandRefuge(a);
            case "friendship":
                bool offer=Signed("budapest") && BalkanPressure() && a.Overlord=="" && b.Overlord=="" &&
                    MayFight(a,b) && !b.AtWar && b.Bloc=="" && !a.Hostile("ROM") && Contact(a,b) &&
                    !Signed("belgrade") && !OnTable("belgrade");
                return new(offer?"":"需要布达佩斯已与柏林合作，且南斯拉夫仍能独立协商边境安全",
                    "本协议会限制匈牙利借道和参战。第三方不能凭原有许可从匈境发动进攻。",997,[]);
            case "ljubljana":case "backa":
                bool italy=t.Key=="ljubljana";
                int at=italy?992:997;
                if(!SouthernIntervention(a))return new("需要德国已与南斯拉夫交战、本国直接接壤且没有其他条约限制","",at,[]);
                var (present,_)=OnApproach(a,yug);
                int need=PartnerQuota(a);
                bool pledge=!italy && HungarianPledge()!=null;
                string evidence=$"边境可战 {present}/{need} 师，本国到货 {a.Supply:P0}。"+
                    (pledge?"解除友好条约另损失 14 稳定度和 8 战争支持度。":"");
                return new(present>=need && Means(a,need)?"":"边境集结或国内准备尚未完成",evidence,at,[],true);
            case "hellas":
                var changes=GreekChanges();
                int berlin=changes.Count(i=>GermanGreekZone(Map[i]));
                return new(changes.Length>0?"":"双方须共同参加希腊战争，占领雅典并有可移交的后方地块",
                    $"预计德方接防 {berlin} 格，意方接防 {changes.Length-berlin} 格。盟军尚在控制的岛屿不在移交范围内。",998,changes);
            default:throw new ArgumentException(t.Key);
        }
    }

    private static int PartnerQuota(Country side)=>Math.Clamp((int)Math.Ceiling(side.Divisions*.21),2,side.Tag=="ITA"?5:4);

    private (bool Yes,string Why) AdriaticChoice(Negotiation t)
    {
        var a=C(t.From);var b=C(t.To);var ger=C("GER");var yug=C("YUG");
        if(t.Key=="crete")
        {
            var sailing=CreteLift(a).Sailing;
            bool safe=sailing is {Issue:"",Danger:<.63} && a.SeaAccess>.32;
            return (safe,safe?"大陆纵深不足，岛上能继续维持指挥":"船队风险过高，暂留大陆");
        }
        if(t.Key=="thessaly")
        {
            bool stretched=b.Rivals.Count>1 || b.Supply<.72 || b.Fatigue>15 || HasStation(C("ENG"),C("GRE"));
            bool open=stretched && b.Opinion(a.Tag)>10 && b.Stability>25 && b.VictoryLoss<.16;
            return (open,open?"多线作战需要盟军增援，意军保留当地指挥权":"罗马决定自行指挥希腊战事，暂不开放前线");
        }
        if(t.Key=="friendship")
        {
            bool agree=b.Opinion(a.Tag)>-56 && !Allies(b,ger) && b.Stability>23;
            return (agree,agree?"关闭北面通道可减轻守军压力":"双边信任不足，或其他军事合作优先");
        }
        if(t.Key=="hellas")
        {
            bool agree=b.Stability>30 && b.SecurityFraction<.26 && b.VictoryLoss<.12 && b.Opinion(a.Tag)>-28;
            return (agree,agree?"分担守备，保留意方到亚得里亚海的通道":"本土安全与现有占领负担不允许继续接防");
        }
        bool pledge=t.Key=="backa" && HungarianPledge()!=null;
        double pressure=EstimatedPower(a,ger)/Math.Max(1,EstimatedPower(a,yug));
        bool opening=!pledge || yug.VictoryLoss>.04 || Lands("GER").Count(i=>Map[i].Tag=="YUG")>=6;
        bool ready=opening && a.Stability>(pledge?49:30) && a.Support>(pledge?45:35) &&
            a.Fatigue<39 && a.Supply>.51 && ger.VictoryLoss<.09 && pressure>1.65;
        return (ready,ready?"盟军已形成压力，本国能保障邻接方向的行动":
            pledge?"撕毁协定可能引发政府危机，战局仍不明朗":"其他战线与本土风险过大");
    }

    private void AdriaticSettlement(Negotiation t,DiplomaticNote n)
    {
        var a=C(t.From);var b=C(t.To);var yug=C("YUG");
        switch(t.Key)
        {
            case "thessaly":
                BaseRight(a.Tag,b.Tag,"GRE");
                Report(t.Key,a.Tag,b.Tag,n.At);break;
            case "crete":EmbarkCabinet(a);break;
            case "friendship":
                S.Agreements.Add(new Relation{A=a.Tag,B=b.Tag,Kind="pact",Start=D,Until=D+540});
                Report(t.Key,a.Tag,b.Tag,997);break;
            case "backa":
                if(HungarianPledge() is {} promise)
                {
                    Cancel(promise);a.Stability=Limit(a.Stability-14,5,100);a.Support=Limit(a.Support-8,0,100);
                    a.Trust["GER"]=Limit(a.Opinion("GER")-12,-100,100);
                    Report("pledgebroken",a.Tag,yug.Tag,a.Capital);
                }
                OpenWar(a,yug,"匈牙利为争夺巴奇卡地区越境参战",true);break;
            case "ljubljana":
                OpenWar(a,yug,"意大利为控制亚得里亚海岸开辟第二战线",true);break;
            case "hellas":
                var west=n.Parcels.Where(i=>!GermanGreekZone(Map[i])).ToArray();
                var east=n.Parcels.Where(i=>GermanGreekZone(Map[i])).ToArray();
                OccupationSector(a,b,west);OccupationSector(b,a,east);
                Report("hellas",a.Tag,b.Tag,998,$"意方接防 {west.Length} 格，德方接防 {east.Length} 格。");break;
        }
    }
}
