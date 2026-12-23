using System.Text.Json.Serialization;
using static IronFront.Core.Catalog;
namespace IronFront.Core;

// A saved formation is a value object. Changing the designer draft cannot
// change the equipment escrow of trainees, deployed units or past reports.
public sealed record DivisionDesign(string Id,string Name,int Infantry,int Artillery,int Armor,int Motor,int Marine,int Support)
{
    public const int Engineers=1,Medical=2,Supply=4,Signals=8,Antitank=16;
    public static readonly string[] SupportCodes=["engineer","medic","logistics","radio","antitank"];
    public static readonly string[] SupportNames=["工兵连","野战医院","后勤连","通信连","反坦克连"];
    public static readonly string[] BattalionNames=["步兵营","炮兵营","装甲营","摩托化营","海军陆战营"];
    public static readonly string[] BattalionTech=["","artillery","armor","machine","landing"];
    public bool Includes(int bit)=>(Support&bit)!=0;
    public int Count(int index)=>index switch {0=>Infantry,1=>Artillery,2=>Armor,3=>Motor,4=>Marine,_=>0};
    [JsonIgnore] public int Battalions=>Infantry+Artillery+Armor+Motor+Marine;
    [JsonIgnore] public int Companies=>System.Numerics.BitOperations.PopCount((uint)Support);
    [JsonIgnore] public bool Valid=>Name.Length is >=1 and <=18 && !Name.Any(char.IsControl) &&
        Infantry is >=0 and <=15 && Artillery is >=0 and <=5 && Armor is >=0 and <=12 &&
        Motor is >=0 and <=15 && Marine is >=0 and <=15 && Battalions is >=4 and <=15 &&
        Artillery*2<=Battalions && Support is >=0 and <32 && Companies<=3;
    [JsonIgnore] public string Type=>Armor*3>=Battalions?"armor":Marine*2>=Battalions?"marines":
        Motor*2>=Battalions?"motor":"infantry";
    [JsonIgnore] public int Men=>950+Infantry*1450+Artillery*700+Armor*860+Motor*1250+Marine*1360+Companies*340;
    [JsonIgnore] public int Width=>2*Battalions+Artillery+Armor;
    [JsonIgnore] public int Xp=>3+Companies+(Armor>0 && Motor>0?1:0);
    [JsonIgnore] public double MedicalFactor=>Includes(Medical)?.78:1;
    [JsonIgnore] public double Cargo=>Math.Clamp((.3+.078*Battalions+.081*Artillery+.124*Armor+.043*Motor)*
        (Includes(Supply)?.78:1),.55,2.85);
    [JsonIgnore] public DivisionSpec Model=>new(400*Infantry+615*Artillery+115*Armor+310*Motor+411*Marine+
        Companies*122+(Includes(Antitank)?340:0),43*Armor,
        Infantry*6+Artillery*26+Armor*29+Motor*36+Marine*9+Companies*15+(Includes(Supply)?33:0),
        48+4*Battalions+2*Artillery+6*Armor+4*Motor+6*Marine+5*Companies,"");

    [JsonIgnore] public EquipmentProfile Profile=>new(Width,
        Infantry*1.90+Artillery*4.14+Armor*2.53+Motor*2.20+Marine*2.07,
        Infantry*.34+Artillery*1.35+Armor*3.98+Motor*.53+Marine*.42+(Includes(Antitank)?6:0),
        Infantry*2.57+Artillery*1.15+Armor*1.56+Motor*2.08+Marine*2.49+(Includes(Engineers)?3.5:0),
        Infantry*.98+Artillery*1.14+Armor*5.35+Motor*1.84+Marine*1.52+(Includes(Signals)?2.7:0),
        Limit((Infantry*.04+Artillery*.07+Armor*.94+Motor*.18+Marine*.06)/Math.Max(1,Battalions),0,.91),
        Armor>0?15+41*Armor/(double)Math.Max(1,Battalions):Motor>0?5:1,
        8+Math.Min(29,Armor*7)+Math.Min(10,Artillery*3)+(Includes(Antitank)?31:0));

    public string[] Missing(Country c)
    {
        var missing=new List<string>();
        for(int i=1;i<BattalionTech.Length;i++)
            if(Count(i)>0 && !c.Has(BattalionTech[i]))missing.Add(BattalionTech[i]);
        for(int i=0;i<SupportCodes.Length;i++)
            if(Includes(1<<i) && !c.Has(SupportCodes[i]))missing.Add(SupportCodes[i]);
        return missing.ToArray();
    }
}

public sealed partial class Simulation
{
    public Result Register(Country c,DivisionDesign draft)
    {
        if(!draft.Valid)return Result.No("师须由 4 至 15 个营组成，炮兵最多占一半，支援连上限 3 个");
        string[] needs=draft.Missing(c);
        if(needs.Length!=0)return Result.No("缺少科技 · "+string.Join("、",needs.Select(n=>Techs[n].Name)));
        if(!c.Active || c.Designs.Count>=32 || c.Designs.Any(d=>d.Name==draft.Name))
            return Result.No("编制名称重复或已达到 32 套编制的上限");
        if(c.Experience<draft.Xp)return Result.No($"定稿需要 {draft.Xp} 陆军经验");
        var design=draft with{Id="d"+c.NextDesign++};
        c.Experience-=draft.Xp;c.Designs.Add(design);
        return Result.Yes($"{design.Id}  {draft.Name} · 每师 {draft.Men:N0} 人，正面 {draft.Width}");
    }
    public Result ArchiveTemplate(Country c,string key)
    {
        if(c.Designs.RemoveAll(d=>d.Id==key)==0)return Result.No("仅能删除自己的编制方案");
        return Result.Yes("已移除方案，现役部队和已开训队列保留原编制");
    }

    public Result ConvertDivisions(Country c,int[] selection,string code)
    {
        var design=c.Designs.Find(d=>d.Id==code);
        if(design==null && !Divisions.ContainsKey(code))return Result.No("请先选定有效的目标编制");
        var role=design?.Type??code;
        var model=design?.Model??Divisions[role];
        if(model.Requires!="" && !c.Has(model.Requires) || design!=null && design.Missing(c).Length>0)
            return Result.No("目标编制尚未解锁");
        var group=c.Armies.Where(u=>selection.Contains(u.Id)).ToArray();
        if(group.Length==0 || group.Length!=selection.Distinct().Count())return Result.No("请选择本国部队");
        if(group.Any(u=>InAction(u.Id) || Pinned(u.At) || u.RestUntil>D || u.To>0 || u.Route.Count>0 ||
            Controller(u.At)!=c || u.FieldPlan!=0 || u.Host!="" || u.Order is not ("hold" or "auto") ||
            SupplyAt(c,u.At)<.58))
            return Result.No("改编要求驻于本国控制地块、补给至少 58%、没有在执行的行军、战斗或战役计划");
        if(group.Any(u=>u.Design==design && u.Type==role))return Result.No("选中部队已有相同编制");
        int count=group.Sum(u=>u.Divisions);
        double men=count*(design?.Men??Army.Size(role))-group.Sum(u=>u.Men);
        double guns=count*model.Guns-group.Sum(u=>u.Divisions*u.Needs.Guns*u.Rifles);
        double tanks=count*model.Tanks-group.Sum(u=>u.Divisions*u.Needs.Tanks*u.ArmorFleet);
        double trucks=count*model.Trucks-group.Sum(u=>u.Divisions*u.Needs.Trucks*u.MotorPool);
        if(c.Reserves<men || c.Guns<guns || c.Tanks<tanks || c.Trucks<trucks)
            return Result.No($"改编尚缺人员 {Math.Max(0,men-c.Reserves):N0}、步兵装备 {Math.Max(0,guns-c.Guns):N0}、坦克 {Math.Max(0,tanks-c.Tanks):N0}、车辆 {Math.Max(0,trucks-c.Trucks):N0}");
        ReleasePersonnel(c,-men);c.Mobilized=Math.Max(0,c.Mobilized+men);
        c.Guns-=guns;c.Tanks-=tanks;c.Trucks-=trucks;
        foreach(var unit in group)
        {
            ResetOrder(unit);
            double stored=unit.Stocks*unit.Demand;
            unit.Order="hold";unit.Type=role;unit.Design=design;
            unit.Stocks=Math.Min(StorageLimit(c,unit),stored/unit.Demand);
            unit.Strength=unit.Rifles=unit.ArmorFleet=unit.MotorPool=1;
            unit.Prepared=unit.Dig=0;unit.Org=Math.Min(.3,unit.Org);
            unit.Experience*=.84;unit.RestUntil=D+Math.Max(12,model.Days/5);
        }
        CargoChanged(c);
        return Result.Yes($"改编 {count} 个师，整训至 {Format(group[0].RestUntil)}");
    }
}

public sealed partial class Desk
{
    private Reply DesignDesk(string verb)
    {
        if(verb=="refit")return Game.ConvertDivisions(Me,ListOfUnits(1),Key(2));
        if(verb=="retiretemplate")return Game.ArchiveTemplate(Me,Key(1));
        if(verb=="designs")
        {
            var c=NationAt(1,Game.Player);
            var all=c.Designs.Select(d=>new {d.Id,d.Name,d.Type,d.Men,d.Width,d.Model,d.Cargo,
                template=d,stats=Game.Characteristics(c,d.Type,d)}).ToArray();
            return Reply.Yes(all.Length==0?"尚未保存自定义编制":string.Join("\n",all.Select(m=>
                $"{m.Id}  {m.Name}   {m.Men:N0} 人    正面 {m.Width}    {m.Model.Days} 天")),all);
        }
        int mask=0;
        foreach(string key in Key(7).Split(',',StringSplitOptions.RemoveEmptyEntries))
        {
            int i=Array.IndexOf(DivisionDesign.SupportCodes,key);
            if(i<0 || (mask&(1<<i))!=0)return Reply.No("支援连名称重复或无效，可用 "+string.Join(' ',DivisionDesign.SupportCodes));
            mask|=1<<i;
        }
        var design=new DivisionDesign("",Arg(1).Trim(),Number(2,0,15),Number(3,0,5),Number(4,0,12),
            Number(5,0,15),Number(6,0,15),mask);
        if(!design.Valid)return Reply.No("需要名称和 4 至 15 个营，炮兵最多占一半，支援连上限 3 个");
        if(verb=="design")
        {
            var result=Game.Register(Me,design);
            if(!result.Ok)return result;
            design=Me.Designs.Last();
        }
        var stats=Game.Characteristics(Me,design.Type,design);
        var needs=design.Model;var missing=design.Missing(Me);
        return Reply.Yes($"{design.Id}  {design.Name}    宽度 {design.Width}   软攻 {stats.Soft:0.0}   硬攻 {stats.Hard:0.0}   防御 {stats.Guard:0.0}   突破 {stats.Breakthrough:0.0}\n"+
            $"{design.Men:N0} 人   装备 {needs.Guns}   坦克 {needs.Tanks}   车辆 {needs.Trucks}   训练 {needs.Days} 天"+
            (missing.Length==0?"":"\n缺少科技 "+string.Join(' ',missing)),
            new{design.Id,design,design.Type,design.Men,design.Xp,design.Cargo,needs,missing,stats});
    }
}
