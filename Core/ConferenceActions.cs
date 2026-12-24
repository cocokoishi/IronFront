using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    private void Cede(Country recipient,Country prior,int[] land,int unrest,string topic)
    {
        var result=Reassign(recipient,land,true);
        if(!result.Ok)throw new InvalidOperationException(result.Message);
        prior.Stability=Limit(prior.Stability-unrest,5,100);
        prior.Support=Limit(prior.Support+unrest*.7,0,100);
        prior.Trust[recipient.Tag]=Math.Min(-42,prior.Opinion(recipient.Tag));
        prior.Cooldown[recipient.Tag]=D+365;
        recipient.Stability=Limit(recipient.Stability+2,0,100);
        S.Tension=Limit(S.Tension+unrest*.45,0,100);
        int at=land.FirstOrDefault(i=>Map[i].IsHub,land[0]);
        var towns=land.Where(i=>Map[i].IsHub).OrderByDescending(i=>Map[i].Value).Select(At).ToArray();
        string handover=towns.Length==0?"":$"交接范围包括{string.Join("、",towns.Take(3))}"+
            (towns.Length>3?$"等 {towns.Length} 座城镇。":"。");
        Report(topic,recipient.Tag,prior.Tag,at,handover,land.Length.ToString());
        DisputePaid(recipient,prior);
    }

    private void Perform(Negotiation t,DiplomaticNote n,bool accepted)
    {
        if(SinoJapaneseIssue(t.Key)){SinoJapaneseAction(t,n,accepted);return;}
        var a=C(t.From);var b=C(t.To);
        var ger=C("GER");var ita=C("ITA");var gre=C("GRE");
        if(!accepted)
        {
            if(!t.Internal)
            {
                b.Support=Limit(b.Support+4,0,100);b.Readiness=Limit(b.Readiness+.04);
                a.Trust[t.To]=Limit(a.Opinion(t.To)-12,-100,100);
                b.Trust[t.From]=Limit(b.Opinion(t.From)-10,-100,100);
            }
            if(CentralIssue(t.Key) && CentralRefusal(t))return;
            if(t.Key=="regency")a.Stability=Limit(a.Stability-4,5,100);
            Report(t.Internal?"reserved":"nonassent",t.To,t.Internal?"":t.From,n.At,t.Refuse+"。",t.Title);
            return;
        }
        if(!t.Internal)
        {
            a.Trust[t.To]=Limit(a.Opinion(t.To)+10,-100,100);
            b.Trust[t.From]=Limit(b.Opinion(t.From)+7,-100,100);
        }
        if(CentralIssue(t.Key)){CentralSettlement(t,n);return;}
        if(BalticIssue(t.Key)){BalticSettlement(t,n);return;}
        if(NordicIssue(t.Key)){NordicSettlement(t,n);return;}
        if(AdriaticIssue(t.Key)){AdriaticSettlement(t,n);return;}
        if(NileIssue(t.Key)){NileSettlement(t,n);return;}
        if(IndochinaIssue(t.Key)){IndochinaSettlement(t,n);return;}
        switch(t.Key)
        {
            case "armistice":PartitionFrance();break;
            case "levies":ReuniteFrance();break;
            case "anton":OccupySouth();break;
            case "tirana":
                b.Overlord=a.Tag;b.Autonomy=29;b.Stability=Limit(b.Stability-15,5,100);
                BaseRight("ITA","ALB","GRE");S.Tension=Limit(S.Tension+5,0,100);
                Report("tirana",t.From,t.To,n.At);break;
            case "adriatic":OpenWar(a,C("ALB"),"阿尔巴尼亚拒绝意大利的控制要求",true);break;
            case "steel":
                Cooperation(t.From,t.To);Report("steel",t.From,t.To,n.At);break;
            case "intervention":
                foreach(var enemy in new[]{C("FRA"),C("ENG")})
                    if(ger.Hostile(enemy.Tag) && MayFight(a,enemy))OpenWar(a,enemy,"争夺地中海的战略主动权",true);
                break;
            case "bessarabia":Cede(a,b,n.Parcels,9,t.Key);break;
            case "transylvania":case "dobruja":
                Cede(a,b,n.Parcels,t.Key=="transylvania"?10:4,t.Key);
                a.Trust["GER"]=Limit(a.Opinion("GER")+25,-100,100);break;
            case "mission":
                Assure("GER","ROM");BaseRight("GER","ROM");
                Report("oilmission",t.To,t.From,975,amount:$"{Accessible(975).Oil:0.#}");break;
            case "budapest":case "bucharest":
                Cooperation(t.From,t.To);
                if(t.To=="HUN")BaseRight("GER","HUN","YUG");
                Report(t.Key,t.To,t.From,n.At);break;
            case "athens":
                BaseRight("ITA","GRE");b.Stability=Limit(b.Stability-12,5,100);
                Report("athens",t.From,t.To,n.At);break;
            case "epirus":OpenWar(a,gre,"希腊拒绝意大利的驻军要求",true);break;
            case "aegean":
                Assure("ENG","GRE");BaseRight("ENG","GRE","ITA");
                if(ger.Active)BaseRight("ENG","GRE","GER");
                Report("aegean",t.From,t.To,n.At);break;
            case "sofia":
                Cooperation(t.From,t.To);BaseRight("GER","BUL","GRE");BaseRight("GER","BUL","YUG");
                Report("sofia",t.To,t.From,n.At);break;
            case "belgrade":
                // Political adherence only. No map access and no common war.
                S.Agreements.Add(new Relation{A=t.From,B=t.To,Kind="pact",Start=D,Until=D+540});
                b.Stability=Limit(b.Stability-14,5,100);
                b.Support=Limit(b.Support+5,0,100);
                Report("belgrade",t.To,t.From,n.At);break;
            case "regency":
                var treaty=Note("belgrade")!;
                S.Agreements.RemoveAll(r=>r.Kind=="pact" && r.Matches("GER","YUG") && r.Start==treaty.Closed);
                a.Government="军政";a.Stability=Limit(a.Stability-9,5,100);a.Support=Limit(a.Support+13,0,100);
                a.Readiness=Limit(a.Readiness+.09);a.Trust["GER"]=-68;ger.Trust["YUG"]=-80;
                a.Trust["ENG"]=Limit(a.Opinion("ENG")+30,-100,100);
                Report("regency","YUG","GER",989);break;
            case "danube":OpenWar(a,C("YUG"),"南斯拉夫的合作安排破裂，德国试图强行控制南翼",true);break;
            case "marita":OpenWar(a,gre,"解除爱琴海方向对轴心国南翼的威胁",true);break;
            case "romrecall":case "hunentry":
                OpenWar(a,C("SOV"),t.Key=="romrecall"?"争夺普鲁特河以东失地":"响应东线动员",true);break;
            case "sovpressure":
                OpenWar(a,C("ROM"),"比萨拉比亚交涉决裂",true);
                if(Conflict("SOV","ROM") is {} war)war.Type="limited";break;
            case "zagreb":BalkanOccupation();break;
            case "thrace":OccupationSector(ger,a,n.Parcels);break;
            default:throw new InvalidOperationException(t.Key);
        }
    }

    private void RegionalOperations()
    {
        // Stage the same armies available to players. A base grants permission,
        // no instant concentration, extra divisions, fuel or railway capacity.
        var ger=C("GER");var ita=C("ITA");var sov=C("SOV");
        void Prepare(Country side,Country target,string bill,double share)
        {
            bool relief=bill is "backa" or "ljubljana";
            if(!AI(side) || Settled(bill) || Note(bill) is {Pending:false} || !MayFight(side,target) && !relief ||
               side.VictoryLoss>.15 || side.Fatigue>=60 || !Mark("assembly/"+bill,21))return;
            var line=ContactLine(side,target).Where(e=>CanSupply(side,e.From)).ToList();
            var (inPlace,minimum)=OnApproach(side,target);
            if(relief)minimum=PartnerQuota(side);
            if(inPlace>=minimum)
            {
                S.Timers["reserved/"+side.Tag+"/"+target.Tag]=D;
                return;
            }
            int moving=side.Armies.Where(u=>u.Order=="auto" && u.Theatre==target.Tag && u.To!=0 && u.Front>0 &&
                line.Any(e=>Distance(u.Front,e.From)<100)).Sum(u=>u.Divisions);
            if(inPlace+moving>=minimum+2)return;
            if(line.Count==0)return;
            S.Timers["reserved/"+side.Tag+"/"+target.Tag]=D;
            StageReserves(side,target,line,share);
            var (count,need)=OnApproach(side,target);
            if(count<need && AI(target) && !target.AtWar && line.Any(e=>InSight(target,side,e.From)))
                StageReserves(target,side,line.Select(e=>new Edge(e.To,e.From)).ToList(),.45);
        }
        BalticDetachments();
        if(Declined("belts"))Prepare(ger,C("DEN"),"jutland",.1);
        if(Declined("sudeten") || Declined("prague"))Prepare(ger,C("CZE"),"green",.35);
        if(Declined("athens") && AlbanianFoothold())Prepare(ita,C("GRE"),"epirus",.34);
        if(Declined("bessarabia") && !sov.Hostile("GER"))Prepare(sov,C("ROM"),"sovpressure",.14);
        if(SouthAlarm())Prepare(ger,C("YUG"),"danube",.26);
        if(SouthernIntervention(ita))Prepare(ita,C("YUG"),"ljubljana",.14);
        if(SouthernIntervention(C("HUN")))Prepare(C("HUN"),C("YUG"),"backa",.26);
        if(GreekFront() && SouthernAccess() && (!SouthAlarm() || Settled("danube")))
            Prepare(ger,C("GRE"),"marita",.19);
    }
}
