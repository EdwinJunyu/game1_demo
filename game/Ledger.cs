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
    public Depot Home { get; private set; }=new();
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

    private void ReturnHome()
    {
        Ledger(false);
        Switch(Page.Base);
    }

    // 日志和仓库分开存放。失败时保留原清单，禁止开始新局，回基地可重试。
    private bool Ledger(bool repair)
    {
        string path=_smoke?Path.Combine(CaptureDir,"base","stock.json"):ProjectSettings.GlobalizePath("user://base/stock.json");
        try
        {
            if(PendingCargo!=null)
            {
                Home=Depot.Commit(path,PendingCargo);
                PendingCargo=null;
            }
            else Home=Depot.Read(path);
            DepotMessage="";
            if(repair)
            {
                int spent=Home.RepairSpent;
                bool broken=Home.Broken;
                Home=Depot.Commit(path,null);
                int paid=Home.RepairSpent-spent;
                DepotMessage=paid>0?$"已修理，花费 {paid} 基地币":broken?"已换免费基础套装":Home.RepairCost>0?"基地币不足":"无需修理";
            }
            if(Home.Broken) DepotMessage="装备耐久已归零，请先维修或换基础套";
            return true;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            DepotMessage="仓库读写失败，请检查目录并重试";
            GD.PushWarning(ex.Message);
            return false;
        }
    }
}
