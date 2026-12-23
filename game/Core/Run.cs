using System;
using System.Numerics;
using System.Collections.Generic;
using System.Linq;

namespace Overlap.Core;

public sealed class Foe(Vector2 foot, bool hunter = false)
{
    public Vector2 Foot = foot, Target;
    public readonly bool Hunter = hunter;
    public int Home=Run.Region(foot);
    public int Windup, Recover, Flash;
    public int Life = 2;
    public Role Role;
    public int Pattern;
    public int Recheck, MarkUntil, StunUntil, Buildup, Serial;
    public bool Detour;
    public Vector2 Direction;
}

public readonly record struct Controls(Vector2 Move, Vector2 Aim, bool Activate, bool Confirm = false,
                                       bool Dodge = false, bool Sprint = false, bool Pad = false, bool Q=false, bool E=false, bool R=false, bool Heal=false);
public readonly record struct Burst(Vector2 At, Vector2 End, int Tick, bool Hit, bool Charged=false);

public sealed partial class Run
{
    public const int Hz = 60;
    public static readonly int[] Seeds = [1729, 2861, 4133, 6299, 8111];
    public static readonly Vector2 Limit = new(1120, 720);
    public Guid Id { get; private set; } = Guid.NewGuid();
    public readonly int Seed, Cap;
    public readonly Schedule Plan;
    public readonly Gate[] Gates;
    public StreetPlan City { get; private set; } = StreetPlan.Open;
    public readonly Routes Paths = new();
    private readonly Crowd _crowd = new();
    public readonly Mobility Motion=new();
    private bool _walking;
    public int KeyboardTicks { get; private set; }
    public int PadTicks { get; private set; }
    public bool Pad { get; private set; }
    public int BlockedTicks { get; private set; }
    public int LongestBlock { get; private set; }
    private int _blocked;
    public readonly List<Foe> Enemies = [];
    public readonly List<Observation> Events = [];
    public readonly List<Burst> Effects = [];
    public int Tick { get; private set; }
    public int Hp { get; private set; } = 100;
    public int Kills { get; private set; }
    public int Points { get; private set; }
    public int Damage { get; private set; }
    public int Pending { get; private set; }
    public int Immunity { get; private set; }
    public Vector2 Player { get; private set; }
    public Vector2 Aim { get; private set; } = Vector2.UnitX;
    public Receipt? Result { get; private set; }
    public bool Overlap => Tick >= Plan.Collapse * Hz;
    public bool Warning => Tick >= Plan.Warning * Hz;
    public bool Stranded => Gates.All(g => g.Closed && !g.Locked);
    public bool CanAbandon => Stranded && Hp > 0 && Result == null;
    public Gate? Locked => Gates.FirstOrDefault(g => g.Locked);
    public string Phase => Stranded ? "绝境" : Overlap ? "完全重叠" : Warning ? "临界预警" : "探索";
    private readonly Random _random;
    private int _stun, _next, _wave, _hunters;
    private double _wall;
    private readonly bool _combat;
    private Trial? _trial;
    internal static Run Load(Trial trial)
    {
        var run=new Run(1729,Schedule.All[0],kit:trial.Slice?new(Hero.Ember,Technique.Pulse):null) { _trial=trial };
        if(trial.Slice)
        {
            run.Projection=run.Forge=true;
            foreach(var gate in run.Gates) gate.Known=true;
        }
        trial.Fill(run);
        return run;
    }

    public Run(int seed, Schedule plan, int cap = 500, bool combat = true, bool pad = false, Loadout? kit=null, Depot? depot=null, Slot? slot=null)
    {
        Kit=kit;
        Seed=seed;
        City=StreetPlan.For(seed,false);
        if(slot!=null)
        {
            depot=slot.Home;
            Prepare(slot);
            if(combat) Station();
        }
        if(kit!=null)
        {
            if(depot?.Broken==true) throw new InvalidOperationException("请先修理装备");
            Bag.Supply(4,Math.Min(2,depot?.Stock[4]??2));
            if(depot!=null) Durability=(int[])depot.Condition.Clone();
        }
        Pad = pad;
        Cap = cap;
        Plan = plan;
        _combat = combat;
        _random = new Random(seed);
        int side = _random.Next(2) == 0 ? -1 : 1;
        Gates = [new("A", City.GateSite(new(side * _random.Next(430, 850), _random.Next(220, 510))), plan.First),
                 new("B", City.GateSite(new(-side * _random.Next(430, 850), -_random.Next(220, 510))), plan.Last)];
        if(kit!=null) Layout();
        Note("出发");
    }

    public bool Drilling { get; private set; }

    public static Run Drill(int trial,bool pad=false)
    {
        // 独立演练。冻结陪练的追踪和普攻，保留真实移动、接触、前摇、落击和闪避。
        var r=new Run(Seeds[0],Schedule.All[0],8) { Drilling=true };
        for(int i=0;i<8;i++)
        {
            float angle=i*MathF.Tau/8;
            r.Enemies.Add(new(new Vector2(MathF.Cos(angle),MathF.Sin(angle))*18)
                          {Recover=i==0 && trial!=0 ? 72 : 300});
        }
        if(trial>=8) r.Motion.PrimeLow();
        // 先摆好八名陪练与初始体力，再记录演练开始时的设备和威胁。
        r.Pad=pad;
        r.Events.Clear();
        r.Note("出发");
        return r;
    }

    public bool SetStore(int state)
    {
        if(state==0 && (StreetPlan.Door.Inside(Player,Crowd.PlayerRadius) ||
                        Enemies.Any(e=>StreetPlan.Door.Inside(e.Foot,Crowd.Radius)))) return false;
        City=StreetPlan.For(Seed,state==0);
        foreach(var e in Enemies) e.Recheck=0;
        return true;
    }

    public void Mark(bool bored)
    {
        string label = bored ? "首次无聊" : "首次想撤";
        if (Result == null && !Events.Any(e => e.Event == label)) Note(label);
    }

    private void Note(string label)
    {
        if(label is "起闪" or "医疗开始" or "搜箱完成" or "Q" or "E" or "R 大招" or "强化 Q" or "强化 E"
           || label.EndsWith("开始启动") || label.EndsWith("离区") || label.EndsWith("锁定") ||
           label.StartsWith("升级 ") || label.StartsWith("购买 ") ||
           label.StartsWith("拾取") || label.StartsWith("转移") || label.StartsWith("丢弃") || label.StartsWith("采集"))
            LastAction=label;
        Events.Add(new(label, Tick, _wall, Estimate, Hp,
        Pad?"手柄":"键鼠",Motion.Stamina,Motion.Energy,
        Enemies.Count(e => Vector2.DistanceSquared(e.Foot, Player) < 160 * 160), Phase,
        Gates.Select(g => $"{g.Name} {(g.Known ? "已知" : "未知")} {(g.Closed ? "关闭" : "开放")} {(g.Locked ? "锁定" : "未锁")} 启动{g.Charge} 坚守{g.Held} 距离{Vector2.Distance(Player, g.Center):0}").ToArray()));
    }

    private void Finish(Ending outcome)
    {
        if (Result != null) return;
        StopGather();
        Note(outcome.ToString());
        if(Kit!=null) Manifest=Preview(outcome);
        Result = new(Id, outcome, Tick, _wall, Kills, Estimate,
            Manifest?.Score ?? (outcome==Ending.Escaped?Points:0),Damage,Received);
        Gold=XP=0;
        Points = 0;
    }

    public void Step(Controls input, double wallSeconds)
    {
        if (Result != null) return;
        long stepStart=_trial==null ? 0 : Trial.Now;
        Tick++;
        if(_worldTrial || Testing && Tick==Plan.Collapse*Hz) WorldClock();
        _wall = wallSeconds;
        var move = input.Move;
        if(Kit!=null)
        {
            if(move!=Vector2.Zero && !_walking) LastAction="移动";
            _walking=move!=Vector2.Zero;
            if(input.Sprint && _walking && !Motion.Sprinting) LastAction="尝试冲刺";
        }
        if (move.LengthSquared() > 1) move = Vector2.Normalize(move);
        Vector2 before=Player;
        Pad=input.Pad;
        if(Pad) PadTicks++; else KeyboardTicks++;
        if (input.Aim.LengthSquared() > .0001f) Aim = Vector2.Normalize(input.Aim);
        Motion.Load=Pack.Multipliers(Kit==null?0:Bag.Weight);
        var delta=Motion.Move(input,move,Aim,Player,Enemies,Note);
        if(!Motion.Dodging && (Medical>0 || GatheringPlant)) delta*=.4f;
        long contact=_trial==null?0:Trial.Now;
        Player=Crowd.MovePlayer(City,Enemies,Player,delta,Motion.Dodging);
        if(_trial!=null) _trial.Contact+=Trial.Now-contact;
        Motion.Track(Player,Enemies,Note);

        if(delta!=Vector2.Zero && Vector2.Dot(Player-before,delta)<delta.LengthSquared()*.2f)
        {
            BlockedTicks++;
            LongestBlock=Math.Max(LongestBlock,++_blocked);
        }
        else _blocked=0;

        // 顺序固定为关门、伤害与死亡、撤离进度、放弃确认。迟到的操作不能覆盖结果。
        foreach (var g in Gates)
        {
            bool reveal = Warning || (Tick >= (Plan.Warning - 180) * Hz && g == Gates[0]);
            bool seen = g.Known;
            g.UpdateClock(Tick, Player, reveal);
            if (!seen && g.Known) Note(g.Name + " 发现");
            if (Tick == g.Deadline) Note(g.Name + " 关闭");
        }
        if(Kit!=null) Skills(input);
        Immunity = Math.Max(0, Immunity - 1);
        _stun = Math.Max(0, _stun - 1);
        if (_combat)
        {
            if(!Drilling && !_worldTrial && _trial==null) Spawn();
            Layer stage=_trial?.Stage??Layer.Navigation;
            long phase=_trial==null?0:Trial.Now;
            if(stage==Layer.Navigation && Enemies.Count>0) Paths.Update(City,Player);
            if(_trial!=null && stage==Layer.Navigation) _trial.Nav=Trial.Now-phase;
            Chase(stage);
            if(Hazards.Count!=0) ResolveHazards();
            if(Close && Motion.LastPerfect==Tick) Motion.Gain(25);
            if(_trial!=null) phase=Trial.Now;
            _crowd.Resolve(City,Enemies,Player,Motion.Ticks>1,stage>=Layer.Avoidance);
            if(_trial!=null) { _trial.Contact+=Trial.Now-phase; phase=Trial.Now; }
            if (Hp <= 0) { Finish(Ending.Killed); return; }
            if (stage>=Layer.Attack && !Drilling && !Motion.Dodging && (Kit==null ? Tick%8==1 : Tick>=NextShot))
            {
                if(Kit==null) Fire(); else Bell();
            }
            if(_trial!=null && stage>=Layer.Attack) _trial.Attack+=Trial.Now-phase;
            Effects.RemoveAll(b => Tick - b.Tick >= 9);
        }

        if(Kit!=null)
        {
            Distance+=Vector2.Distance(before,Player);
            if(Tick%6==0) Sweep();
            Interact(input,move);
        }
        foreach (var g in Gates)
        {
            bool wasLocked = g.Locked, away = g.Outside > 0;
            int charge = g.Charge;
            bool start = input.Activate && !Busy && !input.Q && !Motion.Dodging && move == Vector2.Zero && Locked == null;
            bool success = g.Advance(g.Contains(Player), start, _stun > 0);
            if (charge == 0 && g.Charge > 0) Note(g.Name + " 开始启动");
            if (charge > 0 && _stun == 18) Note(g.Name + " 受击中断");
            if (wasLocked != g.Locked) Note(g.Name + (g.Locked ? " 锁定" : " 失去资格"));
            if (wasLocked && g.Locked && away != (g.Outside > 0))
                Note(g.Name + (away ? " 离区" : " 返回"));
            if (success) { Finish(Ending.Escaped); return; }
        }
        _trial?.Record(this,stepStart);
        if (input.Confirm && CanAbandon) Finish(Ending.Abandoned);
    }

    private void Spawn()
    {
        // 队列计数保留超出上限的请求，绝不为新请求清除存活敌人。
        int minute = Tick / (Hz * 60);
        if (Tick >= _next)
        {
            int extra = Locked is { } gate ? (gate.Closed ? 3 : 1) : 0;
            Pending += (Tick == 1 ? 6 : 1) + extra + (Overlap ? 2 : 0);
            _next = Tick + Math.Max(16, 48 - minute * 2);
        }
        if (Tick / (Hz * 60) > _wave)
        {
            _wave++;
            Pending += 8 + _wave;
        }
        if (Overlap && (Tick - Plan.Collapse * Hz) % (Hz * 30) == 0) _hunters++;
        if (Enemies.Count >= Cap || (Pending == 0 && _hunters == 0)) return;
        _spawnCalls++;
        float angle = _random.NextSingle() * MathF.Tau;
        var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        float distance = Tick <= 6 ? 128 + Tick * 6 : 195 + MathF.Abs(dir.X) * 155;
        var loc = Player + dir * distance;
        if (Math.Abs(loc.X) > Limit.X || Math.Abs(loc.Y) > Limit.Y)
        {
            // 角落分别反射越界轴，避免敌人生成在边界之外。
            if (Math.Abs(loc.X)>Limit.X) loc.X=Player.X-dir.X*distance;
            if (Math.Abs(loc.Y)>Limit.Y) loc.Y=Player.Y-dir.Y*distance;
        }
        loc=City.NearbyFree(loc,Crowd.Radius);
        foreach(var e in Enemies)
            if(Vector2.DistanceSquared(e.Foot,loc)<13*13) return;
        _serial++;
        var role=_station && _hunters==0?WaveRole(_serial):Role.Commuter;
        Enemies.Add(new(loc,_hunters>0){Serial=_serial,Role=role,Life=role switch {
            Role.Radio=>3,Role.Inspector=>5,Role.Patrol=>10,_=>2}});
        if (_hunters > 0) _hunters--; else Pending--;
    }

    private void Chase(Layer stage)
    {
        foreach (var e in Enemies)
        {
            if(e.StunUntil>Tick) continue;
            if (e.Flash > 0) e.Flash--;
            if (e.Recover > 0) { e.Recover--; continue; }
            if(stage>=Layer.Attack)
            {
                long action=_trial==null?0:Trial.Now;
                bool attacking=e.Role==Role.Commuter?TryAttack(e):Special(e);
                if(_trial!=null) _trial.Attack+=Trial.Now-action;
                if(attacking) continue;
            }
            MoveEnemy(e,stage);
        }
    }

    private bool TryAttack(Foe e)
    {
        if (e.Windup > 0)
        {
            if (--e.Windup > 0) return true;
            e.Recover = Drilling?300:38;
            if(Motion.Dodging)
            {
                if(City.Trace(e.Foot,Motion.From)==1 && Immunity==0) Motion.Evade(e,Tick,Note);
                return true;
            }
            if (Invincible || Immunity > 0 || Vector2.DistanceSquared(Player, e.Target) > 22 * 22 ||
                City.Trace(e.Foot,Player)<1) return true;
            LastHit=e.Hunter?"追猎者重击":"影怪落击";
            Received+=Math.Min(Hp,e.Hunter?25:10);
            Hp = Math.Max(0, Hp - (e.Hunter ? 25 : 10));
            // 压测在每次命中后照常执行受击冷却，血量不足时补满，避免提前结束采样。
            if(_trial!=null)
            {
                _trial.Hits++;
                if(Hp<=25) Hp=100;
            }
            Immunity = 52;
            _stun = 18;
            Note(e.Hunter ? "追猎者命中" : "影怪命中");
            return true;
        }
        var delta = Player - e.Foot;
        if (delta.LengthSquared() < (Drilling?34*34:19*19) && City.Trace(e.Foot,Player)==1)
        {
            e.Target = Player;
            e.Windup = e.Hunter ? 22 : 32;
            return true;
        }
        return false;
    }

    private void MoveEnemy(Foe e,Layer stage)
    {
        var delta=Player-e.Foot;
        float speed = e.Hunter ? 127 : 27 + Math.Min(70, Tick / (float)(Hz * 24)) + (Overlap ? 18 : 0);
        // 开阔处沿直线追踪，受阻后查询共享距离场。
        long navigation=_trial==null?0:Trial.Now;
        if(stage==Layer.Navigation && e.Recheck<=Tick)
        {
            e.Detour=City.Trace(e.Foot,Player,Crowd.Radius)<1;
            e.Recheck=Tick+8;
        }
        if(e.Detour) delta=Paths.Next(e.Foot,Player)-e.Foot;
        if(_trial!=null && stage==Layer.Navigation) _trial.Nav+=Trial.Now-navigation;
        e.Direction=delta.LengthSquared()>.001f?Vector2.Normalize(delta):Vector2.Zero;
        if(InsideField(e)) speed*=.42f;
        var step=e.Direction*(speed/Hz);
        long touch=_trial==null?0:Trial.Now;
        var next=City.Slide(e.Foot,step,Crowd.Radius);
        if(Vector2.DistanceSquared(next,e.Foot)<step.LengthSquared()*.3f) e.Recheck=0;
        e.Foot=next;
        if(_trial!=null) _trial.Contact+=Trial.Now-touch;
    }

    private void Fire()
    {
        // 枪口与目标都按脚底向上偏移 12 px。射线贯穿，特效关闭不影响命中。
        var origin = Player - new Vector2(0, 12);
        float range=365*City.Trace(Player,Player+Aim*365);
        bool boost=Motion.TakeBoost();
        float width=boost?22:12;
        Effects.Add(new(origin, origin + Aim * range, Tick, false,boost));
        for (int i = Enemies.Count - 1; i >= 0; i--)
        {
            var e = Enemies[i];
            var offset = e.Foot - Player;
            float along = Vector2.Dot(offset, Aim);
            if (along < -4 || along > range || (offset - along * Aim).LengthSquared() > width * width) continue;
            e.Flash = 4;
            Effects.Add(new(e.Foot - new Vector2(0, 12), Aim, Tick, true));
            if (e.Hunter) continue;
            int amount=boost?2:1;
            Damage+=Math.Min(amount,e.Life);
            e.Life-=amount;
            if (e.Life > 0) continue;
            Kills++;
            Points++;
            Enemies.RemoveAt(i);
        }
    }
}
