using System;
using System.Linq;
using Godot;
using Overlap.Core;

namespace Overlap;
public partial class Hud
{
    private void ReportFrame(Color accent,string section,string title)
    {
        Box(0,0,1920,1080,new Color("030717b8"));
        Box(455,100,1010,870,new Color("0b142afa"));
        Box(455,100,1010,7,accent);
        Text("OVERLAP    /    "+section,535,177,24,accent,true);
        Text("E01-V1",1250,177,22,_sub);
        Text(title,535,259,54,_white,true);
    }

    private void Warehouse()
    {
        var d=Game.Home;
        ReportFrame(_teal,"BASE   •   站前补给站","基地仓库");
        Text($"基地币  {d.Coins}        已结算  {d.Settled.Count} 局        累计维修  {d.RepairSpent}",535,326,26,_amber);
        for(int i=0;i<5;i++)
        {
            Box(535+i*172,357,160,99,new Color("162742"));
            Text(Pack.Items[i].Name,535+i*172,394,23,_sub,false,160);
            Text(d.Stock[i].ToString(),535+i*172,439,30,_teal,true,160);
        }
        Text("出发锁定  /  回声铃永久保留，自动携带最多 2 瓶库存药品",535,505,24,_white);
        string[] gear=["防具","鞋","饰品一","饰品二","背包"];
        for(int i=0;i<5;i++)
        {
            Text(gear[i]+"耐久",535+i*172,551,21,_sub,false,160);
            Text(d.Condition[i].ToString(),535+i*172,587,24,d.Condition[i]==0?_red:_white,true,160);
        }
        Text(Game.DepotMessage,535,633,23,_amber);
        Option(0,"准备出发");
        Option(1,d.Broken && d.Coins<d.RepairCost?"换免费基础套装":"修理全部装备",d.Broken && d.Coins<d.RepairCost?"免费":d.RepairCost+" 基地币");
        Option(2,"返回标题");
    }

    private void Debrief(Run r)
    {
        var cargo=r.Manifest!;
        bool win=cargo.Outcome==Ending.Escaped;
        if(Game.Screen==Game.Page.Details)
        {
            ReportFrame(_teal,"MANIFEST   •   分区清单","物资明细");
            string[] titles=["物资","普通","安全","保住","丢失","新增保留","分数"];
            for(int col=0;col<7;col++) Text(titles[col],535+col*125,333,22,_sub);
            for(int i=0;i<cargo.Rows.Length;i++)
            {
                var row=cargo.Rows[i];
                string[] cells=[Pack.Items[i].Name,$"{row.Normal}",$"{row.Safe}",$"{row.Kept}",$"{row.Lost}",$"{row.Earned}",$"{row.Score}"];
                Box(518,354+60*i,880,54,new Color("14233f"));
                for(int j=0;j<7;j++) Text(cells[j],535+j*125,390+60*i,23,j==3?_teal:j==4?_red:_white);
            }
            Text(win?"撤离全部带回。原有库存优先归还，仅新增保留部分计分。":"安全格全保，普通铁木各保留一半向下取整，其他普通物资丢失。",535,700,23,_white);
            Text($"耐久扣除   防具 / 鞋 / 饰品一 / 饰品二 / 背包     {string.Join(" · ",cargo.Wear)}",535,748,22,_amber);
            Text($"带入药品 {cargo.Rows[4].Starting} 瓶     局内金币 {cargo.SpentGoldBalance} 清零     维修另计",535,790,22,_sub);
            Option(0,"返回结算");
            return;
        }
        ReportFrame(win?_teal:_red,"RESULT   •   "+r.Plan.Name+"   /   "+r.Seed,
            win?"安全撤离":cargo.Outcome==Ending.Abandoned?"主动放弃":"被动死亡  /  "+cargo.Cause);
        Text($"负重  {cargo.Weight}/100     {string.Join("    ",cargo.Exits)}",535,318,26,_white);
        Text("最后操作    "+cargo.LastAction,535,364,25,_sub);
        Box(535,391,850,119,new Color("15253f"));
        Text($"带回估值   {cargo.Score} 分",561,443,34,_amber,true);
        Text($"结算前   {cargo.Before} 分",1050,442,25,_sub);
        Text($"保住 {cargo.Rows.Sum(x=>x.Kept)} 件       丢失 {cargo.Rows.Sum(x=>x.Lost)} 件       耐久损耗 {cargo.Wear.Sum()} 点",561,487,25,_white);
        Text($"生存 {TimeText(r.Tick/60)}      击杀 {r.Kills}      伤害 {r.Damage}      路程 {r.Distance:0} px",535,556,23,_sub);
        Text(Game.PendingCargo!=null?Game.DepotMessage:Game.Report,535,599,22,_teal);
        if(!win && Game.RevealTip)
            Text(cargo.Weight>70?"下次可在赶路前丢弃材料，减轻超重惩罚。":"下次可先将贵重物品转入安全格，再尝试启动通道。",535,640,22,_amber);
        Option(0,"同种子再战");Option(1,"查看明细");Option(2,"返回基地");
    }

    private void InventoryHud(Run r)
    {
        var b=r.Bag;
        var m=Pack.Multipliers(b.Weight);
        Box(40,426,412,145,_plate);
        Text($"普通 {b.Used(false)}/16    安全 {b.Used(true)}/4    重 {b.Weight}/100",65,461,22,b.Weight>70?_red:_white,true);
        Box(65,478,356,7,_ink);
        Box(65,478,b.Weight*3.56f,7,b.Weight>70?_red:_amber);
        Box(314,472,3,18,_white);
        Text($"额定 70     步速 {108*m.Speed:0.#} px/s",65,520,21,_sub);
        Text($"移速 {m.Speed:P0}    消耗 {m.Cost:P0}    恢复 {m.Regen:P0}",65,553,20,_teal);
        var s=r.Near();
        if(s==null) return;
        var plan=r.PlanPickup(s);
        var p=Pack.Multipliers(plan.Weight);
        Box(40,582,440,166,_plate);
        var item=Pack.Items[s.Id];
        string label=s.Kind==Source.Chest?"箱 · 铁料 + 药品":item.Name;
        Text($"{label}   ×{s.Count}     单重 {item.Weight}    {(r.DirectSafe?"安全":"普通")}",65,619,22,_amber,true);
        Text($"可收 {plan.Count}    新增 {plan.Slots} 格    总重 {plan.Weight}",65,656,21,_white);
        Text($"移速 {p.Speed:P0}    消耗 {p.Cost:P0}    恢复 {p.Regen:P0}",65,692,20,_sub);
        string why=plan.Block!=""?plan.Block:s.Kind==Source.Chest?"内含 1 瓶药品和 10 金币":
            s.Duration>0?$"采集 {s.Duration/60f:0.#} 秒":s.Id>=2?"贵重物品请手选":"自动过滤或超出自动上限";
        Text(why,65,729,20,plan.Block!=""?_red:_teal);
    }

    private void MarginHud(Run r,Gate gate,int y)
    {
        var now=r.Budget(gate);
        var next=r.Near();
        var t=next==null?now:r.Budget(gate,next);
        Box(1350,y,530,66,_plate);
        if(t==null) { Text("无法估算",1370,y+42,22,_red);return; }
        Text($"采 {t.Work:F1}s    赶路 {t.Walk:F1}s    启动 {t.Start:F1}s",1370,y+26,20,_sub);
        string msg=t.Late?"按当前计划来不及":$"启动余量 {t.Spare:F1}s";
        if(next!=null && now!=null) msg+=$"    直走 {now.Spare:F1}s";
        Text(msg,1370,y+55,21,t.Late?_red:_teal,true);
    }
}
