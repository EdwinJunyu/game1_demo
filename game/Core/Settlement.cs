using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.Json;

namespace Overlap.Core;

public record InventoryLine(string Id,int Normal,int Safe,int Kept,int Lost,int Starting,int Earned,int Score);
public record Cargo(Guid Adventure,Ending Outcome,InventoryLine[] Rows,int Weight,int Before,int Score,int[] Wear,
    string Cause,string LastAction,string[] Exits,int SpentGoldBalance,int Service=0);

public sealed partial class Pack
{
    public int[] Starting { get; }=new int[Items.Length];
    public int[] Original { get; }=new int[Items.Length];

    public void Supply(int id,int amount)
    {
        int placed=Add(id,amount);
        Starting[id]+=placed;
        Original[id]+=placed;
    }
    public bool Remove(int id,bool safe)
    {
        var src=safe?Safe:Normal;
        if(src[id]==0) return false;
        src[id]--;
        // 使用、丢弃先消耗带入库存。跨区搬运不改变来源。
        if(Original[id]>0) Original[id]--;
        return true;
    }
    public InventoryLine Line(int i,bool success)
    {
        int normal=Normal[i],safe=Safe[i];
        int kept=safe+(success?normal:i<2?normal/2:0);
        int earned=Math.Max(0,kept-Original[i]);
        return new(Items[i].Id,normal,safe,kept,normal+safe-kept,Starting[i],earned,earned*Items[i].Value);
    }
    public int Value(bool success)
    {
        int sum=0;
        for(int i=0;i<Items.Length;i++) sum+=Line(i,success).Score;
        return sum;
    }
}

public sealed partial class Run
{
    public Cargo? Manifest { get; private set; }
    public int[] Durability { get; private set; }=[100,100,100,100,100];
    public string LastHit { get; private set; }="无";
    public string LastAction { get; private set; }="出发";
    public int Received { get; private set; }
    public int Estimate=>Kit==null?Points:Bag.Value(true);
    public int Protected=>Kit==null?0:Bag.Value(false);

    public Cargo Preview(Ending outcome)
    {
        bool success=outcome==Ending.Escaped;
        var rows=Enumerable.Range(0,Pack.Items.Length).Select(i=>Bag.Line(i,success)).ToArray();
        var wear=Durability.Select(n=>success?0:Math.Min(n,Pack.DurabilityLoss)).ToArray();
        return new(Id,outcome,rows,Bag.Weight,Estimate,rows.Sum(l=>l.Score),wear,
            success?"安全撤离":outcome==Ending.Abandoned?"主动放弃":LastHit,LastAction,
            Gates.Select(g=>g.Name+" "+(g.Locked?g.Closed?"超时坚守":"坚守中":g.Closed?"已关闭":g.Known?"开放":"未发现")).ToArray(),Gold,Serviced?10:0);
    }
}

// 结算清单与冒险编号在同一次文件替换中提交。跨进程使用独占锁，读档后再去重。
public sealed class Depot
{
    public int[] Stock { get; set; }=[0,0,0,0,2];
    public int[] Condition { get; set; }=[100,100,100,100,100];
    public int Coins { get; set; }=150;
    public int RepairSpent { get; set; }
    public Dictionary<Guid,Cargo> Settled { get; set; }=new();
    public int RepairCost=>Condition.Sum(v=>100-v)*Pack.RepairPrice;
    public bool Broken=>Condition.Any(v=>v==0);
    public bool Apply(Cargo cargo)
    {
        if(Settled.ContainsKey(cargo.Adventure)) return false;
        for(int i=0;i<Stock.Length;i++)
        {
            var row=cargo.Rows[i];
            if(Stock[i]<row.Starting || row.Id!=Pack.Items[i].Id) throw new InvalidDataException("出发库存不匹配");
        }
        for(int i=0;i<Stock.Length;i++) Stock[i]+=cargo.Rows[i].Kept-cargo.Rows[i].Starting;
        for(int i=0;i<Condition.Length;i++) Condition[i]=Math.Max(0,Math.Min(100,Condition[i]+cargo.Service)-cargo.Wear[i]);
        Settled.Add(cargo.Adventure,cargo);
        return true;
    }
    public bool Repair(bool discount=false)
    {
        if(RepairCost==0) return false;
        int cost=discount?(RepairCost+1)/2:RepairCost;
        if(Coins<cost)
        {
            if(!Broken) return false;
            // 破产时改穿免费基础套，无法出售或作为货物带出。
            Condition=[10,10,10,10,10];
            return true;
        }
        RepairSpent+=cost;
        Coins-=cost;
        Array.Fill(Condition,100);
        return true;
    }
    public static Depot Read(string path)
    {
        if(!File.Exists(path)) return new();
        var depot=JsonSerializer.Deserialize<Depot>(File.ReadAllBytes(path));
        if(depot==null || depot.Stock is not {Length:5} || depot.Condition is not {Length:5} || depot.Settled==null ||
           depot.Stock.Any(i=>i<0) || depot.Condition.Any(i=>i<0 || i>100) || depot.Coins<0)
            throw new InvalidDataException("仓库数据无效");
        return depot;
    }
    public static Depot Commit(string path,Cargo? cargo)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var mutex=new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
        var depot=Read(path);
        if(!(cargo==null?depot.Repair():depot.Apply(cargo))) return depot;
        string staging=path+"."+Guid.NewGuid()+".tmp";
        using(var file=new FileStream(staging,FileMode.CreateNew,FileAccess.Write))
        {
            JsonSerializer.Serialize(file,depot);
            file.Flush(true);
        }
        Read(staging);
        File.Move(staging,path,true);
        return depot;
    }
}
