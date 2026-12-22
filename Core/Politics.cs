using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    public static readonly string[] Factions=["democratic","communism","fascism","neutrality"];
    public static readonly string[] PartyNames=["议会派","社会主义派","极权派","保守派"];
    public static int RulingParty(Country c)=>c.Government switch
    {
        "议会" or "共和"=>0,"社会主义"=>1,"威权" or "军政"=>2,_=>3
    };
    public static int Party(string text)=>text.ToLowerInvariant() switch
    {
        "d" or "democratic" or "democracy" or "议会派"=>0,
        "c" or "communism" or "communist" or "社会主义派"=>1,
        "f" or "fascism" or "fascist" or "极权派"=>2,
        "n" or "neutrality" or "nonaligned" or "保守派"=>3,
        _=>throw new ArgumentException("请选择 democratic / communism / fascism / neutrality")
    };
    // Synthetic political support, not historical election results. Support
    // is normalized even when a minority gains its first point from zero.
    private static void Politics(Country c)
    {
        int ruler=RulingParty(c);
        double baseShare=Math.Clamp(34+c.Stability*.36,33,71);
        c.Popularity=Enumerable.Repeat((100-baseShare)/3,4).ToArray();
        c.Popularity[ruler]=baseShare;
        c.Autonomy=c.Overlord==""?100:c.Government=="附庸"?22:53;
    }
    public Result OpinionShift(Country c,int party,double amount)
    {
        if(!c.Active || party is <0 or >3)return Result.No("无效的政权或政治派别");
        double old=c.Popularity[party],goal=Limit(old+amount,0,100);
        for(int i=0;i<4;i++)
        {
            if(i==party)continue;
            c.Popularity[i]=old>99.999999?(100-goal)/3:Limit(c.Popularity[i]*(100-goal)/(100-old),0,100);
        }
        c.Popularity[party]=goal;
        return Result.Yes($"{c.Name} · {PartyNames[party]}支持率 {old:0.0}% → {goal:0.0}%");
    }
    public Result ChangeParty(Country c,int party,bool direct=true)
    {
        if(!c.Active || party is <0 or >3 || party==RulingParty(c))return Result.No("未发生政府更替");
        if(!direct && (c.Power<75 || c.Popularity[party]<51 || c.Overlord!=""))
            return Result.No("和平改组需要 75 政治点、51% 支持率和独立政权");
        if(!direct)c.Power-=75;
        double cost=Limit((51-c.Popularity[party])*.38,0,20);
        c.Stability=Limit(c.Stability-cost,0,100);
        c.Government=party switch {0=>"议会",1=>"社会主义",2=>"威权",_=>"摄政"};
        foreach(var other in Active)
        {
            if(other==c)continue;
            other.Trust[c.Tag]=Limit(other.Opinion(c.Tag)+(RulingParty(other)==party?7:-3),-100,100);
        }
        c.NextPlan=D+1;
        return Result.Yes($"{c.Name}内阁改组为{PartyNames[party]} · 稳定度损失 {cost:0.0}");
    }
    public Result Canvass(Country c,int side)
    {
        if(side is <0 or >3 || c.Power<22 || c.Popularity[side]>=99.95 || !Ready("canvass/"+c.Tag,30))
            return Result.No("需要 22 政治点，且距离上次政治活动至少 30 天");
        c.Power-=22;Mark("canvass/"+c.Tag,30);
        return OpinionShift(c,side,3.5+.02*c.Stability);
    }
    private void OpinionMonth(Country c)
    {
        int side=RulingParty(c);
        double pressure=(c.Stability-52)*.008-c.Fatigue*.009-c.VictoryLoss*.65+
            (c.AtWar?(c.Support-50)*.006:0);
        // Diminishing gains, and gradual recovery for small factions.
        pressure+=.008*(53-c.Popularity[side]);
        OpinionShift(c,side,pressure);
        if(c.Popularity[side]<30)c.Stability=Limit(c.Stability-.17,0,100);
    }
    public Result Subject(Country senior,Country junior)
    {
        if(senior==junior || !senior.Active || !junior.Active || senior.Hostile(junior.Tag) ||
            junior.Overlord!="" || senior.Overlord!="")return Result.No("关系冲突，需两个独立且未互相交战的政权");
        if(Active.Any(c=>c!=junior && Allies(c,senior) && c.Hostile(junior.Tag)))
            return Result.No("所属阵营仍与该国交战");
        junior.Overlord=senior.Tag;junior.Bloc=senior.Bloc;junior.Autonomy=25;
        junior.Trust[senior.Tag]=Math.Max(27,junior.Opinion(senior.Tag));
        S.Revision++;_networks.Clear();
        return Result.Yes($"{junior.Name}成为{senior.Name}的附属政权");
    }
    public Result Autonomy(Country c,int change)
    {
        if(c.Overlord=="" || !c.Active)return Result.No("该国没有宗主国");
        c.Autonomy=Limit(c.Autonomy+change,0,100);
        if(c.Autonomy<100)return Result.Yes($"{c.Name}自治度 {c.Autonomy:0}");
        string former=c.Overlord;
        c.Overlord="";
        if(c.Government=="附庸")c.Government="自治";
        c.Bloc="";_networks.Clear();S.Revision++;
        ReturnForces(c);ReturnForces(C(former));
        return Result.Yes($"{c.Name}脱离{Name(former)}，恢复独立");
    }
    public Result SwitchBloc(Country c,string next)
    {
        if(!c.Active || c.Bloc==next || next.Length>24 || next.Any(char.IsControl))return Result.No("无效的阵营变更");
        if(next!="" && Active.Any(other=>other.Bloc==next && c.Hostile(other.Tag)))return Result.No("无法与交战国加入同一阵营");
        string old=c.Bloc;
        c.Bloc=next;_networks.Clear();S.Revision++;
        if(old!="")
        {
            ReturnForces(c);
            foreach(var other in Active.Where(x=>x.Bloc==old))ReturnForces(other);
        }
        return Result.Yes(next==""?$"{c.Name}已退出阵营":$"{c.Name}加入{c.Bloc}");
    }
    public Result PassageRights(Country a,Country b,bool grant)
    {
        if(a==b || !a.Active || !b.Active || grant && a.Hostile(b.Tag) || Agreement(a.Tag,b.Tag,"access")==grant)
            return Result.No("通行关系不可变更");
        if(grant)S.Agreements.Add(new Relation{A=a.Tag,B=b.Tag,Kind="access",Start=D});
        else S.Agreements.RemoveAll(r=>r.Kind=="access" && r.Matches(a.Tag,b.Tag));
        _networks.Clear();S.Revision++;
        if(!grant){ReturnForces(a);ReturnForces(b);}
        return Result.Yes($"{a.Name}与{b.Name}"+(grant?"已获得通行权":"已撤销通行权"));
    }
}

public sealed partial class Desk
{
    private Reply PoliticalDesk(string verb)
    {
        switch(verb)
        {
            case "puppet":return Game.Subject(NationAt(1),NationAt(2));
            case "free":return Game.Autonomy(NationAt(1),100);
            case "add_autonomy":return Game.Autonomy(NationAt(1),Number(2,-100,100));
            case "add_opinion":
                var speaker=NationAt(1);var subject=NationAt(3,Game.Player);
                if(speaker==subject)return Reply.No("需要两个不同的政权");
                var change=Number(2,-200,200,50);
                speaker.Trust[subject.Tag]=Limit(speaker.Opinion(subject.Tag)+change,-100,100);
                return Reply.Yes($"{speaker.Name}对{subject.Name}的看法 {speaker.Opinion(subject.Tag):+0;-0;0}");
            case "create_faction":
                string title=Arg(1).Trim();
                if(title=="" || Game.Active.Any(x=>x.Bloc==title) || Me.Bloc!="")return Reply.No("请先退出阵营并提供一个未使用的阵营名");
                return Game.SwitchBloc(Me,title);
            case "add_to_faction":
                var anchor=NationAt(2,Game.Player);
                return anchor.Bloc==""?Reply.No("邀请者尚未加入阵营"):Game.SwitchBloc(NationAt(1),anchor.Bloc);
            case "remove_from_faction":return Game.SwitchBloc(NationAt(1),"");
            case "allowaccess" or "revokeaccess":return Game.PassageRights(NationAt(1),NationAt(2,Game.Player),verb=="allowaccess");
            case "revoke_guarantee":
                var guarded=NationAt(1);var guarantor=NationAt(2,Game.Player);
                return guarantor.Guarantees.Remove(guarded.Tag)?Reply.Yes("已撤销保证"):Reply.No("未找到相应保证");
            case "diplomatic_status":
                var a=NationAt(1);var b=NationAt(2);
                var war=Game.Conflict(a.Tag,b.Tag);var allies=Game.Allies(a,b);
                var relations=S.Agreements.Where(r=>r.Matches(a.Tag,b.Tag)).ToArray();
                return Reply.Yes($"{a.Name} / {b.Name} · {(war!=null?"交战":allies?"盟友":"和平")}\n"+
                    $"相互看法 {a.Opinion(b.Tag):+0;-0;0} / {b.Opinion(a.Tag):+0;-0;0}   {string.Join(' ',relations.Select(r=>r.Kind))}",
                    new {first=a.Tag,second=b.Tag,war,allies,relations,opinionA=a.Opinion(b.Tag),opinionB=b.Opinion(a.Tag),
                        access=Game.Friendly(a,b.Capital),protectedByA=a.Guarantees.Contains(b.Tag),protectedByB=b.Guarantees.Contains(a.Tag)});
            case "parties":
                var c=NationAt(1,Game.Player);
                int ruling=Simulation.RulingParty(c);
                var parties=c.Popularity.Select((v,i)=>new{code=Simulation.Factions[i],name=Simulation.PartyNames[i],
                    share=v,ruling=i==ruling}).ToArray();
                return Reply.Yes($"{c.Name} · {c.Government} · 自治 {c.Autonomy:0}\n"+string.Join("\n",parties.Select(p=>
                    $"{p.code}   {p.name} {p.share:0.0}%"+(p.ruling?"  执政":""))),new{c.Tag,c.Government,c.Autonomy,c.Overlord,parties});
            case "add_party_popularity":return Game.OpinionShift(NationAt(3,Game.Player),Simulation.Party(Key(1)),Number(2,-100,100));
            case "set_ruling_party":return Game.ChangeParty(NationAt(2,Game.Player),Simulation.Party(Key(1)));
            case "campaign":return Game.Canvass(Me,Simulation.Party(Key(1)));
            case "reform":return Game.ChangeParty(Me,Simulation.Party(Key(1)),false);
            case "threat":S.Tension=Limit(S.Tension+Number(1,-100,100),0,100);return Reply.Yes($"世界紧张度 {S.Tension:0.0}%");
            case "declarewar":return Game.Declare(NationAt(1),NationAt(2),true);
            case "giveguarantee":return Game.Guarantee(NationAt(1),NationAt(2),true);
            case "peaceall":
                var side=NationAt(1,Game.Player);
                if(!side.AtWar)return Reply.No("当前未交战");
                foreach(string tag in side.Rivals.ToArray())Game.Peace(side,Game.C(tag),true);
                return Reply.Yes($"{side.Name}已停火");
        }
        return Reply.No("未知外交或政治命令");
    }
}
