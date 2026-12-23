using System;
using System.Numerics;
using System.Linq;
using Overlap.Core;

if(args.Contains("--routes")) { RoutesM3.Compare(); return; }
if(args.Contains("--duo")) { Duo.Compare(); return; }
if(args.Contains("--clock")) { SessionChecks.Clock(); return; }
if(args.Contains("--timing"))
{
    Timing.Replay();
    return;
}

int checks = 0;
void Check(bool ok, string title)
{
    if (!ok) { Console.Error.WriteLine("FAIL "+title); Environment.Exit(1); }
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
    while (!b.Contains(r.Player) && r.Tick<1800)
    {
        r.Paths.Update(r.City,b.Center);
        var target=r.City.Trace(r.Player,b.Center,7)<1?r.Paths.Next(r.Player,b.Center):b.Center;
        r.Step(new(target-r.Player,default,false),0);
    }
    Check(b.Contains(r.Player),plan.Name+" 步行可达 "+seed);
    while (r.Tick < b.Deadline - 240) r.Step(default, 0);
    while (r.Tick < b.Deadline) r.Step(new(default, default, true, true), 1);
    Check(b.Closed && b.Locked && !r.CanAbandon && r.Result == null, plan.Name + " 最后锁定 " + seed);
    for (int i = 0; i < 180; i++) r.Step(new(r.Player-b.Center, default, false), 2);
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
// 在正常时间表上走完整时轴，单独覆盖未完成启动与已取得资格两条分支。
foreach (var plan in Schedule.All)
{
    var last = new Run(8111,plan,combat:false);
    var gateB = last.Gates[1];
    while (!gateB.Contains(last.Player) && last.Tick<1800) last.Step(new(gateB.Center-last.Player,default,false),1);
    while (last.Tick < gateB.Deadline - 180) last.Step(default,1);
    for(int i=0;i<180;i++) last.Step(new(default,Vector2.UnitY,true),2);
    Check(last.Stranded && !gateB.Locked && gateB.Charge==0,plan.Name+" 同帧关门拒绝新资格");
    for(int i=0;i<3600;i++) last.Step(default,3);
    Check(last.CanAbandon && last.Result==null,plan.Name+" 绝境无强制终止");

    var late=new Run(8111,plan,combat:false);
    while (!gateB.Contains(late.Player) && late.Tick<1800) late.Step(new(gateB.Center-late.Player,default,false),1);
    while (late.Tick < gateB.Deadline - 600) late.Step(default,2);
    for(int i=0;i<3600;i++) late.Step(new(default,Vector2.UnitY,true,true),3);
    Check(late.Result?.Result==Ending.Escaped && late.Result.Tick==gateB.Deadline+2280,
          plan.Name+" 超时坚守成功且拒绝迟到确认");
}

// 攻击关闭，隔离 T01 / T02 末出口的分歧。两边均在 25 分钟整才开始交互。
foreach(var plan in Schedule.All.Take(2))
{
    var window=new Run(8111,plan,combat:false);
    var target=window.Gates[1];
    while(window.Tick<1500*Run.Hz)
        window.Step(new(target.Contains(window.Player)?default:target.Center-window.Player,default,false),window.Tick/60d);
    Check(target.Contains(window.Player) && window.Gates[0].Closed && target.Closed==(plan.Name=="T01"),
          plan.Name+" 第 25 分钟末出口状态");
    for(int i=0;i<Gate.StartTicks+Gate.HoldTicks;i++)
        window.Step(new(default,default,true),window.Tick/60d);
    Check(plan.Name=="T01" ? window.CanAbandon && window.Result==null : window.Result?.Result==Ending.Escaped,
          plan.Name+" 延长窗口内的启动、坚守和结算");
}

var lose=new Run(8111,new("test",1,2,3,4));
lose.Enemies.Add(new(new(14,0)));
for (int i=0;i<240;i++) lose.Step(new(default,Vector2.UnitX,false),i/60d);
Check(lose.CanAbandon && lose.Points>0,"绝境可预览损失");
lose.Step(new(default,default,false,true),4.1);
Check(lose.Result is {Result:Ending.Abandoned,Score:0,Before:>0} && lose.Kills==lose.Result.Before
      && lose.Points==0 && !lose.CanAbandon,"主动放弃归零，保留快照");

// 射线穿透和追猎者免伤独立于表现层。
var pierce=new Run(2861,Schedule.All[0]);
pierce.Enemies.AddRange([new(new(50,0)),new(new(90,0),true),new(new(130,0))]);
for (int i=0;i<9;i++) pierce.Step(new(default,Vector2.UnitX,false),0);
Check(pierce.Kills==2 && pierce.Points==2 && pierce.Enemies.Any(e=>e.Hunter && e.Life==2),
      "普通影怪可穿透，追猎者不可击杀");
var hit=new Run(6299,Schedule.All[0]);
hit.Enemies.Add(new(new(15,0)));
for(int i=0;i<32;i++) hit.Step(new(default,Vector2.UnitY,false),0);
Check(hit.Hp==100 && hit.Enemies[0].Windup==1,"接触和前摇阶段不扣血");
hit.Step(default,1);
Check(hit.Hp==90 && hit.Immunity>0,"前摇结束命中后进入短暂无敌");
var avoid = new Run(6299,Schedule.All[0]);
avoid.Enemies.Add(new(new(15,0)));
avoid.Step(new(default,Vector2.UnitY,false),0);
for (int i=0;i<32;i++) avoid.Step(new(-Vector2.UnitX,Vector2.UnitY,false),1);
Check(avoid.Hp==100 && avoid.Enemies[0].Recover>0,"躲开锁定落点免伤");

// 复用实际碰撞和距离场验证三态门口与实体拥堵。
var entry = new Run(1729,Schedule.All[0],combat:false);
for(int i=0;i<42;i++) entry.Step(new(-Vector2.UnitY,default,false),0);
Check(entry.Player.Y < -70 && !entry.SetStore(0),"门口可以穿过，站在里面不能关门");
for(int i=0;i<40;i++) entry.Step(new(-Vector2.UnitY,default,false),0);
Check(entry.Player.Y < -120 && entry.SetStore(0),"穿门到后街后可关门");
for(int i=0;i<80;i++) entry.Step(new(Vector2.UnitY,default,false),0);
Check(entry.Player.Y<=-109 && entry.LongestBlock>40,"关闭的门实体阻挡并记录堵塞时长");
Check(entry.City.Trace(new(0,-120),new(0,0))<1 && StreetPlan.Open.Trace(new(0,-120),new(0,0))==1,
      "门板遮住弹道，营业与投影恢复视线");
var crowd=new Run(1729,Schedule.All[0],combat:false);
crowd.Enemies.Add(new(new(16,0)));
for(int i=0;i<60;i++) crowd.Step(new(Vector2.UnitX,default,false),0);
Check(crowd.Player.X<3 && crowd.Hp==100 && crowd.BlockedTicks>=58,"无攻击接触阻挡不扣血");
var maze=new Run(1729,Schedule.All[0],1);
maze.SetStore(0);
var chaser=new Foe(new(32,-140));
maze.Enemies.Add(chaser);
bool valid=true;
for(int i=0;i<900 && chaser.Windup==0;i++)
{
    maze.Step(new(default,Vector2.UnitY,false),0);
    valid &= maze.City.Fits(chaser.Foot,Crowd.Radius);
}

Check(valid && chaser.Windup>0,"影怪绕过整面关闭店墙到达玩家");
var throughDoor=new Run(1729,Schedule.All[0],1);
var behind=new Foe(new(0,-140));
throughDoor.Enemies.Add(behind);
for(int i=0;i<145;i++) throughDoor.Step(new(default,Vector2.UnitX,false),0);
Check(behind.Foot.Y is >-102 and <-53 && !throughDoor.SetStore(0),"敌人在通道内也会阻止关门");
for(int i=0;i<190;i++) throughDoor.Step(new(default,Vector2.UnitX,false),0);
Check(throughDoor.Hp<100 && behind.Foot.Y>-53,"影怪能穿过打开的营业通道并攻击");
var mobs=new Run(1729,Schedule.All[0],5);
for (int i=0;i<5;i++) mobs.Enemies.Add(new(new(22+i*.5f,-46)));
for (int i=0;i<60;i++) mobs.Step(new(default,Vector2.UnitY,false),0);
float nearestPair=100;
for(int i=0;i<5;i++) for(int j=0;j<i;j++)
    nearestPair=Math.Min(nearestPair,Vector2.Distance(mobs.Enemies[i].Foot,mobs.Enemies[j].Foot));
Check(nearestPair>=12.5f,"相邻影怪分开占位");
foreach(int seed in Run.Seeds)
{
    var instance=new Run(seed,Schedule.All[0],combat:false);
    instance.Paths.Update(instance.City,instance.Player);
    Check(instance.Gates.All(g=>instance.City.GateFits(g.Center)), $"整圈无阻挡 {seed}");
    Check(instance.Gates.All(g=>instance.Paths.Reachable(g.Center)), $"双出口中心可达 {seed}");
}

for(int trial=0;trial<=10;trial++)
{
    var drill=Run.Drill(trial);
    for(int i=0;i<168;i++) drill.Step(new(Vector2.UnitX,Vector2.UnitY,false,Dodge:i==100),i/60d);
    Check(drill.Hp==100 && drill.Motion.Crossed==1 && drill.Motion.Perfects==(trial==0?0:1) &&
          drill.BlockedTicks>=70 && drill.Player.X>65,$"穿群试次 {trial} 完美/阻挡/无伤");
}
// 演练第一帧须能分辨真实输入与初始条件，静止等攻击用作负对照。
var waiting=Run.Drill(9,pad:true);
Check(waiting.Events.Single() is { Device:"手柄", Stamina:30, Nearby:8 }, "低体力手柄演练起始记录");
for(int i=0;i<168;i++) waiting.Step(new(default,default,false,Pad:true),i/60d);
Check(waiting.Hp==90 && waiting.Events.Count(e=>e.Event=="影怪命中")==1 && waiting.Motion.Perfects==0,
      "有预警而未闪避时记录唯一伤害来源");
var early=Run.Drill(1);
for(int i=0;i<120;i++) early.Step(new(Vector2.UnitX,Vector2.UnitY,false,Dodge:i==91),0);
Check(early.Motion.Perfects==0 && early.Hp==100,"过早离圈不给完美奖励");
var lateDodge=Run.Drill(1);
for(int i=0;i<120;i++) lateDodge.Step(new(default,default,false,Dodge:i==106),0);
Check(lateDodge.Motion.Perfects==0 && lateDodge.Hp==90,"迟到的闪避不回滚伤害");
var low=Run.Drill(10);
for(int i=0;i<120;i++) low.Step(new(Vector2.UnitX,Vector2.UnitY,false,Dodge:i==100,Sprint:i<80),0);
Check(low.Motion.Rejected==1 && low.Motion.Dodges==0 && low.Hp==90,"围堵时冲刺耗尽体力会拒绝闪避");
var recover=new Run(1729,Schedule.All[0],combat:false);
for(int i=0;i<120;i++) recover.Step(new(Vector2.UnitX,default,false,Sprint:true),0);
Check(recover.Player.X>340 && recover.Motion.Stamina==52,"冲刺速度和精确消耗");
for(int i=0;i<210;i++) recover.Step(default,0);
Check(recover.Motion.Stamina==100,"冲刺后延时恢复体力");
var evadeWall=new Run(1729,Schedule.All[0],combat:false);
evadeWall.SetStore(0);
for(int i=0;i<12;i++) evadeWall.Step(new(-Vector2.UnitY,default,false,Dodge:i==0),0);
Check(evadeWall.Player.Y==-46 && evadeWall.Motion.Dodges==1,"闪避不能穿墙");
var counter=new Run(1729,Schedule.All[0],3);
counter.Enemies.AddRange([new(new(0,-16)){Windup=4},new(new(0,16)){Windup=5},
                          new(new(110,0)){Recover=30}]);
for(int i=0;i<12;i++) counter.Step(new(Vector2.UnitX,Vector2.UnitX,false,Dodge:i==0),0);
Check(counter.Motion.Energy==25 && counter.Motion.Empowered && counter.Hp==100,"同次闪避多判定只奖励一次");
for (int i=0;i<5;i++) counter.Step(new(default,Vector2.UnitX,false),0);
Check(counter.Kills==1 && !counter.Motion.Empowered && counter.Effects.Any(b=>b.Charged),
      "强化下一次贯穿射击消耗增益并秒杀普通影怪");

var stress=new Trial(500,Layer.Navigation);
var load=Run.Load(stress);
for (int i=0;i<5400;i++) load.Step(stress.Input(i),i/60d);
Console.WriteLine($"全开 500 最低可见 {stress.Samples.Min(s=>s.Visible)} 末位置 {load.Player} 击杀 {load.Kills} 命中 {stress.Hits}");
Check(stress.Samples.All(s=>s.Visible==500 && s.Active==500) && load.Kills>0 && stress.Hits>0,
      "满载 90 秒持续清怪、受伤并维持同屏负载");
BattleChecks.Verify(Check);
SessionChecks.Verify(Check);
SettlementChecks.Verify(Check);
HarvestChecks.Verify(Check);
CampaignChecks.Verify(Check);
LinkedRuns.Verify(Check);
EncounterChecks.Verify(Check);
Console.WriteLine($"{checks} checks passed");
