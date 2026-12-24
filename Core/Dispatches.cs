using static IronFront.Core.Catalog;
namespace IronFront.Core;

// The same observations supply the chart, CLI and dated public reports.
// Losses are recorded as modelled ship equivalents and rounded only in print.
public readonly record struct MerchantLoss(int Day,int Zone,string Raider,string Flag,double Sunk);

public sealed partial class Simulation
{
    public IEnumerable<MerchantLoss> LossesAtSea(int zone)=>S.MerchantLosses.Where(r=>r.Zone==zone &&
        D-r.Day<90 && (Player==null || !S.Fog || r.Flag==S.Player || r.Raider==S.Player));

    private void ReviewShipping()
    {
        S.MerchantLosses.RemoveAll(r=>D-r.Day>=90);
        for(int i=S.MerchantLosses.Count-1;i>=0;i--)
        {
            var r=S.MerchantLosses[i];
            if(r.Day!=D)break;
            string key="convoyloss/"+r.Zone+"/"+r.Flag;
            if(!Ready(key,90))continue;
            var war=Conflict(r.Raider,r.Flag);
            int reports=0,first=D;
            double lost=0;
            foreach(var hit in S.MerchantLosses)
            {
                if(hit.Flag!=r.Flag || hit.Zone!=r.Zone || hit.Raider!=r.Raider ||
                    war!=null && hit.Day<war.Start)continue;
                first=Math.Min(first,hit.Day);
                lost+=hit.Sunk;reports++;
            }
            if(lost<15 || reports<2)continue;
            // A continuing campaign is not a fresh catastrophe every
            // quarter. Reopen the story only at twice the reported scale.
            int conflict=war?.Id??0;
            var prior=S.News.FindLast(n=>n.Topic=="convoyloss" && n.Actor==r.Raider &&
                n.Other==r.Flag && n.Zone==r.Zone && n.Conflict==conflict);
            if(prior!=null && lost<2*prior.ShipsLost)continue;
            S.Timers[key]=D;
            var notice=Report("convoyloss",r.Raider,r.Flag,amount:MaritimeName(r.Zone),zone:r.Zone,
                note:$"自 {Format(first)} 以来，{Name(r.Flag)}在这片海域的运输船损失累计约 {lost:0} 艘。");
            notice.ShipsLost=(int)Math.Round(lost);notice.Conflict=conflict;
            if(prior!=null)notice.Title=$"{Name(r.Flag)}在{MaritimeName(r.Zone)}的运输船损失加重";
            notice.Evidence=$"船运损失记录   {Oceans.Waters[r.Zone].Code}   {reports} 份    {Format(first)} 至 {Today}";
        }
    }

    private void ReviewAirBattle()
    {
        // Do not combine distant theatres or different opponents. A raid
        // without an airborne defence cannot be reported as an air battle.
        for(int i=S.Strikes.Count-1;i>=0;i--)
        {
            var r=S.Strikes[i];
            if(r.Day!=D)break;
            if(r.Kind=="recon" || r.Lost+r.Intercepted<=0 || r.Attack<=0 || r.Defense<=0)continue;
            var a=C(r.Side);var b=C(r.Target);
            string key=a.Index<b.Index?"airbattle/"+a.Tag+"/"+b.Tag:"airbattle/"+b.Tag+"/"+a.Tag;
            if(!Ready(key,180))continue;
            // The same defenders may face several allies over one city.
            // Keep all the flights in the ledger but do not file separate
            // front pages for each nationality in one local campaign.
            bool recent=false;
            for(int j=S.News.Count-1;j>=0 && D-S.News[j].Day<90;j--)
                if(S.News[j] is {Topic:"airbattle",At:>0} note &&
                    (note.Other==r.Target || note.Actor==r.Target) && Distance(note.At,r.At)<=150)
                { recent=true;break; }
            if(recent)continue;
            var war=Conflict(r.Side,r.Target);
            int first=D,flights=0;
            double cost=0,ours=0,theirs=0;
            for(int j=S.Strikes.Count-1;j>=0;j--)
            {
                var f=S.Strikes[j];
                if(D-f.Day>=7 || war!=null && f.Day<war.Start)break;
                if(f.Kind=="recon" || f.Defense<=0 || f.Attack<=0 ||
                    !(f.Side==r.Side && f.Target==r.Target || f.Side==r.Target && f.Target==r.Side) ||
                    Distance(f.At,r.At)>150)continue;
                first=f.Day;flights++;
                cost+=f.Lost+f.Intercepted;
                ours+=f.Side==r.Side?f.Lost:f.Intercepted;
                theirs+=f.Side==r.Side?f.Intercepted:f.Lost;
            }
            // Neither a small raid nor a routine interception resets the
            // editorial cooldown for a later battle in the same airspace.
            bool major=cost>=125 && Math.Min(r.Attack,r.Defense)>20;
            if(!major && (cost<90 || flights<3 || Math.Min(ours,theirs)<30))continue;
            int conflict=war?.Id??0;
            var prior=S.News.FindLast(n=>n.Topic=="airbattle" && n.Conflict==conflict && n.At>0 &&
                (n.Actor==r.Side && n.Other==r.Target || n.Actor==r.Target && n.Other==r.Side) &&
                Distance(n.At,r.At)<=150);
            if(prior!=null && cost<2*prior.AircraftLost)continue;
            S.Timers[key]=D;
            string span=first==D?"今日":$"自 {Format(first)} 以来";
            int total=(int)Math.Round(cost),left=(int)Math.Round(ours);
            string action=r.Kind=="bomb"?$"{a.Name}的空袭遭到{b.Name}战机拦截。":
                $"{a.Name}和{b.Name}的战机在地面部队上空交锋。";
            var front=Report("airbattle",r.Side,r.Target,r.At,
                action+$"{span}，这一带的空中作战已使双方损失约 {total} 架飞机，其中{a.Name}约 {left} 架，{b.Name}约 {total-left} 架。");
            front.AircraftLost=total;front.Conflict=conflict;
            if(prior!=null)front.Title=$"{DispatchPlace(r.At)}空战升级，双方损失约 {total} 架飞机";
            front.Evidence=$"航空战报   {flights} 份    {Format(first)} 至 {Today}    {DispatchPlace(r.At)}周边";
        }
    }
}
