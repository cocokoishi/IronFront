using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;
public partial class IronFront
{
    private readonly int[] _lineCounts=new int[5];
    private int _companies;
    private bool _converting;
    private string _pattern="",_retire="";
    private static readonly string[] LineArt=["infantry","artillery","armor","motorpool","landing"];
    private static readonly string[] CompanyArt=["engineer","medic","logistics","radio","antitank"];
    private static readonly string[] CompanyTip=["增加防御，攻击河岸与工事时提高 14%","减少 22% 人员损失","编制补给需求下降 22%","提高突破，进攻协同另加 5.5%","增加对硬火力与穿甲能力"];
    private static readonly DivisionDesign[] Presets=[
        new("","标准步兵师",9,0,0,0,0,0),new("","炮兵加强师",7,2,0,0,0,0),
        new("","装甲突击师",0,0,3,6,0,0),new("","摩托化步兵师",0,0,0,9,0,0),
        new("","海军陆战师",0,0,0,0,9,0)
    ];

    private DivisionDesign DraftDivision()=>new(_pattern,_input.Text.Trim(),_lineCounts[0],_lineCounts[1],_lineCounts[2],_lineCounts[3],_lineCounts[4],_companies);

    private void LoadDesign(DivisionDesign draft)
    {
        _pattern=draft.Id;_input.Text=draft.Name;
        for(int i=0;i<5;i++)_lineCounts[i]=draft.Count(i);
        _companies=draft.Support;_retire="";
        _input.ReleaseFocus();RequestRedraw();
    }
    private void OpenDesigner(bool refit,string key="")
    {
        _converting=refit;
        Modal("designer");
        _input.Position=new(404,119);_input.Size=new(437,45);
        _input.PlaceholderText="输入编制名称";_input.MaxLength=18;_input.Visible=true;
        var draft=Side.Designs.Find(d=>d.Id==key);
        if(draft==null && refit)draft=Side.Designs.FirstOrDefault();
        int sample=key switch {"armor"=>2,"motor"=>3,"marines"=>4,_=>0};
        LoadDesign(draft??Presets[sample]);
    }
    private void SaveDesign()
    {
        var draft=DraftDivision();
        InterruptPlayback();
        var answer=Game.Register(Side,draft);
        Notify(answer.Message,!answer.Ok);
        if(!answer.Ok)return;
        LoadDesign(Side.Designs.Last());
        _modalPage=(Side.Designs.Count-1)/4;
    }
    private void ApplyDesign(DivisionDesign draft)
    {
        if(_converting)
        {
            if(!Send($"refit {Ids} {draft.Id}").Ok)return;
            Close();_tab=2;
        }
        else
        {
            _recruit=draft.Id;Close();Panel("military");_tab=1;
        }
    }

    private void DivisionEditor()
    {
        var c=Side;var draft=DraftDivision();
        var missing=draft.Missing(c);
        bool known=c.Designs.Any(d=>draft==d);
        bool duplicate=c.Designs.Any(d=>d.Name==draft.Name && d!=draft);
        bool can=draft.Valid && !duplicate && missing.Length==0 && c.Experience>=draft.Xp;
        Window(35,23,1530,854,_converting?"改编现役部队":"师编制设计");
        Flag(c.Tag,289,43,49,31);
        LabelAt(359,45,c.Name+"    /    陆军司令部",17,Paper,582,_bold);
        Right(1473,46,$"陆军经验    {c.Experience:0.0}       后备人力    {K(c.Reserves)}",17,Gold,_zh,536);
        Bevel(56,106,313,747,Inset,Line,true);
        Section(Left+42,129,274,"快速草案","5");
        for(int i=0;i<Presets.Length;i++)
        {
            var sample=Presets[i];int y=171+i*55;
            bool hot=HitArea(Rect(71,y,282,50),sample.Name,()=>LoadDesign(sample),"装入草案，不会扣除经验");
            bool selected=sample==draft;
            Bevel(71,y,282,50,selected?Olive:hot?Steel:Gun,selected?Brass:Line);
            ProjectArt(LineArt[i],Rect(78,y+4,42,42));
            LabelAt(131,y+12,sample.Name,16,White,180,_bold);
            Icon("next",333,y+25,14,Brass);
        }
        Section(74,476,275,"保存的方案",$"{c.Designs.Count} / 32");
        _modalPage=Math.Clamp(_modalPage,0,Math.Max(0,(c.Designs.Count-1)/4));
        if(c.Designs.Count==0)
            Para(81,532,262,"完成草案后保存一份方案，便可用于新兵训练或现役部队改编。",16,Muted,5);
        for(int i=0;i<4 && _modalPage*4+i<c.Designs.Count;i++)
        {
            var saved=c.Designs[_modalPage*4+i];int y=523+i*64;
            bool hot=HitArea(Rect(71,y,282,58),"方案 "+saved.Name,()=>LoadDesign(saved),
                "装入已保存的编制。修改后另存为新名称。");
            Bevel(71,y,282,58,saved==draft?Olive:hot?Steel:Gun,saved==draft?Gold:Line);
            LabelAt(84,y+5,saved.Name,17,Paper,251,_bold);
            Small(84,y+31,$"{saved.Id}   ·   {saved.Battalions} 营   ·   {saved.Men:N0} 人",Muted,254);
        }
        Pager(71,798,282,_modalPage,c.Designs.Count,4,v=>_modalPage=v);
        Bevel(385,106,670,747,new Color("1b272a"),Line,true);
        Button(853,120,182,43,"恢复当前草案",()=>LoadDesign(c.Designs.Find(d=>d.Id==_pattern)??
            Presets.FirstOrDefault(d=>d.Name==draft.Name)??Presets[0]),"清除本次未保存的修改",size:16);
        Section(405,190,630,"战斗营",$"{draft.Battalions} / 15 营    ·    正面 {draft.Width}");
        for(int i=0;i<5;i++)BattalionRow(i,draft);
        Section(405,637,630,"支援连",$"{draft.Companies} / 3");
        for(int i=0;i<5;i++)SupportCard(i,draft);
        DivisionReport(draft,known,duplicate,can,missing);
    }

    private void BattalionRow(int i,DivisionDesign draft)
    {
        int y=234+i*77;
        int count=_lineCounts[i];
        int max=i==1?5:i==2?12:15;
        var tech=DivisionDesign.BattalionTech[i];
        string label=DivisionDesign.BattalionNames[i];
        bool locked=tech!="" && !Side.Has(tech);
        string[] reason=["防御与持久作战","压制步兵，宽度较大","突破装甲，依靠燃油","快速机动，车辆需求高","两栖突击与桥头堡作战"];
        Bevel(405,y,629,70,count>0?Gun:Inset,Line);
        ProjectArt(LineArt[i],Rect(411,y+5,60,60),locked);
        LabelAt(488,y+6,label,18,Paper,193,_bold);
        Small(488,y+37,locked?"需要 "+Simulation.Techs[tech].Name:reason[i],locked?Gold:Muted,226);
        for(int n=0;n<15;n++)
        {
            int x=695+n%5*22,dy=y+12+n/5*16;
            Bevel(x,dy,17,13,n<count?Ribbons[i]:Worn,n<count?Brass:Black);
        }
        Button(830,y+11,51,48,"",count>0?()=>_lineCounts[i]--:null,"移除"+label,glyph:"minus");
        CenterText(890,y+17,67,count.ToString(),22,White,_bold);
        Button(966,y+11,53,48,"",draft.Battalions<15 && count<max?()=>_lineCounts[i]++:null,"加入"+label,glyph:"plus");
    }

    private void SupportCard(int index,DivisionDesign draft)
    {
        int x=405+index*127,bit=1<<index;
        bool chosen=(_companies&bit)!=0;
        string key=DivisionDesign.SupportCodes[index],label=DivisionDesign.SupportNames[index];
        string requirement=Side.Has(key)?"":"需要 "+Simulation.Techs[key].Name+"\n";
        bool allowed=chosen || draft.Companies<3;
        bool hot=HitArea(Rect(x,685,120,146),label,allowed?()=>_companies^=bit:null,requirement+CompanyTip[index]);
        Bevel(x,685,120,146,chosen?Olive:hot?Steel:Gun,chosen?Brass:Line);
        ProjectArt(CompanyArt[index],Rect(x+22,694,76,76),requirement!="");
        CenterText(x+3,777,114,label,16,Paper,_bold);
        CenterText(x+4,803,112,requirement!=""?"未研究":chosen?"已编入":allowed?"可添加":"已满",14,
            requirement!=""?Gold:chosen?Green:Muted);
        if(chosen)Icon("check",x+102,705,18,Gold);
    }

    private void DivisionReport(DivisionDesign draft,bool known,bool duplicate,bool can,string[] missing)
    {
        const int x=1093,w=430;
        var c=Side;var model=draft.Model;
        var stats=Game.Characteristics(c,draft.Type,draft);
        Bevel(1073,106,470,747,Gun,Line);
        Section(x,130,w,"战斗参数",Simulation.UnitName(draft.Type)+"师");
        void LineItem(int y,string name,double value,double full,Color tint)
        {
            LabelAt(x,y,name,16,White,135);
            Meter(x+138,y+7,191,9,value/full,tint);
            Right(x+w-2,y-2,value.ToString("0.0"),17,Paper,_mono,90);
        }
        LineItem(171,"对软目标",stats.Soft,44,Brass);
        LineItem(204,"对硬目标",stats.Hard,43,Brass);
        LineItem(237,"防御",stats.Guard,42,Green);
        LineItem(270,"突破",stats.Breakthrough,52,Green);
        LineItem(303,"装甲",stats.Armor,62,Blue);
        LineItem(336,"穿甲",stats.Piercing,75,Blue);
        LineItem(369,"补给消耗指数",draft.Cargo,2.85,draft.Cargo>1.45?Red:Gold);
        var group=_converting?Chosen:[];
        int divisions=_converting?group.Sum(u=>u.Divisions):1;
        Section(x,421,w,_converting?"改编差额  ·  负数退回":"单师编制需求",
            _converting?$"{divisions} 师   /   整训 {Math.Max(12,model.Days/5)} 天":$"训练 {model.Days} 天");
        void Cost(int y,string label,double required,double stock)
        {
            LabelAt(x+1,y,label,16,Muted,146);
            Right(x+w-2,y,$"{required:N0}   /   {stock:N0}",16,required>stock?Red:required<0?Green:White,_mono,282);
        }
        double people=draft.Men*divisions-group.Sum(a=>a.Men);
        double guns=model.Guns*divisions-group.Sum(a=>a.Needs.Guns*a.Divisions*a.Rifles);
        double tanks=model.Tanks*divisions-group.Sum(a=>a.Needs.Tanks*a.Divisions*a.ArmorFleet);
        double trucks=model.Trucks*divisions-group.Sum(a=>a.Needs.Trucks*a.Divisions*a.MotorPool);
        Cost(463,"后备人力",people,c.Reserves);Cost(497,"步兵装备",guns,c.Guns);
        Cost(531,"坦克",tanks,c.Tanks);Cost(565,"车辆",trucks,c.Trucks);
        Rule(x,602,w);
        string why=known?_converting?"改编会减少经验和组织度，整训期间无法行军。":"选择后返回训练界面，检查数量再下单。":
            !draft.Valid?"请输入名称，编入 4 至 15 个营，炮兵最多占一半。":
            duplicate?"名称已被占用。请换个名称保存新编制。":
            missing.Length>0?"需要科技  "+string.Join("、",missing.Select(k=>Simulation.Techs[k].Name)):
            !can?$"还差 {Math.Ceiling(draft.Xp-c.Experience)} 陆军经验。":"保存为新方案后，可用于训练或改编。";
        Para(x,625,w,why,16,can || known?White:Gold,3);
        if(!known)
        {
            Button(x,718,w,50,$"保存方案    ·    {draft.Xp} 陆军经验",can && Player!=null?SaveDesign:null,
                "保存后不会更改已有部队或训练队列",true,"policy");
            Button(x,785,w,42,"返回",Back,"放弃未保存的修改",size:16);
            return;
        }
        bool stockOk=people<=c.Reserves && guns<=c.Guns && tanks<=c.Tanks && trucks<=c.Trucks;
        Button(x,718,w,50,_converting?stockOk?"确认改编":"改编物资不足":"选用此编制",Player!=null && (!_converting || stockOk)?
            ()=>ApplyDesign(draft):null,"训练或改编使用此编制",true,"army");
        bool confirm=_retire==draft.Id;
        Button(x,785,210,42,confirm?"确认移除":"移除方案",Player!=null?()=>
        {
            if(!confirm){_retire=draft.Id;return;}
            if(!Send("retiretemplate "+draft.Id).Ok)return;
            if(_recruit==draft.Id)_recruit="infantry";
            LoadDesign(Presets[0]);
        }:null,"只移除方案，现役和已开训的部队保留原编制",confirm,size:16,accent:Rust);
        Button(x+218,785,212,42,"返回",Back,size:16);
    }
}
