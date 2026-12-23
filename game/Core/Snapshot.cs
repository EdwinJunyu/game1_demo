using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;

namespace Overlap.Core;

// 只保存游戏规则状态，不序列化 Godot 节点、寻路缓存或进程内引用。
public sealed record Simulation(
    Guid Id,
    int Tick,
    int Hp,
    int Points,
    int Kills,
    int Damage,
    int Pending,
    int Immunity,
    int KeyboardTicks,
    int PadTicks,
    int BlockedTicks,
    int LongestBlock,
    int Blocked,
    int Stun,
    int Next,
    int Wave,
    int Hunters,
    int Serial,
    int LastKill,
    int Shots,
    int LastMark,
    int Repeat,
    int QReady,
    int EReady,
    int RReady,
    int NextShot,
    int FieldEnd,
    int Power,
    int Haste,
    int Resonance,
    int Combo,
    int FeedbackTick,
    int Search,
    int Medical,
    int Level,
    int Gold,
    int XP,
    int Refreshes,
    int Rotation,
    int Received,
    int GatherStarts,
    int GatherTicks,
    bool Pad,
    bool Walking,
    bool DirectSafe,
    Vector2 Player,
    Vector2 Aim,
    Vector2 Field,
    Vector2 RepeatAim,
    double Wall,
    double GatherStart,
    double GatherSeconds,
    float Distance,
    string LastHit,
    string LastAction,
    string Feedback,
    Support ESlot,
    Branch BellForm);
public sealed record Movement(
    int Ticks,
    int Cooldown,
    int Energy,
    int Attempts,
    int Dodges,
    int Crossed,
    int Perfects,
    int Rejected,
    int SprintTicks,
    int LastPerfect,
    int Delay,
    bool Sprinting,
    bool Empowered,
    bool Exhausted,
    bool Crossing,
    Vector2 From,
    Vector2 Direction,
    float Reserve);
public record ExitState(bool Known,bool Closed,bool Locked,int Charge,int Held,int Outside,int Retain);
public record Snapshot(Simulation State,Movement Movement,int[] Threats,int SpawnCalls,int DropCalls,
    bool Closed,ExitState[] Exits,List<Foe> Enemies,List<Pickup> Sites,int Working,Filter Filter,
    List<Vector2> Chests,int[] Regional,int[] Normal,int[] Safe,int[] Starting,int[] Original,
    List<Collection> Acquired,List<Observation> Events,List<Strike> Strikes,List<Burst> Effects,
    List<Wave> Waves,List<string> Build,List<Choice> Offers,List<Hazard>? Hazards=null);

public sealed partial class Mobility
{
    internal Movement Capture()=>new Movement(
            Ticks, Cooldown, Energy, Attempts, Dodges, Crossed, Perfects, Rejected, SprintTicks, LastPerfect, _delay, Sprinting, Empowered, _exhausted, _crossed, From, _direction, _reserve);
    internal int[] Threats(List<Foe> foes)=>foes.Select((f,i)=>_threats.Contains(f)?i:-1).Where(i=>i>=0).ToArray();
    internal void Recover(Movement s,List<Foe> foes,int[] threats)
    {
        Ticks=s.Ticks;
        Cooldown=s.Cooldown;
        Energy=s.Energy;
        Attempts=s.Attempts;
        Dodges=s.Dodges;
        Crossed=s.Crossed;
        Perfects=s.Perfects;
        Rejected=s.Rejected;
        SprintTicks=s.SprintTicks;
        LastPerfect=s.LastPerfect;
        _delay=s.Delay;
        Sprinting=s.Sprinting;
        Empowered=s.Empowered;
        _exhausted=s.Exhausted;
        _crossed=s.Crossing;
        From=s.From;
        _direction=s.Direction;
        _reserve=s.Reserve;
        foreach(int i in threats) _threats.Add(foes[i]);
    }
}

public sealed partial class Run
{
    private int _spawnCalls,_dropCalls;
    public double WallSeconds=>_wall;
    private static readonly JsonSerializerOptions Wire=new(){IncludeFields=true,IgnoreReadOnlyProperties=true};

    internal byte[] Capture()
    {
        if(Kit==null || Result!=null) throw new InvalidOperationException("无可保存的冒险");
        var state=new Simulation(
            Id, Tick, Hp, Points, Kills, Damage, Pending, Immunity, KeyboardTicks, PadTicks, BlockedTicks, LongestBlock, _blocked, _stun, _next, _wave, _hunters, _serial, _lastKill, _shots, _lastMark, _repeat, QReady, EReady, RReady, NextShot, FieldEnd, Power, Haste, Resonance, Combo, FeedbackTick, Search, Medical, Level, Gold, XP, Refreshes, _rotation, Received, GatherStarts, GatherTicks, Pad, _walking, DirectSafe, Player, Aim, Field, _repeatAim, _wall, _gatherStart, GatherSeconds, Distance, LastHit, LastAction, Feedback, ESlot, BellForm);
        var exits=Gates.Select(g=>new ExitState(g.Known,g.Closed,g.Locked,g.Charge,g.Held,g.Outside,g.Retain)).ToArray();
        var data=new Snapshot(state,Motion.Capture(),Motion.Threats(Enemies),_spawnCalls,_dropCalls,
            City.Closed,exits,Enemies,Sites,_working==null?-1:Sites.IndexOf(_working),Filter,
            Chests,Regional,Bag.Normal,Bag.Safe,Bag.Starting,Bag.Original,Acquired,Events,Strikes,Effects,Waves,Build,Offers,Hazards);
        return JsonSerializer.SerializeToUtf8Bytes(data,Wire);
    }

    internal void Restore(byte[] bytes)
    {
        var d=JsonSerializer.Deserialize<Snapshot>(bytes,Wire)??throw new InvalidDataException("冒险数据缺失");
        var s=d.State;
        if(s.Tick<0 || s.Hp<=0 || d.Enemies.Count>Cap || d.Exits.Length!=2 ||
           d.SpawnCalls<0 || d.SpawnCalls>s.Tick || d.DropCalls<0 || d.DropCalls>s.Kills*2)
            throw new InvalidDataException("冒险进度异常");
        Id=s.Id;
        Tick=s.Tick;
        Hp=s.Hp;
        Points=s.Points;
        Kills=s.Kills;
        Damage=s.Damage;
        Pending=s.Pending;
        Immunity=s.Immunity;
        KeyboardTicks=s.KeyboardTicks;
        PadTicks=s.PadTicks;
        BlockedTicks=s.BlockedTicks;
        LongestBlock=s.LongestBlock;
        _blocked=s.Blocked;
        _stun=s.Stun;
        _next=s.Next;
        _wave=s.Wave;
        _hunters=s.Hunters;
        _serial=s.Serial;
        _lastKill=s.LastKill;
        _shots=s.Shots;
        _lastMark=s.LastMark;
        _repeat=s.Repeat;
        QReady=s.QReady;
        EReady=s.EReady;
        RReady=s.RReady;
        NextShot=s.NextShot;
        FieldEnd=s.FieldEnd;
        Power=s.Power;
        Haste=s.Haste;
        Resonance=s.Resonance;
        Combo=s.Combo;
        FeedbackTick=s.FeedbackTick;
        Search=s.Search;
        Medical=s.Medical;
        Level=s.Level;
        Gold=s.Gold;
        XP=s.XP;
        Refreshes=s.Refreshes;
        _rotation=s.Rotation;
        Received=s.Received;
        GatherStarts=s.GatherStarts;
        GatherTicks=s.GatherTicks;
        Pad=s.Pad;
        _walking=s.Walking;
        DirectSafe=s.DirectSafe;
        Player=s.Player;
        Aim=s.Aim;
        Field=s.Field;
        _repeatAim=s.RepeatAim;
        _wall=s.Wall;
        _gatherStart=s.GatherStart;
        GatherSeconds=s.GatherSeconds;
        Distance=s.Distance;
        LastHit=s.LastHit;
        LastAction=s.LastAction;
        Feedback=s.Feedback;
        ESlot=s.ESlot;
        BellForm=s.BellForm;
        // 构造时已消耗相同的出口抽样。随后两个独立流各自只使用一种随机调用。
        for(int i=0;i<d.SpawnCalls;i++) _random.NextSingle();
        for(int i=0;i<d.DropCalls;i++) _drops.Next(2);
        _spawnCalls=d.SpawnCalls;
        _dropCalls=d.DropCalls;
        City=StreetPlan.For(Seed,d.Closed);
        Serviced=d.Events.Any(e=>e.Event=="K02 投影维修");
        Supplied=d.Events.Any(e=>e.Event=="K01 投影补给");
        for(int i=0;i<Gates.Length;i++)
        {
            var g=Gates[i]; var e=d.Exits[i];
            g.Known=e.Known;g.Closed=e.Closed;g.Locked=e.Locked;
            g.Charge=e.Charge;g.Held=e.Held;g.Outside=e.Outside;g.Retain=e.Retain;
        }
        Enemies.Clear();
        Enemies.AddRange(d.Enemies);
        if(d.Hazards!=null) Hazards.AddRange(d.Hazards);
        Motion.Recover(d.Movement,Enemies,d.Threats);
        Sites.Clear();Sites.AddRange(d.Sites);
        if(d.Hazards==null)
        {
            // M4 的西街还是空地。只对旧档修正落在新增五金店墙内的位置。
            Player=City.NearbyFree(Player,Crowd.PlayerRadius);
            foreach(var f in Enemies) f.Foot=City.NearbyFree(f.Foot,Crowd.Radius);
            foreach(var site in Sites) site.At=City.NearbyFree(site.At,8);
        }
        _working=d.Working<0?null:Sites[d.Working];
        Chests.Clear();Chests.AddRange(d.Chests);
        Filter.White=d.Filter.White;Filter.Black=d.Filter.Black;Filter.Highlight=d.Filter.Highlight;
        Filter.Limit=d.Filter.Limit;Filter.Materials=d.Filter.Materials;Filter.MaxCount=d.Filter.MaxCount;
        d.Regional.CopyTo(Regional,0);d.Normal.CopyTo(Bag.Normal,0);d.Safe.CopyTo(Bag.Safe,0);
        d.Starting.CopyTo(Bag.Starting,0);d.Original.CopyTo(Bag.Original,0);
        Motion.Load=Pack.Multipliers(Bag.Weight);
        Acquired.AddRange(d.Acquired);Events.Clear();Events.AddRange(d.Events);
        Strikes.AddRange(d.Strikes);Effects.AddRange(d.Effects);Waves.AddRange(d.Waves);
        Build.AddRange(d.Build);Offers.AddRange(d.Offers);
    }
}
