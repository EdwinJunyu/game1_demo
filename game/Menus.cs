using Godot;
using Overlap.Core;
using Sheet=Overlap.Core.Panel;

namespace Overlap;

public partial class Game
{
    public Hero Character;
    public Technique Skill;
    public SessionClock Clock=new();
    public bool SafeSide;
    public string Notice="";
    public int PanelRows=>Clock.Top switch {
        Sheet.Map=>1, Sheet.Bag=>6, Sheet.Shop=>4,
        Sheet.Upgrade when Match.Level>3=>Match.Offers.Count+1,
        _=>Match.Offers.Count
    };

    private void PauseGame()
    {
        Clock.Open(Sheet.Settings);
        Switch(Page.Pause);
    }
    private void Resume()
    {
        Clock.Back();
        Notice="";
        Switch(Clock.Top==null?Page.Play:Page.Overlay);
    }
    private void Open(Sheet panel)
    {
        if(!Clock.Open(panel,Match.Busy)) { Message("交互中，暂不能打开"); return; }
        SafeSide=false;
        Notice="";
        Switch(Page.Overlay);
    }

    private bool MenuKey(Key k)
    {
        if(Screen==Page.Equip && k==Key.Escape) { Switch(Page.Title); return true; }
        if(Screen==Page.Overlay)
        {
            if(k==Key.Escape && Pad && Clock.Top is Sheet.Bag or Sheet.Shop or Sheet.Map)
            { Resume(); return true; }
            if(k==Key.Escape) { PauseGame(); return true; }
            if(k==Key.Tab && Clock.Top==Sheet.Bag || k==Key.M && Clock.Top==Sheet.Map || k==Key.B && Clock.Top==Sheet.Shop)
            { Resume(); return true; }
            if(Clock.Top==Sheet.Bag && k is Key.Left or Key.Right)
            { SafeSide=!SafeSide; Notice=""; return true; }
        }
        if(Screen!=Page.Play || Match.Kit==null) return false;
        if(k==Key.Tab) Open(Sheet.Bag);
        else if(k==Key.M) Open(Sheet.Map);
        else if(k==Key.B) Open(Sheet.Shop);
        else return false;
        return true;
    }

    private void SelectPanel(int row)
    {
        switch(Clock.Top)
        {
            case Sheet.Map: Resume(); break;
            case Sheet.Shop:
                if(row==3) Resume();
                else Notice=Match.Buy(row)?"已购买":"无法购买，检查金币、容量或通道";
                break;
            case Sheet.Bag:
                if(row==5) Resume();
                else Notice=Match.Bag.Move(row,SafeSide)?"转移了一件物品":"该区没有物品或目标区已满";
                break;
            default:
                if(row==Match.Offers.Count) Notice=Match.Refresh()?"已刷新":"金币不足";
                else { Match.Choose(row); Resume(); }
                break;
        }
    }
}
