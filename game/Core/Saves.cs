using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace Overlap.Core;

public record Checkpoint(Guid Id,int Seed,Schedule Plan,int Cap,Loadout Kit,byte[] Simulation,int Fraction);
public sealed class Career
{
    public int Expeditions {get;set;}
    public int Escapes {get;set;}
    public int Kills {get;set;}
}

public sealed partial class Slot
{
    public Depot Home {get;set;}=new();
    public int NextSeed {get;set;}
    public Hero Selected {get;set;}
    public Career[] Heroes {get;set;}=[new(),new()];
    public Checkpoint? Active {get;set;}
    public bool Select(Hero hero)
    {
        if(Active!=null || !Enum.IsDefined(hero)) return false;
        Selected=hero;
        return true;
    }

    public void Suspend(Run run,int fraction=0)
    {
        if(run.Testing || run.Kit?.Hero!=Selected || Home.Settled.ContainsKey(run.Id) ||
            Active!=null && Active.Id!=run.Id) throw new InvalidOperationException("此槽已有其他冒险");
        Active=new(run.Id,run.Seed,run.Plan,run.Cap,run.Kit,run.Capture(),fraction);
    }
    public Run Resume()
    {
        var c=Active??throw new InvalidOperationException("没有中断的冒险");
        var r=new Run(c.Seed,c.Plan,c.Cap,kit:c.Kit,depot:Home,slot:this);
        r.Restore(c.Simulation);
        if(r.Id!=c.Id || c.Kit.Hero!=Selected || c.Fraction is <0 or >9)
            throw new InvalidDataException("中断冒险与存档不匹配");
        return r;
    }

    internal bool Finish(Run r)
    {
        var cargo=r.Manifest??throw new InvalidOperationException("尚未结算");
        if(Home.Settled.ContainsKey(r.Id)) return false;
        if(r.Testing || r.Kit?.Hero!=Selected || Active?.Id!=r.Id) throw new InvalidOperationException("结算编号不匹配");
        Home.Apply(cargo);
        NextSeed=(Array.IndexOf(Run.Seeds,r.Seed)+1)%Run.Seeds.Length;
        foreach(var row in cargo.Rows) if(row.Earned>0) Catalog.Add(row.Id);
        var hero=Heroes[(int)Selected];
        hero.Expeditions++;
        hero.Kills+=r.Kills;
        if(cargo.Outcome==Ending.Escaped) hero.Escapes++;
        Active=null;
        return true;
    }
}

public sealed class Campaign
{
    public int Version {get;set;}=1;
    public int LastSlot {get;set;}
    public long Revision {get;set;}
    public Slot[] Slots {get;set;}=[new(),new(),new()];
    public HashSet<string> Achievements {get;set;}=[];
    public bool Settle(int index,Run run)
    {
        if(!Slots[index].Finish(run)) return false;
        Achievements.Add("初次出发");
        if(run.Manifest!.Outcome==Ending.Escaped) Achievements.Add("安全归来");
        return true;
    }

    // 同一份快照原子提交账号、三槽及结算账本。旧版仓库仅首次导入，不改原件。
    private sealed record Envelope(string Digest,byte[] Data);
    private static readonly JsonSerializerOptions Json=new(){IgnoreReadOnlyProperties=true};
    public static Campaign Read(string path)
    {
        if(!File.Exists(path))
        {
            var fresh=new Campaign();
            fresh.Slots[0].Home=Depot.Read(Path.Combine(Path.GetDirectoryName(path)!,"stock.json"));
            return fresh;
        }
        var file=JsonSerializer.Deserialize<Envelope>(File.ReadAllBytes(path));
        if(file?.Data==null || file.Digest!=Convert.ToHexString(SHA256.HashData(file.Data)))
            throw new InvalidDataException("存档校验失败");
        var book=JsonSerializer.Deserialize<Campaign>(file.Data,Json);
        if(book?.Version!=1 || (uint)book.LastSlot>=3 || book.Slots is not {Length:3} || book.Achievements==null)
            throw new InvalidDataException("存档格式不兼容");
        foreach(var slot in book.Slots)
        {
            // 旧版三个配方的顺序不变，按原值迁移并追加未修复的 K02。
            if(slot?.Delivered is {Length:3}) slot.Delivered=[..slot.Delivered,0];
            if(slot?.RecipeVersion!=Slot.Recipes || (uint)slot.NextSeed>=Run.Seeds.Length || slot.Delivered?.Length!=Slot.Board.Length
                || slot.Delivered.Where((n,i)=>n<0 || n>Slot.Board[i].Cost).Any() || slot.Pin< -1 || slot.Pin>=Slot.Board.Length
                || slot.Heroes is not {Length:2} || !Enum.IsDefined(slot.Selected) || slot.Home?.Stock is not {Length:5}
                || slot.Home.Condition is not {Length:5} || slot.Home.Settled==null || slot.Home.Coins<0
                || slot.Home.Stock.Any(n=>n<0) || slot.Home.Condition.Any(n=>n<0 || n>100))
                throw new InvalidDataException("槽数据损坏");
            // 结算记录优先于同编号中断档，绝不重播已经入账的冒险。
            if(slot.Active!=null && slot.Home.Settled.ContainsKey(slot.Active.Id)) slot.Active=null;
        }
        return book;
    }
    public void Write(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var mutex=new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
        if(Read(path).Revision!=Revision) throw new IOException("存档已由其他进程更新");
        Revision++;
        try
        {
            byte[] data=JsonSerializer.SerializeToUtf8Bytes(this,Json);
            string staging=path+"."+Guid.NewGuid()+".tmp";
            using(var file=new FileStream(staging,FileMode.CreateNew,FileAccess.Write))
            {
                JsonSerializer.Serialize(file,new Envelope(Convert.ToHexString(SHA256.HashData(data)),data));
                file.Flush(true);
            }
            Read(staging);
            File.Move(staging,path,true);
        }
        catch { Revision--; throw; }
    }
}
