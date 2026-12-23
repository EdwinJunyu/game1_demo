using System;
using System.Collections.Generic;
using System.Diagnostics;
using V=System.Numerics.Vector2;

namespace Overlap.Core;

internal enum Layer { Body, Avoidance, Attack, Navigation }
internal readonly record struct StepSample(double Total,double Contact,double Nav,double Attack,
    int Visible,int Active,int Kills,int Hits);

// 只由压测入口创建。按固定种子与动作序列加载真实模拟。只补死亡产生的空缺。
internal sealed class Trial(int count,Layer layer,bool slice=false)
{
    public readonly Layer Stage=layer;
    public readonly bool Slice=slice;
    private int _serial;
    public readonly int Count=count;
    public readonly List<StepSample> Samples=new(5600);
    private readonly Random _spawn=new(1729);
    public int Hits;
    public long Nav,Contact,Attack;
    public static long Now => Stopwatch.GetTimestamp();
    private static double Ms(long ticks)=>ticks*1000d/Stopwatch.Frequency;

    // 固定轨迹镜头独立于玩家被挤动的位置。压测边界比视野每侧至少内收一个精灵半径。
    public static V Camera(int tick)
    {
        float angle=tick*MathF.Tau/360;
        return new V(10*MathF.Sin(angle),5*MathF.Cos(angle));
    }

    public Controls Input(int tick)
    {
        // 周期输入，不读取实际帧率或鼠标。短途折返让敌人保持在同一视口内。
        float angle=tick*MathF.Tau/360;
        var move=new V(MathF.Cos(angle*4),MathF.Sin(angle*4))*.28f;
        var aim=new V(MathF.Cos(angle),MathF.Sin(angle));
        return new(move,aim,false);
    }

    public void Fill(Run run)
    {
        int tries=0;
        while(run.Enemies.Count<Count)
        {
            if(++tries>Count*100) throw new InvalidOperationException("压测场地无法容纳指定负载");
            var foot=new V(_spawn.Next(-278,279),_spawn.Next(-138,140));
            if(!run.City.Fits(foot,8) || V.DistanceSquared(foot,run.Player)<36*36) continue;
            bool free=true;
            foreach(var foe in run.Enemies)
                if(V.DistanceSquared(foe.Foot,foot)<13*13) { free=false; break; }
            if(free)
            {
                // M5 以正式敌群比例和技能循环采样，旧分层基准维持原配置。
                var role=Slice?Run.WaveRole(++_serial):Role.Commuter;
                run.Enemies.Add(new(foot){Role=role,Serial=_serial,Life=role switch {
                    Role.Radio=>3,Role.Inspector=>5,Role.Patrol=>10,_=>2}});
            }
        }
    }

    public void Record(Run run,long start)
    {
        Fill(run);
        int visible=0;
        V camera=Camera(run.Tick);
        foreach(var e in run.Enemies)
        {
            e.Foot=V.Clamp(e.Foot,new V(-290,-146),new V(290,152));
            var d=e.Foot-camera;
            if(Math.Abs(d.X)<320 && d.Y>=-180 && d.Y<180) visible++;
        }
        Samples.Add(new(Ms(Now-start),Ms(Contact),Ms(Nav),Ms(Attack),visible,run.Enemies.Count,run.Kills,Hits));
        Contact=Nav=Attack=0;
    }
}
