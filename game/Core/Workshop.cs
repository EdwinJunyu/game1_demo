using System;
using System.Collections.Generic;
using System.Numerics;

namespace Overlap.Core;

public record Project(string Id,string Name,int Item,int Cost,string Source,string Benefit);

public sealed partial class Slot
{
    public const int Recipes=1;
    public static readonly Project[] Board=[
        new("K01","站前便利店",0,5,"车站东箱 / 矿脉","开门营业，投影提供一次急救"),
        new("W01","武器 · 紧弦",1,12,"西侧散料 / 林木","普攻间隔缩短 1 帧，计入急速上限"),
        new("Q01","技能 · 回路",2,2,"东侧遗物 / 街区遗迹","两种 Q 的冷却缩短 0.5 秒"),
        new("K02","西街五金店",0,10,"紫箱 / 矿脉","基地维修半价，投影修复耐久")];
    public int RecipeVersion {get;set;}=Recipes;
    public int[] Delivered {get;set;}=[0,0,0,0];
    public int Pin {get;set;}=-1;
    public bool Staffed {get;set;}
    public HashSet<string> Catalog {get;set;}=[];
    public bool Complete(int i)=>Delivered[i]==Board[i].Cost;
    public int Missing(int i)=>Math.Max(0,Board[i].Cost-Delivered[i]-Home.Stock[Board[i].Item]);

    public bool Mark(int i)
    {
        if(Active!=null || Complete(i)) return false;
        Pin=Pin==i?-1:i;
        return true;
    }
    // 只转入当前缺口，库存从本槽扣除。交付进度和解锁状态没有第二份账本。
    public int Deliver(int i)
    {
        if(Active!=null) return 0;
        var p=Board[i];
        int count=Math.Min(Home.Stock[p.Item],p.Cost-Delivered[i]);
        Home.Stock[p.Item]-=count;
        Delivered[i]+=count;
        if(Complete(i) && Pin==i) Pin=-1;
        return count;
    }
    public bool Assign()
    {
        if(Active!=null || !Complete(0)) return false;
        Staffed=!Staffed;
        return true;
    }
    public bool Sell(int item)
    {
        if(Active!=null || Home.Stock[item]==0) return false;
        Home.Stock[item]--;
        Home.Coins+=Pack.Items[item].Value;
        return true;
    }
    public int RepairFee=>Complete(3)?(Home.RepairCost+1)/2:Home.RepairCost;
    public bool Repair()=>Active==null && Home.Repair(Complete(3));
}

public sealed partial class Run
{
    public static readonly Vector2 Counter=StreetPlan.Store+new Vector2(0,20);
    public bool Projection {get;private set;}
    public bool Supplied {get;private set;}
    public bool NearCounter=>Vector2.DistanceSquared(Player,Counter)<=26*26 && City.Trace(Player,Counter)==1;
    private bool _staffed,_circuit;

    private void Prepare(Slot slot)
    {
        Projection=slot.Complete(0);
        Forge=slot.Complete(3);
        SetStore(Projection?2:0);
        _staffed=slot.Staffed;
        _circuit=slot.Complete(2);
        if(slot.Complete(1)) Haste=1;
        // 熟练度只影响本角色的出发能量。局内升级和分支进化不跨局。
        Motion.Gain(Math.Min(3,slot.Heroes[(int)Kit!.Hero].Escapes)*5);
    }

    public static readonly Vector2 Workbench=StreetPlan.Hardware+new Vector2(0,21);
    public bool Forge {get;private set;}
    public bool Serviced {get;private set;}
    public bool NearForge=>Vector2.DistanceSquared(Player,Workbench)<26*26 && City.Trace(Player,Workbench)==1;
    private bool Service()
    {
        if(!Forge || !NearForge || Serviced || Stranded) return false;
        if(Array.TrueForAll(Durability,n=>n==100)) { Hint("装备耐久已满");return true; }
        // 只记一次服务。维修与磨损在同一张清单结算，避免存退重复入账。
        Serviced=true;
        LastAction="K02 投影维修";
        Note(LastAction);
        Hint("五金店维修   /   每件耐久 +10");
        return true;
    }

    private bool Supply()
    {
        if(!Projection || !NearCounter || Supplied || Stranded) return false;
        Supplied=true;
        Hp=Math.Min(100,Hp+35);
        Motion.Restore(100);
        Motion.Gain(_staffed?50:25);
        Hint($"便利店急救  生命 +35  体力回满  能量 +{(_staffed?50:25)}");
        LastAction="K01 投影补给";
        Note(LastAction);
        return true;
    }
}
