using System;
using System.Linq;
using System.Numerics;
using Overlap.Core;

internal static class Timing
{
    // 非玩家样本。脚本知道目标位置，逐步瞄准最近可见影怪。输出物理步，便于跨版本比较。
    internal static void Replay()
    {
        Console.WriteLine("schedule,seed,gate,wait_seconds,guard,first_charge_tick,locked_tick,end_tick,outcome,kills,points,hp,blocked_ticks,dodges,perfects,gate_x,gate_y,wall_ticks");
        foreach(int seed in Run.Seeds)
        {
            foreach(int gate in new[]{0,1}) Simulate(seed,Schedule.All[0],gate,0);
            foreach(Schedule plan in Schedule.All)
            {
                Simulate(seed,plan,1,plan.Warning);
                Simulate(seed,plan,1,plan.Warning,true);
            }
        }
    }

    private static void Simulate(int seed,Schedule plan,int exit,int wait,bool mobile=false)
    {
        var r=new Run(seed,plan);
        int wall=0;
        var gate=r.Gates[exit];
        var routes=new Routes();
        routes.Update(r.City,gate.Center);
        while(r.Result==null && r.Tick<(wait+100)*Run.Hz)
        {
            Vector2 move=default;
            if(r.Tick>=wait*Run.Hz && !gate.Contains(r.Player))
            {
                var p=r.City.Trace(r.Player,gate.Center,7)==1 ? gate.Center:routes.Next(r.Player,gate.Center);
                move=p-r.Player;
            }
            bool dodge=false;
            if(mobile && gate.Locked && gate.Contains(r.Player))
            {
                var offset=gate.Center-r.Player;
                var normal=offset.LengthSquared()<1?Vector2.UnitX:Vector2.Normalize(offset);
                // 入圈后绕半径约 46 的小圈，用闪避跨过中心，给 72 px 位移留够余量。
                dodge=offset.Length()>12 && r.Motion.Cooldown==0 && r.Motion.Stamina>=30 &&
                      r.Enemies.Any(e=>e.Windup is >0 and <=6 && Vector2.DistanceSquared(r.Player,e.Target)<22*22);
                move=dodge?normal:new Vector2(-normal.Y,normal.X)+normal*((offset.Length()-46)/14);
            }
            Vector2 aim=default;
            float best=float.MaxValue;
            foreach(var foe in r.Enemies)
            {
                var delta=foe.Foot-r.Player;
                if(foe.Hunter || delta.LengthSquared()>=best || r.City.Trace(r.Player,foe.Foot)<1) continue;
                aim=delta;
                best=delta.LengthSquared();
            }
            Vector2 previous=r.Player;
            int stuck=r.BlockedTicks;
            r.Step(new(move,aim,true,Dodge:dodge,Sprint:!gate.Locked),r.Tick/(double)Run.Hz);
            // 同一步先只对地形投影，区分墙体与敌群造成的堵塞。
            if(stuck!=r.BlockedTicks && !r.Motion.Dodging && move!=Vector2.Zero)
            {
                var d=Vector2.Normalize(move)*(r.Motion.Sprinting?176f:108f)/Run.Hz;
                if(Vector2.Dot(r.City.Slide(previous,d,Crowd.PlayerRadius)-previous,d)<d.LengthSquared()*.2f) wall++;
            }
        }
        int? first=r.Events.FirstOrDefault(e=>e.Event.EndsWith("开始启动"))?.Tick;
        int? locked=r.Events.FirstOrDefault(e=>e.Event.EndsWith(" 锁定"))?.Tick;
        Console.WriteLine($"{plan.Name},{seed},{gate.Name},{wait},{(mobile?"mobile":"still")},{first},{locked},{r.Tick},{r.Result?.Result.ToString()??"Timeout"},{r.Kills},{r.Result?.Score},{r.Hp},{r.BlockedTicks},{r.Motion.Dodges},{r.Motion.Perfects},{gate.Center.X},{gate.Center.Y},{wall}");
    }
}
