using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Godot;
using Overlap.Core;
using Sheet=Overlap.Core.Panel;
namespace Overlap;

public partial class Game
{
    public Depot Home=>Current.Home;
    public Cargo? PendingCargo { get; private set; }
    public string DepotMessage="";
    private readonly Stopwatch _after=new();
    public bool RevealTip=>_after.Elapsed.TotalSeconds>=10;
    private readonly Dictionary<Sheet,double> _openAt=[];
    private readonly List<object> _menuStats=[];
    private void CloseTimer(Sheet panel)
    {
        if(_openAt.Remove(panel,out double began))
            _menuStats.Add(new {Panel=panel,Begin=began,Seconds=_clock.Elapsed.TotalSeconds-began});
    }

    public Campaign Book {get;private set;}=new();
    public int SlotIndex {get;private set;}
    public Slot Current=>Book.Slots[SlotIndex];
    private double _elapsed;
    private string BookPath=>_smoke?Path.Combine(CaptureDir,"base","campaign-v1.json"):
        ProjectSettings.GlobalizePath("user://base/campaign-v1.json");

    // 先修改磁盘快照的独立副本，校验与替换成功后才更新界面。失败保留原清单以便重试。
    private bool Ledger(bool repair=false,Action<Slot>? change=null)
    {
        try
        {
            var next=Campaign.Read(BookPath);
            var slot=next.Slots[SlotIndex];
            DepotMessage="";
            if(PendingCargo!=null)
            {
                next.Settle(SlotIndex,Match);
                next.Write(BookPath);
                PendingCargo=null;
            }
            else if(change!=null || repair)
            {
                if(next.Revision!=Book.Revision) throw new IOException("存档版本发生变化，请返回标题重新读取");
                if(repair)
                {
                    int cost=slot.RepairFee;
                    bool free=slot.Home.Coins<cost;
                    DepotMessage=slot.Repair()?free?"已换免费基础套装":$"维修完成  −{cost} 基地币":
                        cost==0?"无需修理":"基地币不足，可出售物资";
                }
                else change!(slot);
                next.LastSlot=SlotIndex;
                if(slot.Complete(0)) next.Achievements.Add("商店街亮灯");
                next.Write(BookPath);
            }
            Book=next;
            if(Home.Broken) DepotMessage="耐久归零，请维修或换基础套";
            return true;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or InvalidOperationException)
        {
            DepotMessage="存档读写失败，请检查文件或其他游戏进程后重试";
            GD.PushWarning(ex.Message);
            return false;
        }
    }

    private void ReturnHome()
    {
        if(!Ledger()) return;
        Character=Current.Selected;
        if(Screen==Page.Result) SeedIndex=Current.NextSeed;
        Switch(Page.Base);
    }

    private void EnterSlot(int index,bool quick=false)
    {
        if(!Ledger()) return;
        if(index!=SlotIndex) SeedIndex=Book.Slots[index].NextSeed;
        SlotIndex=index;
        Character=Current.Selected;
        if(Current.Active==null) { Switch(quick && !Home.Broken?Page.Equip:Page.Base); return; }
        try
        {
            Match=Current.Resume();
            Skill=Match.Kit!.Q;
            SeedIndex=Array.IndexOf(Run.Seeds,Match.Seed);
            PlanIndex=Array.IndexOf(Schedule.All,Match.Plan);
            CapIndex=Array.IndexOf(Caps,Match.Cap);
            if(Math.Min(SeedIndex,Math.Min(PlanIndex,CapIndex))<0) throw new InvalidDataException();
            StartSession(Current.Active.Fraction);
            if(Match.Offers.Count>0) Open(Match.Evolving?Sheet.Evolution:Sheet.Upgrade);
            PauseGame();
        }
        catch(Exception ex) when(ex is JsonException or InvalidDataException or InvalidOperationException)
        {
            SeedIndex=PlanIndex=0;CapIndex=2;
            DepotMessage="冒险数据不兼容，已保留原存档";
            Switch(Page.Slots);
        }
    }
    private bool SaveRun()
    {
        if(Ledger(change:s=>s.Suspend(Match,Clock.Fraction))) return true;
        Message(DepotMessage);
        return false;
    }
    private void SaveAndLeave()
    {
        if(!SaveRun()) return;
        _clock.Stop();
        Switch(Page.Slots);
        Selection=SlotIndex;
    }
    private void BaseAction(int row)
    {
        if(row==0) EnterSlot(SlotIndex,true);
        if(row==1) Ledger(true);
        if(row==2) { DepotMessage=""; Switch(Page.Board); }
        if(row==3) { DepotMessage=""; Switch(Page.Trade); }
        if(row==4) Ledger(change:s=>DepotMessage=s.Assign()?s.Staffed?"小晴已值班，补给额外恢复 25 能量":"小晴已下班":"先修好便利店，邀请小晴值班");
        if(row==5) { Switch(Page.Slots); Selection=SlotIndex; }
    }
    private void ProjectAction(int row)
    {
        if(row==Slot.Board.Length*2) { ReturnHome();return; }
        int i=row/2;
        bool repaired=Current.Complete(i);
        Ledger(change:s=>{
            if(s.Complete(i)) { DepotMessage="项目已完成";return; }
            if(row%2==0)
            {
                int paid=s.Deliver(i);
                DepotMessage=paid==0?"仓库中还没有所需材料":s.Complete(i)?Slot.Board[i].Name+"  ·  已完成":$"已交付 {paid} 件，进度已保存";
            }
            else if(s.Mark(i)) DepotMessage=s.Pin==i?"下一局将显示这个目标":"已取消标记";
        });
        if(!repaired && Current.Complete(i)) Sound(i==3?7:6);
    }
    private void SellAction(int row)
    {
        if(row==5) { ReturnHome();return; }
        Ledger(change:s=>DepotMessage=s.Sell(row)?$"已售出 {Pack.Items[row].Name}  +{Pack.Items[row].Value} 基地币":"库存不足");
    }
}
