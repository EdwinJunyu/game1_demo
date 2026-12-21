using System;
using System.Numerics;
using System.Linq;
using Overlap.Core;

int checks = 0;
void Check(bool ok, string title)
{
    if (!ok) throw new Exception(title);
    checks++;
    Console.WriteLine("PASS " + title);
}

var gate = new Gate("X", default, 10);
for (int i = 0; i < 179; i++) gate.Advance(true, true, false);
gate.Advance(true, true, true);
Check(!gate.Locked && gate.Charge == 179, "受击暂停且短暂保留");
gate.UpdateClock(600, default, false);
gate.Advance(true, true, false);
Check(!gate.Locked && gate.Charge == 0, "关门优先于启动最后一步");

var hold = new Gate("Y", default, 60);
for(int i = 0; i < 180; i++) hold.Advance(true, true, false);
for(int i = 0; i < 360; i++) hold.Advance(true, false, true);
for(int i = 0; i < 300; i++) hold.Advance(false, false, false);
Check(hold.Locked && hold.Held == 360, "受击不断坚守、离区宽限 5 秒");
hold.Advance(false, false, false);
Check(hold.Held == 358, "开放离区两倍衰减");
hold.Advance(true, false, false);
hold.UpdateClock(3600, default, true);
hold.Advance(false, false, false);
Check(hold.Held == 357, "关门后立即衰减");
for (int i = 357; i < 2699; i++) hold.Advance(true, false, false);
Check(hold.Advance(true, false, false), "超时返回仍可完成");

foreach (var plan in Schedule.All)
foreach (int seed in Run.Seeds)
{
    var r = new Run(seed, plan, combat:false);
    var b = r.Gates[1];
    while (!b.Contains(r.Player)) r.Step(new(b.Center - r.Player, default, false), 0);
    while (r.Tick < b.Deadline - 240) r.Step(default, 0);
    while (r.Tick < b.Deadline) r.Step(new(default, default, true, true), 1);
    Check(b.Closed && b.Locked && !r.CanAbandon && r.Result == null, plan.Name + " 最后锁定 " + seed);
    for (int i = 0; i < 180; i++) r.Step(new(r.Player, default, false), 2);
    Check(r.CanAbandon, "超时归零才进入绝境");
    r.Mark(true); r.Mark(true); r.Mark(false);
    r.Step(new(default, default, false, true), 4);
    Check(r.Events.Count(e => e.Event.StartsWith("首次")) == 2 && r.Result?.Result == Ending.Abandoned,
          "双标记各一次与主动放弃");
}

// 用真实模拟打完一局，鼠标指向最近敌人的胸口，靠近即启动。
var play = new Run(1729, Schedule.All[0]);
var a = play.Gates[0];
while (play.Result == null && play.Tick < 60 * 65)
{
    var nearest = play.Enemies.MinBy(e => Vector2.DistanceSquared(e.Foot, play.Player));
    var move = a.Contains(play.Player) ? Vector2.Zero : a.Center - play.Player;
    play.Step(new(move, (nearest?.Foot ?? Vector2.Zero) - play.Player, true), play.Tick / 60d);
}
Check(play.Result is { Result:Ending.Escaped, Score: > 0 } s && s.Score == play.Kills &&
      s.Before == play.Kills && play.Points == 0, "实战早撤与得分入账");
var death = new Run(1729, new("test",0,0,1,2), 50);
death.Enemies.Add(new(new(12, 0)));
for(int i = 0; i < 3600 && death.Result == null; i++)
{
    bool fatal = death.Hp <= 25 && death.Immunity <= 1 &&
        death.Enemies.Any(e => e.Windup == 1 && (e.Hunter || death.Hp <= 10));
    death.Step(new(default, Vector2.UnitX, false, fatal), i / 60d);
}
var snapshot = death.Result;
death.Step(new(default, default, false, true), 999);
Check(snapshot is { Result:Ending.Killed, Score:0, Before:>0 } && snapshot == death.Result &&
      death.Kills == snapshot.Before && death.Points == 0 && !death.CanAbandon, "致命帧优先、确认去重、失败清零");
var cap = new Run(1729, Schedule.All[0], 1);
for (int i=0; i<15; i++) cap.Step(default,0);
Check(cap.Enemies.Count == 1 && cap.Pending == 5, "超额请求排队");
Console.WriteLine($"{checks} checks passed");
