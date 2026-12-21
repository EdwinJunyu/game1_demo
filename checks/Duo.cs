using System;
using System.Linq;
using System.Numerics;
using Overlap.Core;

// 共享目标选择算法、升级序列、技能使用条件及时间表。只有角色参数不同。
internal static class Duo
{
    internal static void Compare()
    {
        Console.WriteLine("scene,seed,hero,ticks,kills,level,hp,first_enemy,first_hit_px,mean_hit_px,dodges,mean_gap_ticks,perfects,r_count,r_first_ticks,r_first_target,r_first_px,r_ticks,build");
        foreach(bool pressure in new[]{false,true})
        foreach(int seed in Run.Seeds)
        foreach(var hero in Enum.GetValues<Hero>())
        {
            var r=new Run(seed,Schedule.All[0],kit:new(hero,Technique.Pulse));
            for(int tick=0;tick<10800 && r.Result==null;tick++)
            {
                // 近身对照每隔 20 秒复用同一预警。闪避后向出生点移动。
                if(pressure && tick%1200==300)
                    r.Enemies.Add(new(r.Player+new Vector2(16,0)){Serial=-tick,Windup=6,Target=r.Player});
                var enemy=r.Enemies.Where(e=>r.City.Trace(r.Player,e.Foot)==1)
                    .MinBy(e=>Vector2.DistanceSquared(r.Player,e.Foot));
                var aim=enemy==null?Vector2.UnitX:enemy.Foot-r.Player;
                // 近身威胁优先闪避，主动技能仅在有效距离内使用。
                bool dodge=r.Enemies.Any(f=>f.Windup is >0 and <=6 && Vector2.Distance(r.Player,f.Target)<22)
                           && r.Motion.Cooldown==0 && r.Motion.Stamina>=30;
                var move=dodge?-aim:-r.Player*.03f;
                bool cast=r.Motion.Energy==100 && r.Tick>=r.RReady && enemy!=null &&
                          (!r.Close || aim.Length()<=145);
                r.Step(new(move,aim,false,Dodge:dodge,
                    Q:!cast && !dodge && aim.Length() is >20 and <55 && r.Tick>=r.QReady && r.Motion.Stamina>=45,
                    E:aim.Length() is >90 and <170 && r.ESlot!=Support.None && r.Tick>=r.EReady,R:cast),tick/60d);
                if(r.Offer()) r.Choose(r.Level==3?1:0);
            }
            var first=r.Strikes.First();
            var dodges=r.Events.Where(e=>e.Event=="起闪").Select(e=>e.Tick).ToArray();
            var ults=r.Strikes.Where(s=>s.Action=="R").DistinctBy(s=>s.Tick).ToArray();
            var gap=dodges.Length<2?"":((dodges[^1]-dodges[0])/(double)(dodges.Length-1)).ToString("F1");
            var initial=ults.FirstOrDefault();
            Console.WriteLine($"{(pressure?"pressure":"street")},{seed},{hero},{r.Tick},{r.Kills},{r.Level},{r.Hp},{first.Target},{first.Distance},{r.Strikes.Average(s=>s.Distance):F1},{dodges.Length},{gap},{r.Motion.Perfects},{ults.Length},{initial?.Tick},{initial?.Target},{initial?.Distance},{string.Join('|',ults.Select(x=>x.Tick))},{string.Join('|',r.Build)}");
        }
    }
}
