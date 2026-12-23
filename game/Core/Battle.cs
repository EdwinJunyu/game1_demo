using System;
using System.Collections.Generic;
using System.Linq;
using V=System.Numerics.Vector2;

namespace Overlap.Core;

public enum Hero { Ember, Prism }
public enum Technique { Blink, Pulse }
public enum Support { None, Frost, Shock }
public enum Branch { Single, Fan, Pierce, Echo, Return }
public record Loadout(Hero Hero,Technique Q);
public record Strike(int Tick,string Action,int Target,float Distance,bool Marked);
public record Wave(V Center,float Radius,int Start,string Kind);

public sealed partial class Run
{
    // 未指定配置的运行保留 M1 回放、训练与基准的原始规则。
    public Loadout? Kit { get; }
    public Support ESlot { get; internal set; }
    public Branch BellForm { get; internal set; }
    public int QReady,EReady,RReady,NextShot,FieldEnd;
    public int Power, Haste, Resonance;
    public int Combo { get; private set; }
    public V Field;
    public readonly List<Strike> Strikes=[];
    public readonly List<Wave> Waves=[];
    private int _serial,_lastKill=-200,_shots,_lastMark=-200,_repeat;
    private V _repeatAim;
    public bool Close => Kit?.Hero==Hero.Ember;
    public bool InsideField(Foe f)=>Tick<FieldEnd && V.DistanceSquared(Field,f.Foot)<=92*92;
    public string Feedback { get; private set; }="";
    public int FeedbackTick { get; private set; }
    public void Hint(string message) { Feedback=message; FeedbackTick=Tick; }

    // 强敌需累计三次。打断前摇时同时清理旧落点判定。
    internal void Control(Foe f)
    {
        if(++f.Buildup<(f.Hunter?3:1)) return;
        f.Buildup=0;
        f.StunUntil=Tick+(f.Hunter?24:60);
        f.Windup=0;
    }

    private void DamageEnemy(Foe f,int amount,string source)
    {
        float range=V.Distance(Player,f.Foot);
        Strikes.Add(new(Tick,source,f.Serial,MathF.Round(range,1),f.MarkUntil>Tick));
        f.Flash=4;
        Effects.Add(new(f.Foot-new V(0,12),Aim,Tick,true));
        if(f.Hunter) return;
        Damage+=Math.Min(f.Life,amount);
        f.Life-=amount;
        if(f.Life>0) return;
        Enemies.Remove(f);
        if(f.Role==Role.Conductor)
        {
            Note("末班车长击破");
            Reward(12);
            if(!Stranded) Sites.Add(new(f.Foot,2,1,Source.Relic));
        }
        else Drop(f);
        Reward(1);
        Kills++;
        Combo=Tick-_lastKill<=100?Combo+1:1;
        _lastKill=Tick;
        if(Combo%4==0) Motion.Gain(6);
    }

    private void Ring(V center,float radius,int damage,string tag)
    {
        Waves.Add(new(center,radius,Tick,tag));
        foreach(var f in Enemies.OrderBy(f=>V.DistanceSquared(center,f.Foot)).ToArray())
        {
            if(V.DistanceSquared(center,f.Foot)>radius*radius || City.Trace(center,f.Foot)<1) continue;
            Control(f);
            DamageEnemy(f,damage,tag);
        }
    }

    private void Skills(Controls input)
    {
        Waves.RemoveAll(w=>Tick-w.Start>=20);
        if(Tick-_lastKill>100) Combo=0;
        if(_repeat==Tick) Volley(_repeatAim,false,false,true);
        if(Tick<FieldEnd && (FieldEnd-Tick)%45==0)
            foreach(var f in Enemies) if(InsideField(f)) Control(f);
        // 视线中最远的敌人先挂印，普攻命中可以续印并蓄能。
        if(!Close && Tick%30==1)
        {
            var far=Enemies.Where(f=>V.Distance(Player,f.Foot)<=365 && V.Dot(f.Foot-Player,Aim)>V.Distance(Player,f.Foot)*.86f &&
                City.Trace(Player,f.Foot)==1).MaxBy(f=>V.DistanceSquared(Player,f.Foot));
            if(far!=null) far.MarkUntil=Tick+180;
        }
        if(input.R)
        {
            if(Tick<RReady) Hint("大招冷却中");
            else if(Motion.Energy<100) Hint("需要 100 能量");
            else if(Close && !Enemies.Any(f=>V.Distance(Player,f.Foot)<=145 && City.Trace(Player,f.Foot)==1))
                Hint("靠近敌人再释放破阵");
            else if(!Close && !Enemies.Any(f=>V.Distance(Player,f.Foot)<=440 && City.Trace(Player,f.Foot)==1))
                Hint("射程内没有目标");
            else
            {
                Motion.SpendEnergy();
                RReady=Tick+480;
                Note("R 大招");
                if(Close) Ring(Player,145,6+Power,"R");
                else Chain();
            }
        }
        if(input.Q)
        {
            if(Tick<QReady) Hint("Q 冷却中");
            else if(Motion.Dodging) Hint("闪避结束后可释放");
            else if(!Motion.Spend(15)) Hint("Q 需要 15 体力");
            else
            {
                bool blink=Kit!.Q==Technique.Blink,boost=Motion.TakeBoost();
                QReady=Tick+(blink?180:240)-(_circuit?30:0);
                if(blink)
                {
                    V start=Player,dir=input.Move==V.Zero?Aim:V.Normalize(input.Move);
                    for(int i=0;i<16;i++) Player=City.Slide(Player,dir*6,Crowd.PlayerRadius);
                    Effects.Add(new(start-new V(0,12),Player-new V(0,12),Tick,false,true));
                }
                Ring(Player,blink?60:105,2+Power+(boost?2:0),"Q");
                Note(boost?"强化 Q":"Q");
            }
        }
        if(input.E)
        {
            if(ESlot==Support.None) Hint("升级后选择 E 技能");
            else if(Tick<EReady) Hint("E 冷却中");
            else
            {
                EReady=Tick+360;
                bool boost=Motion.TakeBoost();
                bool frost=ESlot==Support.Frost;
                V target=Player+Aim*(frost?95:150);
                Field=V.Lerp(Player,target,City.Trace(Player,target)*.99f);
                FieldEnd=frost?Tick+210:Tick;
                Ring(Field,frost?92:120,(frost?1:3)+Resonance+(boost?2:0),"E");
                Note(boost?"强化 E":"E");
            }
        }
    }

    // 远端优先跳向已标记目标，每个敌人最多命中一次，不能隔墙跳跃。
    private void Chain()
    {
        var used=new HashSet<Foe>();
        V at=Player;
        for(int i=0;i<14;i++)
        {
            var next=Enemies.Where(f=>!used.Contains(f) && V.Distance(at,f.Foot)<=(i==0?440:210)
                && City.Trace(at,f.Foot)==1).OrderByDescending(f=>f.MarkUntil>Tick)
                .ThenByDescending(f=>V.Distance(Player,f.Foot)).FirstOrDefault();
            if(next==null) break;
            used.Add(next);
            Effects.Add(new(at-new V(0,12),next.Foot-new V(0,12),Tick,false,true));
            at=next.Foot;
            Waves.Add(new(at,32,Tick,"R"));
            Control(next);
            DamageEnemy(next,4+Resonance,"R");
        }
    }

    private void Bell()
    {
        // 留半秒给主动技能，避免自动射击在闪避结束瞬间抢走强化。
        if(Motion.Empowered && Tick-Motion.LastPerfect<30) return;
        NextShot=Tick+Math.Max(5,8-Haste);
        Volley(Aim,Motion.TakeBoost(),++_shots%7==0,false);
        if(BellForm is Branch.Echo or Branch.Return)
        {
            _repeat=Tick+4;
            _repeatAim=Aim;
        }
    }

    private void Volley(V aim,bool boost,bool crit,bool repeat)
    {
        bool fan=BellForm is Branch.Fan or Branch.Echo;
        bool pierce=BellForm is Branch.Pierce or Branch.Return;
        for(int i=fan?-1:0;i<=(fan?1:0);i++)
        {
            V dir=aim*MathF.Cos(.24f*i)+new V(-aim.Y,aim.X)*MathF.Sin(.24f*i);
            float length=365*City.Trace(Player,Player+dir*365);
            var hits=Enemies.Where(f=>{
                V d=f.Foot-Player;
                float t=V.Dot(d,dir);
                return t>=-4 && t<=length && (d-dir*t).Length()<=(boost?22:12);
            }).OrderBy(f=>V.Dot(f.Foot-Player,dir)).ToArray();
            if(!pierce && hits.Length>0) length=Math.Max(0,V.Dot(hits[0].Foot-Player,dir));
            Mine(dir,length);
            V start=Player-new V(0,12),end=start+dir*length;
            bool back=repeat && pierce;
            Effects.Add(new(back?end:start,back?start:end,Tick,false,boost||repeat));
            if(back) Array.Reverse(hits);
            foreach(var f in hits)
            {
                float range=V.Distance(f.Foot,Player);
                if(!Close)
                {
                    if(Tick-_lastMark<=90) Motion.Gain(range>=100?7:2);
                    _lastMark=Tick;
                    f.MarkUntil=Tick+180;
                }
                // 测试标签「声波 × 冷凝」引发碎冰，沿用同一强敌控制阈值。
                if(InsideField(f))
                {
                    Control(f);
                    Waves.Add(new(f.Foot,20,Tick,"ice"));
                }
                if(crit) Motion.Gain(4);
                int amount=1+Power+Resonance+(boost?2:0)+(crit?1:0);
                if(Close && range<70) amount++;
                DamageEnemy(f,amount,repeat?"echo":"bell");
                if(!pierce) break;
            }
        }
    }
}
