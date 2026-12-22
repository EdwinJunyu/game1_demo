using System;
using System.Collections.Generic;
using System.Linq;
using V=System.Numerics.Vector2;

namespace Overlap.Core;

public enum Source { Ground, Mineral, Wood, Herb, Relic, Chest, Enemy }
public sealed class Pickup(V at,int id,int count,Source kind)
{
    public V At=at;
    public int Id=id, Count=count, Hits, Ready, Harvests;
    public Source Kind=kind;
    public int Duration=>Kind switch {Source.Herb=>60,Source.Relic=>300,Source.Chest=>90,_=>0};
    public bool Breakable=>Kind is Source.Mineral or Source.Wood;
}
public sealed class Filter
{
    public int Limit=70, MaxCount=100;
    public int White,Black,Highlight=12;
    public bool Materials=true;
    public bool Allows(int id)
    {
        int bit=1<<id;
        return id<2 && (Black&bit)==0 && (White==0 || (White&bit)!=0) && Materials;
    }
    public int Amount(Pack pack,int id,int quantity)=>Allows(id)?
        Math.Max(0,Math.Min(quantity,MaxCount-pack.Normal[id]-pack.Safe[id])):0;
}
public record Collection(int Tick,string Id,string From,int Count,bool Safe,int Weight);
public record Proposal(int Count,int Slots,int Weight,string Block);

public sealed partial class Run
{
    public readonly List<Pickup> Sites=[];
    public readonly List<Collection> Acquired=[];
    public readonly Filter Filter=new();
    public readonly int[] Regional=new int[9];
    public bool DirectSafe;
    public float Distance { get; private set; }
    public int GatherStarts { get; private set; }
    public double GatherSeconds { get; private set; }
    private double _gatherStart;
    public int GatherTicks { get; private set; }
    private Random _drops=null!;
    private Pickup? _working;
    public int WorkTotal=>_working?.Duration??0;
    public bool GatheringPlant=>_working?.Kind==Source.Herb;
    public bool OnGate=>Gates.Any(g=>!g.Closed && g.Contains(Player));
    public static int Region(V p)=>Math.Clamp((int)((p.X+1120)/747),0,2)+3*Math.Clamp((int)((p.Y+720)/480),0,2);

    private void Layout()
    {
        // 资源和敌潮各用独立的随机流。同一地图重复出发时资源布局一致。
        var rand=new Random(Seed+307);
        _drops=new Random(Seed+601);
        foreach(var p in Chests) Sites.Add(new(p,0,5,Source.Chest));
        Sites.Add(new(new(-85,27),1,6,Source.Ground));
        Sites.Add(new(new(158,55),2,1,Source.Relic));
        Sites.Add(new(new(128,15),0,12,Source.Mineral));
        for(int y=-1;y<=1;y++)
        for(int x=-1;x<=1;x++)
        foreach(var kind in new[]{Source.Mineral,Source.Wood,Source.Herb,Source.Relic,Source.Ground})
        {
            for(int i=0;i<100;i++)
            {
                V p=new(x*746+rand.Next(-300,301),y*480+rand.Next(-190,191));
                if(!City.Fits(p,12) || p.Length()<110 || Gates.Any(g=>V.Distance(g.Center,p)<140)
                   || Sites.Any(s=>V.Distance(s.At,p)<72)) continue;
                int id=kind switch {Source.Mineral=>0,Source.Wood=>1,Source.Herb=>4,Source.Relic=>2,_=>3};
                Sites.Add(new(p,id,id<2?12:1,kind));
                break;
            }
        }
    }

    private int DropRoll() { _dropCalls++; return _drops.Next(2); }

    internal void Drop(Foe foe)
    {
        int zone=foe.Home;
        if(Stranded || foe.Hunter || Regional[zone]>=Pack.RegionLimit) return;
        if(Regional[zone]>=Pack.NormalDrops && DropRoll()!=0) return;
        Regional[zone]++;
        Sites.Add(new(foe.Foot,DropRoll(),1,Source.Enemy));
    }

    private void Mine(V dir,float length)
    {
        if(Stranded) return;
        foreach(var s in Sites)
        {
            if(!s.Breakable || s.Ready>Tick) continue;
            V delta=s.At-Player;
            float along=V.Dot(delta,dir);
            if(along<0 || along>length || (delta-dir*along).LengthSquared()>15*15) continue;
            if(++s.Hits<5) continue;
            s.Hits=0;
            Sites.Add(new(s.At,s.Id,s.Count,Source.Ground));
            Renew(s);
            Note("自动破坏 "+Pack.Items[s.Id].Name);
            break;
        }
    }

    private void Renew(Pickup site)
    {
        site.Harvests++;
        site.Count=Math.Max(1,site.Count/2);
        site.Ready=Tick+90*Hz;
    }

    public Pickup? Near()
    {
        if(Stranded || OnGate) return null;
        Pickup? nearest=null;
        float best=38*38;
        foreach(var s in Sites)
        {
            if(s.Ready>Tick || s.Breakable) continue;
            float distance=V.DistanceSquared(Player,s.At);
            if(distance>best || City.Trace(Player,s.At)<1) continue;
            // 采集中锁定原节点，避免脚边新掉落的材料抢占读条。
            if(_working!=null && Search>0 && s!=_working && V.DistanceSquared(_working.At,Player)<=38*38) continue;
            nearest=s; best=distance;
        }
        return nearest;
    }

    // 预览使用独立副本，实际拾取成功后才扣除地面份额。
    public Proposal PlanPickup(Pickup s)
    {
        var clone=new Pack();
        Bag.Normal.CopyTo(clone.Normal,0); Bag.Safe.CopyTo(clone.Safe,0);
        int old=clone.Used(DirectSafe);
        int n=clone.Add(s.Id,s.Count,DirectSafe);
        string why=n<s.Count?(clone.Weight+Pack.Items[s.Id].Weight>Pack.Hard?"重量上限":"格位不足"):"";
        if(s.Kind==Source.Chest) clone.Add(4,1,DirectSafe);
        return new(n,clone.Used(DirectSafe)-old,clone.Weight,why);
    }
    private int Store(int id,int quantity,bool safe,string from,bool auto=false)
    {
        int n=Bag.Add(id,quantity,safe,auto,Filter.Limit);
        if(n>0)
        {
            Acquired.Add(new(Tick,Pack.Items[id].Id,from,n,safe,Bag.Weight));
            Note($"{(auto?"自动拾取":"拾取")} {Pack.Items[id].Name} ×{n}");
        }
        return n;
    }
    private void Sweep()
    {
        if(Stranded) return;
        for(int i=Sites.Count-1;i>=0;i--)
        {
            var s=Sites[i];
            if(s.Kind is not (Source.Ground or Source.Enemy) || s.Ready>Tick ||
                V.DistanceSquared(Player,s.At)>64*64 || City.Trace(Player,s.At)<1) continue;
            int amount=Filter.Amount(Bag,s.Id,s.Count);
            if(amount==0) continue;
            s.Count-=Store(s.Id,amount,false,s.Kind.ToString(),true);
            if(s.Count==0) Sites.RemoveAt(i);
        }
    }

    public bool ChangeBag(int id,bool safe,bool discard)
    {
        if(Result!=null || Busy) return false;
        bool done=discard?Bag.Remove(id,safe):Bag.Move(id,safe);
        if(done) Note((discard?"丢弃 ":"转移 ")+Pack.Items[id].Name);
        return done;
    }

    private void StopGather()
    {
        if(Search>0) GatherSeconds+=_wall-_gatherStart;
        Search=0;
        _working=null;
    }

    private void Gather(Controls input,V move)
    {
        var node=input.Activate?Near():null;
        if(node!=_working) {StopGather();_working=node;}
        if(node==null || move!=V.Zero && node.Kind!=Source.Herb) { StopGather();return; }
        if(node.Duration>0)
        {
            if(Search==0) { _gatherStart=_wall; GatherStarts++;Note("采集开始"); }
            GatherTicks++;
            if(++Search<node.Duration) return;
        }
        StopGather();
        int n=Store(node.Id,node.Count,DirectSafe,node.Kind.ToString());
        if(node.Kind==Source.Chest)
        {
            Chests.Remove(node.At);
            int vial=Store(4,1,DirectSafe,"Chest");
            if(vial==0) Sites.Add(new(node.At,4,1,Source.Ground));
            Gold+=10;
            Hint($"铁料 ×{n}  药品 ×{vial}  金币 +10");
            Note("搜箱完成");
        }
        else Hint(n>0?$"{Pack.Items[node.Id].Name} +{n}":PlanPickup(node).Block);
        if(node.Kind==Source.Herb) { if(n>0) Renew(node); return; }
        node.Count-=n;
        if(node.Count==0) Sites.Remove(node);
        else if(node.Duration>0) node.Kind=Source.Ground;
    }
}
