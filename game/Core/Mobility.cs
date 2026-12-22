using System;
using System.Collections.Generic;
using V=System.Numerics.Vector2;

namespace Overlap.Core;

public sealed partial class Mobility
{
    public const int Duration=12, PerfectWindow=7, Price=30;
    public int Ticks { get; private set; }
    public int Cooldown { get; private set; }
    public bool Dodging => Ticks>0;
    public bool Sprinting { get; private set; }
    public bool Empowered { get; private set; }
    public float Stamina => _reserve/(float)Run.Hz;
    public int Energy { get; private set; }
    public int Attempts { get; private set; }
    public int Dodges { get; private set; }
    public int Crossed { get; private set; }
    public int Perfects { get; private set; }
    public int Rejected { get; private set; }
    public int SprintTicks { get; private set; }
    public int LastPerfect { get; private set; }=-100;
    public V From { get; private set; }
    private V _direction;
    private float _reserve=100*Run.Hz;
    private int _delay;
    public (float Speed,float Cost,float Regen) Load=(1,1,1);
    public float DodgePrice=>Price*Load.Cost;
    private bool _exhausted,_crossed;
    private readonly HashSet<Foe> _threats=[];

    internal void PrimeLow() { _reserve=Price*Run.Hz; _delay=144; }

    public V Move(Controls input,V move,V aim,V at,List<Foe> enemies,Action<string> note)
    {
        if(Ticks>0) Ticks--;
        if(Cooldown>0) Cooldown--;
        if(_delay>0) _delay--;
        if(input.Dodge)
        {
            Attempts++;
            if(Cooldown>0 || Stamina<DodgePrice)
            {
                Rejected++;
                note(Cooldown>0?"闪避冷却":"闪避体力不足");
            }
            else
            {
                Dodges++;
                Ticks=Duration;
                Cooldown=32;
                _reserve-=DodgePrice*Run.Hz;
                _delay=45;
                From=at;
                _direction=move==V.Zero?aim:V.Normalize(move);
                _crossed=false;
                _threats.Clear();
                // 记录起闪时仍会命中原位置的攻击，到实际落击时只奖励一次。
                foreach(var e in enemies)
                    if(e.Windup is >0 and <=PerfectWindow && V.DistanceSquared(at,e.Target)<=22*22)
                        _threats.Add(e);
                note("起闪");
            }
        }
        Sprinting=!Dodging && input.Sprint && move!=V.Zero && !_exhausted && _reserve>=24*Load.Cost;
        if(Sprinting)
        {
            SprintTicks++;
            _reserve-=24*Load.Cost;
            _delay=33;
        }
        else if(!Dodging && _delay==0) _reserve=Math.Min(100*Run.Hz,_reserve+26*Load.Regen);
        if(_reserve<24*Load.Cost) _exhausted=true;
        if(Stamina>=DodgePrice) _exhausted=false;
        return Dodging ? _direction*6 : move*((Sprinting?176f:108f)*Load.Speed/Run.Hz);
    }

    public void Track(V player,List<Foe> enemies,Action<string> note)
    {
        if(!Dodging || _crossed) return;
        // 要求敌人已从前方越过身后，且其脚底确实在这次位移的走廊内。
        V travel=player-From;
        if(travel.LengthSquared()<Crowd.Contact*Crowd.Contact) return;
        V axis=V.Normalize(travel);
        foreach(var e in enemies)
        {
            V offset=e.Foot-From;
            float along=V.Dot(offset,axis);
            if(along<=0 || along>=travel.Length() || (offset-axis*along).LengthSquared()>Crowd.Contact*Crowd.Contact) continue;
            _crossed=true;
            Crossed++;
            note("穿群");
            break;
        }
    }

    public void Evade(Foe source,int tick,Action<string> note)
    {
        if(!_threats.Contains(source)) return;
        _threats.Clear();
        Perfects++;
        LastPerfect=tick;
        Energy=Math.Min(100,Energy+25);
        Empowered=true;
        note("完美闪避");
    }

    public void Restore(int amount)=>_reserve=Math.Min(100*Run.Hz,_reserve+amount*Run.Hz);
    public void Gain(int amount) => Energy=Math.Min(100,Energy+amount);
    public bool SpendEnergy()
    {
        if(Energy<100) return false;
        Energy=0;
        return true;
    }

    public bool Spend(int amount)
    {
        if(Stamina<amount*Load.Cost) return false;
        _reserve-=amount*Load.Cost*Run.Hz;
        _delay=45;
        return true;
    }

    public bool TakeBoost()
    {
        bool boost=Empowered;
        Empowered=false;
        return boost;
    }
}
