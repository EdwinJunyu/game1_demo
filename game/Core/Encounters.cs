using System;
using System.Collections.Generic;
using System.Linq;
using V=System.Numerics.Vector2;

namespace Overlap.Core;

public enum Role { Commuter, Radio, Inspector, Patrol, Conductor, World }
public enum HazardKind { Signal, Barrier, Echo, Burn, Delayed }
public record Hazard(int Source,HazardKind Kind,V At,V End,int Start,int Until,int Damage)
{
    public V Projectile(int tick)=>V.Lerp(At,End,Math.Clamp((tick-Start)/(float)(Until-Start),0,1));
}

public sealed partial class Run
{
    public static readonly V Platform=new(548,-126);
    public readonly List<Hazard> Hazards=[];
    private bool _station,_worldTrial,_worldSpawned;
    private const int WorldSource=-2;
    public Foe? Conductor=>Enemies.Find(e=>e.Role==Role.Conductor);
    public bool Cleared=>Events.Exists(e=>e.Event=="末班车长击破");

    // 只在新冒险生成驻守者。恢复时使用存档中的实体列表，击败后没有刷新路径。
    private void Station()
    {
        _station=true;
        Enemies.Add(new(Platform){Serial=-1,Role=Role.Conductor,Life=90});
    }
    internal static Role WaveRole(int serial)=>serial%23==0?Role.Patrol:
        serial%13==0?Role.Inspector:serial%7==0?Role.Radio:Role.Commuter;

    // 世界 Boss 只用于独立规则场景，复用正式伤害、移动、结算顺序。
    internal static Run WorldTrial(Schedule plan)
    {
        var r=new Run(1729,plan,kit:new(Hero.Ember,Technique.Pulse)){_worldTrial=true};
        r.Tick=(plan.Collapse-300)*Hz-1;
        return r;
    }
    internal void ApproachCollapse()
    {
        if(!_worldTrial || !_worldSpawned) throw new InvalidOperationException();
        Tick=Plan.Collapse*Hz-2;
    }

    private void WorldClock()
    {
        if(Tick==Plan.Collapse*Hz)
        {
            ClearWorld();
            Note("世界信号消散");
        }
        else if(!_worldSpawned && Tick==(Plan.Collapse-300)*Hz)
        {
            SummonWorld();
        }
    }
    private void ClearWorld()
    {
        Enemies.RemoveAll(e=>e.Serial==WorldSource);
        Hazards.RemoveAll(h=>h.Source==WorldSource);
    }
    private void SummonWorld()
    {
        _worldSpawned=true;
        var at=City.NearbyFree(Player+new V(Player.X>900?-145:145,20),8);
        Enemies.Add(new(at){Role=Role.World,Serial=WorldSource,Life=9999});
        Note("世界信号出现");
    }

    public static bool Blocking(Foe e)=>e.Role==Role.Patrol || e.Role==Role.Conductor && e.Pattern%2==1;
    public static V Rail(Foe e)=>e.Pattern%4==3?new V(0,64):new V(64,0);
    private static float LaneDistance(V point,V a,V b)
    {
        var d=b-a;
        return V.Distance(point,a+d*Math.Clamp(V.Dot(point-a,d)/Math.Max(.001f,d.LengthSquared()),0,1));
    }
    private void Impact(int damage,string cause)
    {
        if(Invincible || Immunity>0 || Motion.Dodging || Hp<=0) return;
        LastHit=cause;
        Received+=Math.Min(Hp,damage);
        Hp=Math.Max(0,Hp-damage);
        if(_trial!=null) { _trial.Hits++;if(Hp<=25) Hp=100; }
        Immunity=52;
        _stun=18;
        Note(cause);
    }

    private bool Special(Foe e)
    {
        bool boss=e.Role==Role.Conductor;
        float range=V.Distance(e.Foot,Player);
        if(boss && V.Distance(Platform,Player)>265)
        {
            e.Windup=0;
            var home=Platform-e.Foot;
            if(home.Length()>1) e.Foot=City.Slide(e.Foot,V.Normalize(home),Crowd.Radius);
            return true;
        }
        if(e.Windup==0)
        {
            if(range>(e.Role==Role.Inspector?148:232) || City.Trace(e.Foot,Player,7)<1) return false;
            e.Windup=boss?64:e.Role==Role.Radio?40:50;
            e.Target=Player;
            if(!Blocking(e) && range>1)
            {
                V end=Player+(Player-e.Foot)/range*30;
                e.Target=V.Lerp(e.Foot,end,City.Trace(e.Foot,end,7)*.99f);
            }
            return true;
        }
        if(--e.Windup>0) return true;
        e.Recover=boss?55:90;
        if(Blocking(e))
        {
            var rail=Rail(e);
            Hazards.Add(new(e.Serial,HazardKind.Barrier,e.Target-rail,e.Target+rail,Tick,Tick+110,boss?19:12));
        }
        else if(e.Role is Role.Radio or Role.World)
        {
            Hazards.Add(new(e.Serial,HazardKind.Signal,e.Foot,e.Target,Tick,Tick+58,12));
            if(e.Role==Role.World)
            {
                Hazards.Add(new(e.Serial,HazardKind.Delayed,e.Target,e.Target,Tick+75,Tick+76,12));
                Hazards.Add(new(e.Serial,HazardKind.Burn,Player,Player,Tick+22,Tick+160,4));
            }
        }
        else
        {
            var from=e.Foot;
            var end=V.Lerp(from,e.Target,City.Trace(from,e.Target,7)*.99f);
            if(LaneDistance(Player,from,end)<(boss?17:12))
                Impact(boss?24:15,boss?"末班车长 · 贯轨":"检票员 · 冲锋");
            e.Foot=end;
            Effects.Add(new(from,end,Tick,false,true));
        }
        e.Pattern++;
        return true;
    }

    private void ResolveHazards()
    {
        for(int i=Hazards.Count-1;i>=0;i--)
        {
            var h=Hazards[i];
            if(Tick>=h.Until) { Hazards.RemoveAt(i);continue; }
            if(Tick<h.Start) continue;
            switch(h.Kind)
            {
                case HazardKind.Signal:
                    if(V.Distance(Player,h.Projectile(Tick))<12)
                    {
                        Impact(h.Damage,"广播灵 · 音弹");
                        Hazards.RemoveAt(i);
                    }
                    break;
                case HazardKind.Barrier:
                    if(LaneDistance(Player,h.At,h.End)<11) Impact(h.Damage,"站台封锁");
                    break;
                case HazardKind.Delayed:
                    Hazards[i]=new(h.Source,HazardKind.Echo,h.At,h.End,Tick+1,Tick+64,h.Damage);
                    break;
                case HazardKind.Echo:
                    if(V.Distance(Player,h.At)<30) Impact(h.Damage,"回音");
                    break;
                case HazardKind.Burn:
                    if((Tick-h.Start)%30==0) Impact(h.Damage,"残响");
                    break;
            }
        }
    }
}
