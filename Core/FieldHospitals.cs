using static IronFront.Core.Catalog;

namespace IronFront.Core;

// Gross losses include everyone removed from the line. Only recoverable
// wounded actually evacuated from a ground engagement enter this register.
public sealed class HomeService
{
    public double Waiting,Registered,Unfit,Admitted,Returned,TrainShare,Settled,Incoming;
    public int TrainDays,HousingDays,RestDays,DrillDays,LabDays;
    public List<CabinetMinute> Minutes=[];
    public List<HospitalIntake> Wards=[];
}

public sealed record HospitalIntake(int Due,double People);

public sealed record MedicalReport(string Tag,double Casualties,double Evacuated,double Waiting,
    double Capacity,int Days,double Admitted,double InCare,double Recovered,double Today,double Unfit,
    double TrainShare,int TrainDays,double Next30,HospitalIntake[] Schedule)
{
    public string Summary=>$"{Tag}    累计陆军损失 {Casualties:N0} 人次    其中后送 {Evacuated:N0}\n"+
        $"待收治 {Waiting:N0}    今日入院 {Admitted:N0} / {Capacity:N0}    在院 {InCare:N0}    疗程 {Days} 天\n"+
        $"累计康复 {Recovered:N0}    今日康复 {Today:N0}    30 天内出院 {Next30:N0}    不适合归队 {Unfit:N0}";
}

public sealed partial class Simulation
{
    private static int Convalescence(Country c)=>
        42-(c.Has("medic")?7:0)-(c.Has("antibiotics")?7:0);

    private static double HospitalCapacity(Country c)
    {
        double baseCare=6+c.Population*.0000013+1.6*c.Factories;
        return Math.Max(1,Math.Floor(baseCare*Limit(c.IndustryHealth,.28,1)*(1-.55*c.VictoryLoss)*
            (c.Has("medic")?1.21:1)*(c.Has("antibiotics")?1.14:1)));
    }

    public MedicalReport Hospitals(Country c)
    {
        var h=c.Home;
        return new(c.Tag,c.Losses,h.Registered,h.Waiting,HospitalCapacity(c)*(h.TrainShare>0 || h.TrainDays>0?3:1),
            Convalescence(c),h.Admitted,h.Wards.Sum(w=>w.People),c.Recovered,h.Returned,h.Unfit,h.TrainShare,h.TrainDays,
            h.Wards.Where(w=>w.Due<=D+30).Sum(w=>w.People),[..h.Wards]);
    }

    // Pocket rations alone cannot transport a casualty. The last successful
    // delivery and today's open route are both required. POWs, sinking ships
    // and missing men on retreat never pass through this path.
    private void EvacuateWounded(Country c,Army u,double lost)
    {
        if(lost<=0 || u.Issued<=.12 || u.Afloat || !CanSupply(c,u.At))return;
        double covered=Limit((u.Issued-.12)/.88);
        double patients=lost*covered*.235;
        c.Home.Registered+=patients;
        c.Home.Waiting+=patients;
        if(Hour!=0)c.Home.Incoming+=patients;
    }

    private void HospitalDay(Country c)
    {
        var h=c.Home;
        h.Admitted=h.Returned=0;
        if(h.TrainShare>0){h.TrainShare=0;CargoChanged(c);}
        while(h.Wards.Count>0 && h.Wards[0].Due<=D)
        {
            h.Returned+=h.Wards[0].People;h.Wards.RemoveAt(0);
        }
        if(h.Returned>0)
        {
            // Reduced conscription can require discharge, just as when a
            // training order is cancelled. Never erase the casualty record.
            ReleasePersonnel(c,h.Returned);c.Recovered+=h.Returned;
            if(c.Tag==S.Player && h.Returned>=100 && Mark("wards/"+c.Tag,60))
                Report("discharge",c.Tag,at:c.GovernmentAt,note:$"今日康复 {h.Returned:N0} 人，累计康复 {c.Recovered:N0} 人次。");
        }
        // Returns received between midnights are still on their first
        // evacuation leg. Admit only the patients already waiting at dawn.
        h.Waiting=Math.Max(0,h.Waiting-h.Incoming);
        if(h.Waiting>0)
        {
            double beds=HospitalCapacity(c);
            h.Admitted=Math.Min(h.Waiting,beds*(h.TrainDays>0?3:1));
            if(h.Admitted>beds)
            {
                // Only extra patients draw on priority train paths. Trucks
                // and sea lift do not lose any capacity to this allocation.
                h.TrainShare=.12*(h.Admitted-beds)/(2*beds);CargoChanged(c);
            }
            h.Waiting-=h.Admitted;
            double disabled=h.Waiting<.01?h.Waiting:h.Waiting*.026;
            h.Waiting-=disabled;h.Unfit+=disabled;
            // New medical technology can shorten the recovery time of new
            // admissions. Existing wards keep the date they were promised.
            int due=D+Convalescence(c);
            int pos=h.Wards.FindIndex(w=>w.Due>=due);
            if(pos<0)h.Wards.Add(new(due,h.Admitted));
            else if(h.Wards[pos].Due==due)h.Wards[pos]=new(due,h.Wards[pos].People+h.Admitted);
            else h.Wards.Insert(pos,new(due,h.Admitted));
        }
        h.Waiting+=h.Incoming;h.Incoming=0;
        if(h.TrainDays>0)h.TrainDays--;
    }
}
