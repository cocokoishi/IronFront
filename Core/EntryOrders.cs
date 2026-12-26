using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed class CampaignEntry
{
    public string Key="",Tag="",Opponent="";
    public int Focus;
    public int[] Cities=[],Orders=[],Reserve=[];
}

public sealed record EntryReport(string Key,string Title,string Tag,string Opponent,int Focus,
    int[] Cities,int[] Held,int[] Orders,int[] Units,int[] Reserve,string Brief);

public sealed partial class Simulation
{
    public static Simulation StartOpening(string key,string? tag=null,bool staff=true)
    {
        var sim=ReadOpening(key);
        var brief=Openings.Single(e=>e.Key==key);
        tag=tag?.ToUpperInvariant()??brief.Attacker;
        if(tag=="")return sim;
        if(tag!=brief.Attacker && tag!=brief.Defender)
            throw new ArgumentException($"{brief.Title} 可从 {brief.Attacker} 或 {brief.Defender} 开始");
        sim.Switch(tag);
        sim.AdoptFront(brief,staff);
        sim.Validate();
        return sim;
    }

    public EntryReport? OpeningStatus()
    {
        if(S.Entry is not {} e || e.Tag!=S.Player)return null;
        var c=C(e.Tag);
        var brief=Openings.Single(b=>b.Key==e.Key);
        return new(e.Key,brief.Title,e.Tag,e.Opponent,e.Focus,e.Cities,
            e.Cities.Where(i=>Allies(c,Controller(i))).ToArray(),
            e.Orders.Where(id=>S.FieldPlans.Any(p=>p.Id==id && p.Tag==c.Tag)).ToArray(),
            c.Armies.Where(u=>e.Orders.Contains(u.FieldPlan)).Select(u=>u.Id).ToArray(),
            c.Armies.Where(u=>e.Reserve.Contains(u.Id) && u.FieldPlan==0).Select(u=>u.Id).ToArray(),brief.Brief(c.Tag));
    }

    // Follow a complete redraw on the same front, including a player
    // combining several staff orders. A detachment or an operation against
    // a different country never acquires the briefing's execution button.
    private void ReplaceOpeningOrders(Country side,FieldPlan next,HashSet<int> replaced)
    {
        if(S.Entry is not {} entry || side.Tag!=entry.Tag || !entry.Orders.Any(replaced.Contains))return;
        if(next.Kind=="guard" || next.Enemy!="" && next.Enemy!=entry.Opponent &&
            !S.FieldPlans.Any(p=>entry.Orders.Contains(p.Id) && replaced.Contains(p.Id) && p.Enemy==next.Enemy))return;
        S.Entry=new CampaignEntry{Key=entry.Key,Tag=entry.Tag,Opponent=entry.Opponent,Focus=entry.Focus,
            Cities=entry.Cities,Reserve=entry.Reserve,Orders=entry.Orders.Select(id=>replaced.Contains(id)?next.Id:id)
                .Distinct().ToArray()};
    }

    // Only the new commander's orders change. Preserve host agreements,
    // inherited battles, voyages, mobilization, ammunition and the AI's
    // actual deployment. The player can opt out and draw the line by hand.
    private void AdoptFront(Opening brief,bool staff)
    {
        var c=Player!;
        bool attack=c.Tag==brief.Attacker;
        var foe=C(attack?brief.Defender:brief.Attacker);
        int[] cities=brief.Cities.Select(name=>Find(name)).ToArray();
        var entry=S.Entry=new CampaignEntry{Key=brief.Key,Tag=c.Tag,Opponent=foe.Tag,Focus=cities[0],Cities=cities};
        var contact=Facing(c,foe);
        // A coalition may approach across an ally's territory. A defensive
        // order must watch the actual power on the other side of the line.
        if(contact.Count==0 && !attack)
        {
            var allies=c.Rivals.Select(C).Where(r=>r.Active && Allies(r,foe))
                .Select(r=>(side:r,line:Facing(c,r))).Where(pair=>pair.line.Count>0)
                .OrderBy(pair=>pair.line.Min(i=>Distance(i,cities[0]))).ThenBy(pair=>pair.side.Index).ToArray();
            if(allies.Length>0){foe=allies[0].side;contact=allies[0].line;}
        }
        if(contact.Count==0)return;
        int goal=cities[0];
        bool Available(Army u)=>u.Order=="auto" && u.FieldPlan==0 && u.ReturnPlan==0 &&
            !u.Afloat && u.BeachLift==0 && u.Host=="" && !u.Withdrawing(D) && u.To==0 && !InAction(u.Id) &&
            !Pinned(u.At) && Friendly(c,u.At) && (u.Theatre=="" || u.Theatre==foe.Tag ||
                u.Theatre==entry.Opponent || Allies(C(u.Theatre),foe));
        var ready=c.Armies.Where(Available).ToArray();
        // The geographically nearest border may be an empty enclave.
        // Pick a supplied approach reachable by the local garrison.
        int origin=contact.Where(i=>!attack || FacesObjective(i,goal))
            .Where(i=>CanSupply(c,i) && ready.Any(u=>u.At==i || Connected(i,u.At) ||
                Distance(u.At,i)<410 && Route(c,u.At,i,embark:false).Count>0))
            .MinByOrDefault(i=>Distance(i,goal)-R(i).Rail*3+Math.Min(200,ready.Min(u=>Distance(i,u.At)))*.38);
        if(origin==0)return;
        entry.Focus=origin;
        var sector=SectorCells(c,foe,contact,origin,0,false);
        if(sector.Length==0)return;
        var candidates=ready
            .Where(u=>sector.Min(i=>Distance(u.At,i))<=410)
            .OrderBy(u=>Distance(u.At,origin)).ThenBy(u=>u.Id).Take(32).ToArray();
        entry.Reserve=candidates.Select(u=>u.Id).ToArray();
        if(!staff || candidates.Length==0)return;

        var active=new List<int>();
        var remaining=candidates.ToList();
        // Keep some reserves outside the line for an immediate manual
        // intervention. Choose local troops before a distant field army.
        var main=candidates.Length<5?candidates:candidates[..(candidates.Length-Math.Max(1,candidates.Length/6))];
        var fast=attack && main.Length>=6?main.Where(Mobile).Take(Math.Min(6,main.Length/3)).ToArray():[];
        var foot=main.Except(fast).ToArray();
        void Draft(Army[] units,bool narrow)
        {
            if(units.Length==0)return;
            int target=attack?(narrow || fast.Length==0?goal:cities[^1]):origin;
            string kind=attack?narrow?"thrust":"advance":"border";
            // Retain every existing post in the active sector. Idle units
            // in the rear are assigned to its closest reachable vacancies.
            var p=new FieldPlan{Tag=c.Tag,Enemy=foe.Tag,Created=D,Kind=kind,Id=S.NextFieldPlan,
                Line=sector,Goals=attack?[target]:[],Anchors=attack?[]:[origin]};
            bool keep=false;
            if(narrow && !StageBreakthrough(c,foe,units,contact,p,origin,null,ref keep))return;
            var posts=p.Line.ToDictionary(i=>i,i=>0);
            foreach(var unit in units)
            {
                int station=unit.At;
                if(!posts.ContainsKey(station))
                {
                    station=posts.Keys.OrderBy(i=>Distance(i,unit.At)+posts[i]*30).ThenBy(i=>i)
                        .FirstOrDefault(i=>Route(c,unit.At,i,embark:false).Count!=0);
                    if(station==0)continue;
                }
                var next=unit.Draft();
                if(!SetAssembly(c,next,p,station,attack?target:station))continue;
                unit.Accept(next);posts[station]+=unit.Divisions;
                remaining.Remove(unit);
            }
            if(!posts.Values.Any(n=>n>0))return;
            S.NextFieldPlan++;S.FieldPlans.Add(p);active.Add(p.Id);
            p.Note=attack?"按 Enter 执行攻势，或重新标绘。":"部队自行补防，右键可单独调动预备队。";
            if(attack && target==goal)foreach(int city in cities.Skip(1))AddStage(c,p.Id,city);
        }
        Draft(foot,false);
        Draft(fast,true);
        entry.Orders=[..active];
        entry.Reserve=remaining.Select(u=>u.Id).ToArray();
    }
}

public sealed partial class Desk
{
    private Reply OpeningDesk()
    {
        string key=Key(1);
        if(key is "" or "list")
            return Reply.Yes(string.Join("\n",Simulation.Openings.Select(b=>
                $"{b.Key}  {b.Date}  {b.Title}    {b.Attacker} / {b.Defender}")),Simulation.Openings);
        if(key!="status")
        {
            if(_args.Length>4 || _args.Length==4 && Key(3)!="manual")return Reply.No("opening 战役代号 [国家] [manual]");
            Game=Simulation.StartOpening(key,Arg(2)==""?null:Arg(2),Key(3)!="manual");
        }
        if(Game.OpeningStatus() is not {} status)return Reply.No("当前政权没有快速开局简报");
        string orders=status.Orders.Length>0?"   计划 "+string.Join(',',status.Orders):"";
        return Reply.Yes($"{status.Title}   {Game.Timestamp}   {status.Tag}   已控制 {status.Held.Length}/{status.Cities.Length}"+orders+
            "\n"+status.Brief+"\n"+string.Join("   ",status.Cities.Select(i=>$"{Map[i].Name}  {Game.R(i).Control}")),status);
    }
}
