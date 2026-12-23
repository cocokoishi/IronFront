using Godot;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    // Keys are dispatched before the older layout and only after text entry,
    // modal windows and Ctrl+F have handled their own input.
    private static readonly string[] OverlayKeys=["F1","F5","F10","F4","F7","F6","F3","F8","F2"];
    private bool CabinetKeys=>_classicKeys && _screen==Screen.Campaign;
    private string Binding(string standard,string legacy)=>_classicKeys?standard:legacy;
    private void CyclePieces()=>SetUnitFilter(Player==null && UnitFilter==2?1:(UnitFilter+1)%3);
    private void OpenCorpsSummary()=>ToggleDesk("military",0);

    private bool HandleCampaignKey(InputEventKey key)
    {
        if(!CabinetKeys)return false;
        var code=key.Keycode;
        bool shift=key.ShiftPressed;
        if(key.CtrlPressed)
        {
            switch(code)
            {
                case Key.F9:ToggleAtlas();break;
                case Key.F5:SaveSlot("quick");break;
                case Key.L:LoadSlot("quick");break;
                case Key.I:if(_panel=="supply")Panel("");else OpenSupplies();break;
                case Key.H when Unit!=null:GroupOrder("hold");break;
                default:return false;
            }
            return true;
        }
        if(key.AltPressed)
        {
            switch(code)
            {
                case Key.L:_englishMap=!_englishMap;SettingsChanged();break;
                case Key.O:if(_panel=="pockets")Panel("");else InspectPocket();break;
                case Key.M:_showMini=!_showMini;break;
                case Key.U:OpenWarBriefing();break;
                case Key.Q:case Key.E:Orbit(0,code==Key.Q?-5:5);break;
                case Key.R:ResetSurvey();break;
                case Key.Z:case Key.C:break; // held by the orbit controller
                default:return false;
            }
            return true;
        }
        if(key.Echo)return true;
        if(code>=Key.Key0 && code<=Key.Key9 && !shift)
        {
            int n=(int)code-(int)Key.Key0;
            if(_savedTeams.TryGetValue(n,out var roster))
            {
                var active=roster.Where(id=>Side.Armies.Any(a=>a.Id==id)).ToArray();
                if(active.Length>0)SelectForces(active,_team.SetEquals(active));
                else {_savedTeams.Remove(n);Notify($"第 {n} 组已没有在役部队",true);}
                return true;
            }
        }
        switch(code)
        {
            case Key.Q:TogglePanel("nation");break;
            case Key.W:TogglePanel("research");break;
            case Key.E:TogglePanel("diplomacy");break;
            case Key.R:ToggleDesk("industry",1);break;
            case Key.T:TogglePanel("build");break;
            case Key.Y:ToggleDesk("industry");break;
            case Key.U:ToggleDesk("military",1);break;
            case Key.I:ToggleDesk("industry",3);break;
            case Key.O:OpenCorpsSummary();break;
            case Key.P:ToggleDesk("fleet",1);break;
            case Key.L:ToggleDesk("fleet");break;
            case Key.M:CyclePieces();break;
            case Key.Z:case Key.X:case Key.C:case Key.V:
                if(Unit==null){Notify("请先点选或框选部队，再下达作战命令");break;}
                if(_panel!="army")Panel("army");
                Order(code switch {Key.Z=>"border",Key.X=>shift?"thrust":"plan",Key.C=>"line",_=>"guard"});
                break;
            case Key.S when Unit!=null:
                if(_team.Count<2){Notify("已选中一支部队");break;}
                SelectForces(Chosen.OrderBy(a=>a.Id).Take((_team.Count+1)/2).Select(a=>a.Id).ToArray());
                break;
            case Key.F1:SetMode(0);break;
            case Key.F2:SetMode(WarTable.NavalMode);break;
            case Key.F3:SetMode(6);break;
            case Key.F4:SetMode(3);break;
            case Key.F5:SetMode(1);break;
            case Key.F6:SetMode(5);break;
            case Key.F7:SetMode(4);break;
            case Key.F8:SetMode(7);break;
            case Key.F9:TogglePanel("wire");break;
            case Key.F10:SetMode(2);break;
            case Key.F12:Modal("help");break;
            case Key.Pause:TogglePause();break;
            default:return false;
        }
        return true;
    }
}
