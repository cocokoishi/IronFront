using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // A field is fit to launch a limited attack only when the column
    // itself is present, sustainable and available. Other parts of the
    // country may still need a general pause.
    public bool FitForSortie(Country c,Army u,string enemy)
    {
        if(u.Theatre!=enemy || InTransit(u) || u.Regrouping(D) || u.Order!="auto" || u.RestUntil>D ||
            Posted(u,D) || u.Org<.56 || u.Strength<.57 || u.Usable<.57 || u.Supply<.59 ||
            u.Issued<.42 && u.Stocks<1.8 || InAction(u.Id) || Pinned(u.At))return false;
        if(!HostileBase(c,C(enemy),u.At))return false;
        foreach(int i in Map[u.At].Adjacent)
            if(Controller(i).Tag==enemy)return true;
        return false;
    }

    private bool LocalInitiative(Country side,Country enemy,List<Edge> edges)
    {
        if(!AI(side) || edges.Count==0 || side.Readiness<.46 || side.Fatigue>84 ||
            side.Supply<.33 || side.VictoryLoss>.26)return false;
        int fit=0;
        foreach(var u in side.Armies)
        {
            if(!FitForSortie(side,u,enemy.Tag))continue;
            fit+=u.Divisions;
            if(fit>=4 || fit>=side.Divisions*.36)return true;
        }
        return false;
    }

    public sealed record SectorPosture(int OnLine,int Fit,int Fatigued,int CutOff,int InTransit,int Holding,
        int Reorganizing,int[] StartingFields,string Assessment);
    public SectorPosture InspectSector(Country side,string enemy)
    {
        var fields=new HashSet<int>();
        var operation=Conflict(side.Tag,enemy)?.For(side.Tag);
        int onLine=0,fit=0,tired=0,isolated=0,moving=0,holding=0,resting=0,assembled=0;
        foreach(var u in side.Armies)
        {
            if(u.Theatre!=enemy)continue;
            if(!u.Afloat && u.Retreat==null && Map[u.At].Adjacent.Any(i=>Controller(i).Tag==enemy))onLine+=u.Divisions;
            if(FitForSortie(side,u,enemy)){fit+=u.Divisions;fields.Add(u.At);}
            if(u.Org<.38)tired+=u.Divisions;
            if(!u.Afloat && u.Retreat==null && !double.IsFinite(TransitKm(side,u.At)))isolated+=u.Divisions;
            if(u.To!=0)moving+=u.Divisions;
            if(Posted(u,D) && u.Duty is "guard" or "bunker" && u.At==u.Post && !InTransit(u))holding+=u.Divisions;
            if(Posted(u,D) && u.Duty=="recover" || u.Regrouping(D))resting+=u.Divisions;
            if(operation is {Active:true,Advancing:false} && Posted(u,D) && u.Duty=="reserve" &&
                !InTransit(u) && (u.At==operation.Staging || Map[operation.Staging].Adjacent.Contains(u.At)))
                assembled+=u.Divisions;
        }
        var edges=ContactLine(side,C(enemy));
        string assessment=edges.Count==0?(holding>0?$"要地驻守 {holding} 师":"无陆上接触"):
            Ordered(side,enemy)?"执行指定攻势":!AI(side)?"等待指挥":
            operation is {Advancing:true}?"沿主攻方向推进":assembled>0?$"集结待命 {assembled} 师":
            onLine==0?"尚未抵达战线":fit==0?"整理与补充前沿":
            side.Posture!="hold"?"评估全线进攻":LocalInitiative(side,C(enemy),edges)?"固守，允许局部反击":"保持阵地";
        return new(onLine,fit,tired,isolated,moving,holding,resting,fields.Order().ToArray(),assessment);
    }
}
