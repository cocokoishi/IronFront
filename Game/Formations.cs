using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private readonly HashSet<int> _team=[];
    private readonly Dictionary<int,int[]> _savedTeams=[];
    private int _lineStart,_leader=1;
    private bool _selecting,_drawingLine,_extend;
    private Vector2 _box;
    private Hit? _pressedMapHit;
    private bool _singleClick;
    private void SelectStack(int[] units)
    {
        if(Player==null || units.Length==0)return;
        if(_singleClick)
        {
            int which=Array.IndexOf(units,_army);
            SelectArmy(units[(which+1)%units.Length]);return;
        }
        if(_extend && units.All(_team.Contains)){SelectForces(_team.Except(units));return;}
        SelectForces(units,false,_extend);
    }

    private HashSet<int> BoxUnits(Rect2 r)
    {
        var result=Side.Armies.Where(a=>r.HasPoint(_map.Project(a.At))).Select(a=>a.Id).ToHashSet();
        foreach(var hit in _hits)
            if(hit.Units is {Length:>0} && r.Intersects(hit.Rect))result.UnionWith(hit.Units);
        return result;
    }
    private string Ids=>string.Join(',',_team.Order());
    private Army[] Chosen=>Side.Armies.Where(a=>_team.Contains(a.Id)).ToArray();

    private void OpenStaff(int leader=0)
    {
        _leader=Math.Clamp(leader>0?leader:Unit is {Leader:>0} a?a.Leader:_leader,1,Side.Officers.Count);
        Panel("command");_page=(_leader-1)/6;
    }
    private void FocusFormation(Army a)
    {
        if(Player==null){CenterOn(a.At);return;}
        SelectArmy(a.Id,true);
    }
    private void SelectForces(IEnumerable<int> source,bool center=false,bool extend=false)
    {
        if(Player==null)return;
        var requested=source.Where(id=>Side.Armies.Any(a=>a.Id==id)).Distinct().ToArray();
        if(!extend)_team.Clear();
        foreach(int id in requested)_team.Add(id);
        if(_team.Count==0){Panel("");return;}
        _army=requested.FirstOrDefault(_team.First());
        Panel("army");
        if(Unit is not {} lead){Panel("military");return;}
        _area=lead.At;
        if(lead.Leader>0)_leader=lead.Leader;
        if(center)CenterOn(lead.At);
    }
    private void SelectCommand(int id)
    {
        var group=Side.Armies.Where(a=>a.Leader==id).ToArray();
        if(group.Length==0 || Player==null){OpenStaff(id);return;}
        _leader=id;
        SelectForces(group.Select(a=>a.Id),!_extend,_extend);
    }
    private void SelectBox()
    {
        var r=new Rect2(_box,_pointer-_box).Abs();
        _selecting=false;
        var start=_pressedMapHit;_pressedMapHit=null;
        if(r.Size.Length()<7)
        {
            if(start!=null && start.Left!=null){Sound("click");start.Left();}
            else {MapPulse(_pointer);Select(_map.Pick(_pointer));Sound("tick");}
            _extend=false;_singleClick=false;RequestRedraw();return;
        }
        var ids=BoxUnits(r);
        if(ids.Count>0)SelectForces(ids,false,_extend || Input.IsKeyPressed(Key.Ctrl));
        else Notify("选区中没有本国部队");
        _extend=false;
        RequestRedraw();
    }
    private bool TeamKey(InputEventKey key)
    {
        if(key.Keycode<Key.Key1 || key.Keycode>Key.Key9 || !key.CtrlPressed && !key.AltPressed)return false;
        int n=(int)key.Keycode-(int)Key.Key1+1;
        if(key.CtrlPressed)
        {
            if(_team.Count==0)Notify("请左键拖框，或点选地图上的部队",true);
            else {_savedTeams[n]=_team.ToArray();Notify($"已记住第 {n} 组 · Alt + {n} 选中");}
        }
        else if(_savedTeams.TryGetValue(n,out var saved))
            SelectForces(saved,true);
        else Notify($"第 {n} 组尚未编入部队");
        return true;
    }
    private void GroupOrder(string instruction,int goal=0)
    {
        if(Player==null || Unit==null)return;
        string ids=_team.Count>0?Ids:_army.ToString();
        string line="order "+ids+" "+instruction+(goal>0?" "+goal:"");
        RunFor(line);_order="";_lineStart=0;
    }
    private void LinePoint(int i)
    {
        if(i<=0 || Player==null || !Game.Friendly(Player,i)){Notify("请在己方可通行的陆地上选点",true);return;}
        if(_lineStart==0){_lineStart=i;_area=i;RequestRedraw();return;}
        if(i==_lineStart)return;
        if(Send($"line {Ids} {_lineStart} {i}").Ok){_lineStart=0;_order="";}
        RequestRedraw();
    }
    private void GroupPanel()
    {
        var corps=Chosen;
        int sum=corps.Sum(a=>a.Divisions);
        Section(Left,184,Pane,$"选中 {corps.Length} 支部队   ·   {sum} 师",K(corps.Sum(a=>a.Men))+" MEN");
        int first=LimitPage(corps.Length,5);
        for(int i=0;i<5 && first+i<corps.Length;i++)
        {
            var army=corps[first+i];float y=228+i*58;
            bool over=HitArea(Rect(Left,y,Pane,55),army.Name,()=>SelectArmy(army.Id,true),
                $"{army.Name} · {army.Divisions} 师\n点击单独指挥，右键从选择中移除",()=>SelectForces(_team.Where(id=>id!=army.Id)));
            Bevel(Left,y,Pane,55,over?Worn:Iron,over?Copper:Line);
            Box(Left+1,y+2,4,51,Ribbon(army.Leader));
            Badge(army.Type=="armor"?9:army.Type=="motor"?10:5,Left+28,y+26,32,over);
            LabelAt(Left+52,y+4,army.Name,16,Bone,218,_bold);
            LabelAt(Left+52,y+27,AtName(army.At)+"  ·  "+Orders.GetValueOrDefault(army.Order,"待命"),14,Muted,237);
            Right(End-13,y+4,army.Divisions+" 师",15,Paper,_bold);
            Meter(End-124,y+30,109,6,army.Org,Green);Meter(End-124,y+40,109,6,army.Strength,Gold);
        }
        if(corps.Length>5)
        {
            Button(Left,524,43,28,"",first>0?()=>_page--:null,"上一页",glyph:"prev");
            CenterText(Left+51,525,308,$"{first+1} — {Math.Min(corps.Length,first+5)} / {corps.Length}",14,Muted,_mono);
            Button(End-43,524,43,28,"",first+5<corps.Length?()=>_page++:null,"下一页",glyph:"next");
        }
        Section(Left,562,Pane,"统一下令","OPERATIONS");
        string[] labels=["移动","进攻","布置防线","进攻计划","两栖登陆","前线集结"];
        string[] keys=["move","attack","line","plan","land","front"];
        for(int i=0;i<keys.Length;i++)
        {
            string key=keys[i];
            Button(Left+i%3*139,603+i/3*46,133,40,labels[i],()=>Order(key),active:_order==key,size:16);
        }
        Button(Left,700,201,40,"执行或暂停计划",()=>GroupOrder("execute"),glyph:"play",size:16);
        Button(Left+209,700,201,40,"保持阵地",()=>GroupOrder("hold"),glyph:"shield",size:16);
        Button(Left,748,201,40,"统一编组",()=>OpenStaff(),"调至同一名将领麾下",active:true,glyph:"person");
        Button(Left+209,748,201,40,"交还参谋部",()=>GroupOrder("auto"),size:16);
        Small(Left+1,808,"左键拖框，Shift 增减部队，Ctrl 单选。",Muted,Pane);
        Small(Left+1,834,"Ctrl + 数字记住选择，Alt + 数字调回。",Muted,Pane);
    }
}
