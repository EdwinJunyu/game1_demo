using System;
using System.Linq;
using System.Numerics;
using Overlap.Core;

static class EncounterChecks
{
    internal static void Verify(Action<bool,string> check)
    {
        foreach(var schedule in Schedule.All)
        foreach(bool dead in new[]{false,true})
        {
            var run=Run.WorldTrial(schedule);
            run.Step(default,0);
            var boss=run.Enemies.Single();
            check(run.Tick==(schedule.Collapse-300)*Run.Hz && boss.Role==Role.World,"世界 Boss 准时出现 "+schedule.Name);
            run.ApproachCollapse();
            boss.Windup=1;
            boss.Target=new(80,0);
            run.Step(default,0);
            check(run.Hazards.Count==3,"世界弹幕、延迟和附着效果入场");
            if(dead) run.Enemies.Remove(boss);
            boss.Foot=run.Player;
            foreach(var type in Enum.GetValues<HazardKind>())
                run.Hazards.Add(new(boss.Serial,type,default,default,run.Tick+1,run.Tick+60,25));
            run.Hazards.Add(new(42,HazardKind.Barrier,new(90,0),new(140,0),run.Tick,run.Tick+80,10));
            run.Step(default,0);
            check(run.Overlap && run.Enemies.Count==0 && run.Hazards.Single().Source==42 &&
                run.Player==Vector2.Zero && run.Hp==100 && run.Kills==0 && run.Gates.All(g=>!g.Closed),
                "灾变优先按来源清除，保留其他攻击 "+schedule.Name+" dead="+dead);
            run.Step(default,0);
            check(!run.Enemies.Any() && run.Events.Count(e=>e.Event=="世界信号出现")==1,"离场不重生");
        }
        foreach(var plan in Schedule.All)
        {
            var clock=new Run(1729,plan,combat:false);
            int[] seconds=plan.Name=="T03"?[0,240,480,660,900]:[0,300,600,900,1200];
            for(int i=1;i<5;i++)
            {
                while(clock.Tick<seconds[i]*Run.Hz-1) clock.Step(default,0);
                check(clock.Stage==i-1,"广播阶段截止前 "+plan.Name+" "+i);
                clock.Step(default,0);
                check(clock.Stage==i,"广播阶段边界 "+plan.Name+" "+i);
            }
            while(clock.Tick<plan.Last*Run.Hz+60) clock.Step(default,0);
            check(clock.Bulletin()=="通道全闭，无法撤离","全闭语音");
            clock.Gates[1].Locked=true;
            check(clock.Bulletin()=="已锁定，继续坚守","超时坚守语音优先");
        }
        var slot=new Slot();
        var test=Run.Practice(1729,30,new(Hero.Ember,Technique.Blink),new());
        bool denied=false;
        try {slot.Suspend(test);} catch(InvalidOperationException){denied=true;}
        check(denied && slot.Active==null,"测试局拒绝写入正式槽");
        foreach(int action in new[]{16,9,10,12,2,3,5,4,6,17,18,20,7,8,21})
        {
            test.Trigger(action);
            test.Step(default,0);
        }
        check(test.Plan.Last==30 && test.Overlap && test.Gates.All(g=>g.Closed)
              && test.Result?.Result==Ending.Escaped,"30 秒测试时间表跳时并超时撤离");
        Run Start()=>new(1729,Schedule.All[0],1,kit:new(Hero.Ember,Technique.Blink),slot:slot);
        var fight=Start();
        var captain=fight.Conductor!;
        for(int i=0;i<200;i++) fight.Step(new(Vector2.UnitX,-Vector2.UnitX,false),0);
        var here=fight.Player;
        captain.Foot=here+new Vector2(100,0);
        captain.Windup=1;
        captain.Target=here-new Vector2(20,0);
        fight.Step(new(default,Vector2.UnitX,false),0);
        check(fight.Hp==76 && captain.Pattern==1,"车长贯轨按预警方向命中");
        captain.Recover=0;captain.Windup=1;captain.Target=here+new Vector2(0,12);
        fight.Step(default,0);
        check(fight.Hazards.Single().Kind==HazardKind.Barrier && captain.Pattern==2,"车长第二次攻击封路");
        captain.Life=1;
        for(int i=0;i<18;i++) fight.Step(new(default,-Vector2.UnitX,false),0);
        slot.Suspend(fight);
        var copy=slot.Resume();
        check(copy.Cleared && copy.Conductor==null && copy.Hazards.Count==1 && copy.Sites.Any(s=>s.Id==2 && s.At.X<here.X),
            "车长战利品与封锁时间续存，击败后不再出现");
        foreach(var role in new[]{Role.Radio,Role.Inspector,Role.Patrol})
        {
            var r=Start();
            var enemy=r.Conductor!;
            enemy.Role=role;enemy.Foot=new(100,0);
            r.Step(default,0);
            check(enemy.Windup>=40 && r.Hp==100,"特殊敌人先预警 "+role);
            for(int i=0;i<100;i++) r.Step(new(default,-Vector2.UnitX,false),0);
            check(r.Hp<100,"独立攻击命中 "+role);
        }
    }
}
