using System;
using System.Linq;
using System.Numerics;
using Overlap.Core;

static class BattleChecks
{
    internal static void Verify(Action<bool,string> check)
    {
        foreach(var hero in Enum.GetValues<Hero>())
        {
            var r=new Run(1729,Schedule.All[0],3,kit:new(hero,Technique.Pulse));
            r.Enemies.AddRange([new(new(30,0)){Serial=1},new(new(120,0)){Serial=2},new(new(235,0)){Serial=3}]);
            r.Motion.Gain(100);
            r.Step(new(default,Vector2.UnitX,false,R:true),0);
            var first=r.Strikes.First();
            check(first.Action=="R" && first.Target==(r.Close?1:3) && r.RReady==481,
                  $"{hero} 首目标 {first.Target} 距离 {first.Distance} R 第 {first.Tick} 步");
            check(r.Strikes.Count(s=>s.Action=="R")== (r.Close?2:3),"近身范围与远端连锁");
            var d=new Run(1729,Schedule.All[0],1,kit:new(hero,Technique.Pulse));
            d.Enemies.Add(new(new(15,0)){Windup=3});
            for(int i=0;i<18;i++) d.Step(new(Vector2.UnitX,Vector2.UnitX,false,Dodge:i==0),0);
            check(d.Motion.Empowered && d.Motion.Energy==(d.Close?50:25),"反击蓄能与强化预留");
            d.Step(new(default,default,false,Q:true),0);
            check(!d.Motion.Empowered && d.Events.Any(e=>e.Event=="强化 Q") && d.Motion.Stamina==55,"主动技能优先消耗强化");
        }
        var run=new Run(1729,Schedule.All[0],kit:new(Hero.Ember,Technique.Blink));
        var hunter=new Foe(default,true);
        run.Control(hunter);run.Control(hunter);
        check(hunter.StunUntil==0,"强敌两次控制不足");
        run.Control(hunter);
        check(hunter.StunUntil>0 && hunter.Buildup==0,"第三次控制生效并清空积累");
        run.SetStore(0);
        run.Step(new(-Vector2.UnitY,default,false,Q:true,E:true),0);
        check(run.Player.Y==-46 && run.EReady==0,"位移不穿墙，未装备 E 不会耗冷却");
    }
}
