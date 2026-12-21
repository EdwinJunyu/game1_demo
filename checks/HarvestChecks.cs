using System;
using System.Linq;
using System.Numerics;
using Overlap.Core;

static class HarvestChecks
{
    internal static void Verify(Action<bool,string> check)
    {
        static Run New()=>new(1729,Schedule.All[0],combat:false,kit:new(Hero.Prism,Technique.Blink));
        var autoRun=new Run(1729,Schedule.All[0],1,kit:new(Hero.Ember,Technique.Pulse));
        autoRun.Enemies.Add(new(new(0,180)){Recover=500});
        autoRun.Sites.Add(new(new(45,0),0,1,Source.Mineral));
        for(int i=0;i<60;i++) autoRun.Step(new(default,Vector2.UnitX,false),0);
        check(autoRun.Events.Any(e=>e.Event.StartsWith("自动破坏")) &&
              autoRun.Events.Any(e=>e.Event.StartsWith("自动拾取")) &&
              autoRun.LastAction=="出发","自动破坏与自动拾取不覆盖玩家最后操作");
        var r=New();
        var foe=new Foe(new(-800,600));
        foe.Foot=Vector2.Zero;
        for(int i=0;i<200;i++) r.Drop(foe);
        check(r.Regional[foe.Home]==20 && r.Regional.Sum()==20 && foe.Home!=Run.Region(foe.Foot),"跨区引怪只消耗生成区额度");
        r.Filter.White=r.Filter.Black=1;
        check(!r.Filter.Allows(0) && !r.Filter.Allows(1) && !r.Filter.Allows(3),"黑名单优先且稀有物保持手选");
        r=New();r.Bag.Add(0,57);r.Filter.Limit=60;
        var item=new Pickup(default,0,5,Source.Ground);
        r.Sites.Add(item);
        for(int i=0;i<6;i++) r.Step(default,0);
        check(item.Count==4 && r.Bag.Weight==60,"自动过滤部分拾取，余量在地面");
        r.DirectSafe=true;
        r.Step(new(default,default,true),0);
        check(r.Bag.Safe[0]==4 && !r.Sites.Contains(item),"手选安全格可绕过过滤器");
        r=New();
        r.Bag.Add(0,98);
        r.Step(new(Vector2.UnitX,default,false),0);
        check(Math.Abs(r.Player.X-1.44)<.001,"100 重量步速减少两成");
        r.Step(new(default,default,false,Dodge:true),0);
        check(Math.Abs(r.Motion.Stamina-61)<.001,"满载闪避消耗 39");
        r.ChangeBag(0,false,true);
        check(r.Bag.Weight==99,"丢弃后立即减重");
        var sample=new Travel(38,5,30,3);
        check(sample.Late && sample.Spare==0 && (sample with {Work=0}).Spare==5,"启动余量不扣坚守，恰好零判定来不及");
        r=New();
        r.SetStore(0);
        var gate=new Gate("A",new(0,-300),120){Known=true};
        check(r.WalkLength(gate)>218,"关闭店面时采用绕行距离");
        r.Bag.Add(0,68);
        var rare=new Pickup(default,2,1,Source.Relic);
        r.Sites.Add(rare);
        r.Step(new(default,default,true),0);
        var now=r.Budget(gate)!;
        var later=r.Budget(gate,rare)!;
        check(later.Work==299/60d && later.Walk>now.Walk && later.Spare<now.Spare-4.9,"用读条剩余和收取后步速估算");
        var trapped=new Run(1729,new("test",1,2,3,4),combat:false,kit:new(Hero.Ember,Technique.Pulse));
        for(int i=0;i<240;i++) trapped.Step(default,0);
        trapped.Drop(foe);
        check(trapped.Stranded && trapped.Regional.Sum()==0,"绝境停止掉落");
        var interrupted=new Run(1729,Schedule.All[0],1,kit:new(Hero.Ember,Technique.Pulse));
        interrupted.Sites.Add(new(default,2,1,Source.Relic));
        interrupted.Enemies.Add(new(new(15,0)){Windup=4});
        for(int i=0;i<4;i++) interrupted.Step(new(default,Vector2.UnitY,true),0);
        check(interrupted.Search==0 && interrupted.Bag.Normal[2]==0,"受击中断稀有采集");
    }
}
