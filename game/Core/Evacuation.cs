using System;
using System.Numerics;

namespace Overlap.Core;

public record Schedule(string Name, int Warning, int Collapse, int First, int Last)
{
    // 时间表配置使用秒，模拟只比较整数步，避免在关门瞬间发生浮点误判。
    public static readonly Schedule[] All = [
        new("T01", 1080, 1200, 1380, 1500),
        new("T02", 1080, 1200, 1380, 1800),
        new("T03", 780, 900, 1080, 1200)
    ];
}

public sealed class Gate(string name, Vector2 center, int end)
{
    public const int Radius = 82, StartTicks = 3 * Run.Hz, HoldTicks = 45 * Run.Hz;
    public readonly string Name = name;
    public readonly Vector2 Center = center;
    public readonly int Deadline = end * Run.Hz;
    public bool Known, Closed, Locked;
    public int Charge, Held, Outside;
    private int _retain;

    public bool Contains(Vector2 p) => Vector2.DistanceSquared(Center, p) <= Radius * Radius;

    public void UpdateClock(int tick, Vector2 p, bool reveal)
    {
        Known |= reveal || Vector2.DistanceSquared(p, Center) < 230 * 230;
        if (tick < Deadline) return;
        Closed = true;
        Charge = 0;
    }

    public bool Advance(bool inside, bool starting, bool interrupted)
    {
        if (!Locked)
        {
            if (Closed) return false;
            if (starting && inside && !interrupted)
            {
                _retain = Run.Hz;
                if (++Charge == StartTicks)
                {
                    Charge = 0;
                    Locked = true;
                }
            }
            else if (--_retain <= 0) Charge = 0;
            return false;
        }

        // 资格先于关门取得便可超时坚守。关门仅取消离区宽限。
        if (inside)
        {
            Outside = 0;
            return ++Held >= HoldTicks;
        }
        Outside++;
        if (Closed || Outside > 5 * Run.Hz)
        {
            Held = Math.Max(0, Held - 2);
            if (Held == 0)
            {
                Locked = false;
                Outside = 0;
            }
        }
        return false;
    }
}

public enum Ending { Escaped, Killed, Abandoned }
public record Receipt(Guid Id, Ending Result, int Tick, double WallSeconds,
                      int Kills, int Before, int Score, int DamageDealt, int DamageTaken);
public record Observation(string Event, int Tick, double WallSeconds, int Points, int Hp,
                          string Device, float Stamina, int Energy, int Nearby, string Phase, string[] Gates);
