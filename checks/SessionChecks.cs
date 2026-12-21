using System;
using System.Diagnostics;
using System.Threading;
using System.Linq;
using System.Numerics;
using Overlap.Core;

static class SessionChecks
{
    internal static void Verify(Action<bool,string> check)
    {
        var c=new SessionClock();
        c.Open(Panel.Bag);
        check(c.Rate==7 && c.Open(Panel.Settings) && c.Rate==0,"背包叠加设置冻结");
        c.Back();check(c.Rate==7,"恢复背包时钟");
        c.Back();check(c.Rate==10 && !c.Open(Panel.Map,true) && !c.Open(Panel.Bag,true),"返回全速与交互互斥");
        foreach(var p in Enum.GetValues<Panel>())
        {
            c.Open(p);
            int ticks=Enumerable.Range(0,600).Count(_=>c.Pulse());
            check(ticks==(p is Panel.Bag or Panel.Filter or Panel.Map?420:0),p+" 600 次心跳 "+ticks);
            c.Back();
        }
        check(Pack.Items.Select(it=>it.Id).Distinct().Count()==5 && Pack.Items.All(it=>it.Stack>0 && it.Weight>0),"E01 物品 ID 和重量合法");
        check(Pack.Multipliers(70)==(1f,1f,1f) && Pack.Multipliers(85)==(.9f,1.15f,.9f)
            && Pack.Multipliers(100)==(.8f,1.3f,.8f),"冻结 70、85、100 负重倍率");
        var pack=new Pack();
        check(pack.Add(0,59)==59 && pack.Add(0,5,auto:true,limit:60)==1 && pack.Add(1,30,auto:true,limit:90)==10,"自动拾取双重上限");
        pack=new();
        check(pack.Add(4,47)==47 && pack.Add(4,2)==1 && pack.Add(0,1)==0 && pack.Add(4,12,true)==12 && pack.Weight==60,"满格仍可补齐药品");
        pack=new();
        check(pack.Add(0,94)==94 && pack.Add(3,1,true)==1 && pack.Move(3,true) && pack.Weight==100 && pack.Add(0,1)==0,"移区不重复计重");
        pack=new();
        check(pack.Add(2,26)==25 && pack.Used(false)==13 && pack.Weight==100,"遗物只接受可携带部分");
        foreach(bool fan in new[]{true,false})
        {
            var r=new Run(1729,Schedule.All[0],combat:false,kit:new(Hero.Ember,Technique.Blink));
            r.Reward(100);
            for(int lv=2;lv<=5;lv++)
            {
                check(r.Offer() && !r.Offer() && r.Offers.Distinct().Count()==r.Offers.Count,"一次只打开一个升级 "+lv);
                if(lv==4) check(r.Refresh() && r.Gold==95,"付费刷新");
                r.Choose(lv==3 && !fan?1:0);
            }
            check(r.BellForm==(fan?Branch.Echo:Branch.Return) && r.ESlot==Support.Frost,"回声铃二段进化 "+r.BellForm);
            r.Step(new(default,Vector2.UnitX,false,E:true),0);
            check(r.FieldEnd>0 && r.Buy(1) && r.ESlot==Support.Shock && r.EReady==361,"换 E 保留原冷却");
            while(r.Buy(2)) {}
            check(r.Gold==5 && !r.Buy(0),"金币不足不扣费");
        }
        var chest=new Run(1729,Schedule.All[0],combat:false,kit:new(Hero.Prism,Technique.Pulse));
        for(int i=0;i<23;i++) chest.Step(new(Vector2.UnitX,default,false),0);
        for(int i=0;i<90;i++) chest.Step(new(default,default,true),0);
        check(chest.Gold==10 && chest.Bag.Weight==8 && chest.Chests.Count==4,"站定搜箱一次到账");
        var med=new Run(1729,Schedule.All[0],1,kit:new(Hero.Ember,Technique.Pulse));
        med.Enemies.Add(new(new(14,0)){Windup=1});
        med.Step(new(default,Vector2.UnitY,false),0);
        med.Enemies[0].Recover=200;
        for(int i=0;i<90;i++) med.Step(new(default,Vector2.UnitY,false,Heal:i==0),0);
        check(med.Hp==100 && med.Bag.Normal[4]==1 && !med.Busy,"医疗完成只消耗一瓶");
    }

    // 用独立墙钟驱动并行场景，不用模拟步数推算现实耗时。
    internal static void Clock()
    {
        string[] names=["设置","三选一","进化","商店","背包","地图","搜箱","医疗"];
        Panel[] panels=[Panel.Settings,Panel.Upgrade,Panel.Evolution,Panel.Shop,Panel.Bag,Panel.Map];
        var runs=names.Select(_=>new Run(1729,Schedule.All[0],1,kit:new(Hero.Ember,Technique.Pulse))).ToArray();
        var clocks=names.Select(_=>new SessionClock()).ToArray();
        for(int i=0;i<runs.Length;i++)
        {
            if(i<panels.Length) clocks[i].Open(panels[i]);
            var r=runs[i];
            r.Enemies.Add(new(new(14,0)){Windup=1});
            r.Step(new(default,Vector2.UnitY,false),0);
            r.Enemies[0].Recover=900;
            r.Chests[0]=Vector2.Zero;
            r.Sites[0].At=Vector2.Zero;
            r.QReady=901;
            r.Motion.Spend(60);
        }
        var watch=Stopwatch.StartNew();
        for(int n=1;n<=600;n++)
        {
            while(watch.Elapsed.TotalSeconds<n/60d-.016) Thread.Sleep(1);
            while(watch.Elapsed.TotalSeconds<n/60d) Thread.SpinWait(50);
            for(int i=0;i<runs.Length;i++)
                if(clocks[i].Pulse()) runs[i].Step(new(default,Vector2.UnitY,i==6,Heal:i==7 && n==1),watch.Elapsed.TotalSeconds);
        }
        double wall=watch.Elapsed.TotalSeconds;
        for(int i=0;i<runs.Length;i++)
        {
            var r=runs[i];
            int steps=r.Tick-1;
            Console.WriteLine($"{names[i]} wall={wall:F4} sim={steps/60d:F3} steps={steps} Q={r.QReady-r.Tick} stamina={r.Motion.Stamina}");
            if(Math.Abs(steps-wall*60*(i<4?0:i<6?.7:1))>1 || r.Enemies[0].Recover!=900-steps ||
               i==6 && r.Chests.Count!=4 || i==7 && r.Bag.Normal[4]!=1) throw new Exception(names[i]);
        }
    }
}
