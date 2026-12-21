using System;
using System.Linq;
using System.Numerics;
using Overlap.Core;

internal static class RoutesM3
{
    public static void Compare()
    {
        Console.WriteLine("seed,route,end,sim_s,distance_px,materials,materials_min,before,score,net_min,durability,lock_spare_s,weight,sites,regions,kills,level");
        foreach(int seed in Run.Seeds)
        foreach(string route in new[]{"direct","extra30","camp","roam"})
            Simulate(seed,route);
    }

    private static void Simulate(int seed,string route)
    {
        var r=new Run(seed,Schedule.All[0],kit:new(Hero.Ember,Technique.Blink));
        var gate=r.Gates[0];
        int duration=route switch {"direct"=>0,"extra30"=>30,_=>180};
        var path=new Routes();
        // 探索组从出生点开始，依次走访四个方向，优先开启箱子和采集遗物。
        Vector2[] stops=[new(66,12),new(158,55),new(390,-206),new(665,270),new(720,520),
            new(-246,130),new(-480,-306),new(-720,-510),new(-760,450),new(600,-490)];
        int waypoint=0;
        int distinct=0;
        while(r.Tick<(duration+90)*Run.Hz && r.Result==null)
        {
            bool leave=r.Tick>=duration*Run.Hz;
            bool roam=route!="camp" && !leave;
            var nearby=r.Near();
            bool take=roam && nearby!=null && r.PlanPickup(nearby).Count>0;
            Vector2 move=default;
            if(!take && (roam || leave && !gate.Contains(r.Player)))
            {
                var dest=leave?gate.Center:stops[waypoint%stops.Length];
                if(!leave && Vector2.Distance(r.Player,dest)<18) waypoint++;
                path.Update(r.City,dest);
                move=(r.City.Trace(r.Player,dest,7)==1?dest:path.Next(r.Player,dest))-r.Player;
            }
            Vector2 aim=Vector2.UnitX;
            var foe=r.Enemies.Where(e=>!e.Hunter && r.City.Trace(r.Player,e.Foot)==1)
                .MinBy(e=>Vector2.DistanceSquared(e.Foot,r.Player));
            if(foe!=null) aim=foe.Foot-r.Player;
            else if(roam)
            {
                var mineral=r.Sites.Where(s=>s.Breakable && s.Ready<=r.Tick &&
                        Vector2.Distance(r.Player,s.At)<240 && r.City.Trace(r.Player,s.At)==1)
                    .MinBy(s=>Vector2.DistanceSquared(r.Player,s.At));
                if(mineral!=null) aim=mineral.At-r.Player;
            }
            r.DirectSafe=take && nearby!.Id is 2 or 3 && r.Bag.Used(true)<Pack.Secure;
            r.Step(new(move,aim,leave || take),r.Tick/60d);
            distinct|=1<<Run.Region(r.Player);
            if(r.Offer()) r.Choose(r.Level==3?1:0);
        }
        if(r.Manifest==null) throw new InvalidOperationException($"未结束 {route} {seed} at {r.Player} goal {gate.Center}");
        var c=r.Manifest;
        int mats=c.Rows.Take(2).Sum(x=>x.Earned);
        double seconds=r.Tick/60d;
        int? locked=r.Events.FirstOrDefault(e=>e.Event=="A 锁定")?.Tick;
        Console.WriteLine(FormattableString.Invariant($"{seed},{route},{c.Outcome},{seconds:F2},{r.Distance:F1},{mats},{mats*60/seconds:F2},{c.Before},{c.Score},{c.Score*60/seconds:F2},{c.Wear.Sum()},{(gate.Deadline-locked)/60d:F2},{c.Weight},{r.GatherStarts},{int.PopCount(distinct)},{r.Kills},{r.Level}"));
    }
}
