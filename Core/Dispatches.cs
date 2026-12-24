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
            int reports=0,first=D;
            double lost=0;
            foreach(var hit in S.MerchantLosses)
            {
                if(hit.Flag!=r.Flag || hit.Zone!=r.Zone || hit.Raider!=r.Raider)continue;
                first=Math.Min(first,hit.Day);
                lost+=hit.Sunk;reports++;
            }
            if(lost<15 || reports<2)continue;
            S.Timers[key]=D;
            var notice=Report("convoyloss",r.Raider,r.Flag,amount:MaritimeName(r.Zone),zone:r.Zone,
                note:$"自 {Format(first)} 以来，{Name(r.Flag)}在这片海域的运输船损失累计约 {lost:0} 艘。");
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
            if(!Ready(key,90))continue;
            int first=D,flights=0;
            double cost=0,ours=0,theirs=0;
            for(int j=S.Strikes.Count-1;j>=0;j--)
            {
                var f=S.Strikes[j];
                if(D-f.Day>=7)break;
                if(f.Kind=="recon" || f.Defense<=0 || f.Attack<=0 ||
                    !(f.Side==r.Side && f.Target==r.Target || f.Side==r.Target && f.Target==r.Side) ||
                    Distance(f.At,r.At)>150)continue;
                first=f.Day;flights++;
                cost+=f.Lost+f.Intercepted;
                ours+=f.Side==r.Side?f.Lost:f.Intercepted;
                theirs+=f.Side==r.Side?f.Intercepted:f.Lost;
            }
            bool major=r.Lost+r.Intercepted>=30 && Math.Min(r.Attack,r.Defense)>20;
            if(!major && (cost<65 || Math.Min(ours,theirs)<5))continue;
            S.Timers[key]=D;
            string span=first==D?"本日":$"自 {Format(first)} 以来";
            var front=Report("airbattle",r.Side,r.Target,r.At,
                $"{span}，双方在这一带的空中作战共损失约 {cost:0} 架飞机，其中{a.Name}损失约 {ours:0} 架，{b.Name}损失约 {theirs:0} 架。");
            front.Evidence=$"航空战报   {flights} 份    {Format(first)} 至 {Today}    {DispatchPlace(r.At)}周边";
        }
    }
}
