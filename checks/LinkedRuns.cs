using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Overlap.Core;

internal static class LinkedRuns
{
    internal static void Verify(Action<bool,string> check)
    {
        string path=Path.Combine(AppContext.BaseDirectory,"linked",Guid.NewGuid().ToString(),"campaign-v1.json");
        var book=Campaign.Read(path);
        var slot=book.Slots[0];
        var first=Play(Hero.Ember,false);
        check(first.Manifest?.Outcome==Ending.Escaped && !first.Projection && slot.Home.Stock[0]>=5,"第一局搜箱、带回铁料");
        int iron=slot.Home.Stock[0];
        check(slot.Deliver(0)==5 && slot.Deliver(1) is >0 and <12 && slot.Mark(1),"亮灯并开始武器研发");
        Reload();
        check(slot.Deliver(0)==0 && slot.Home.Stock[0]==iron-5 && slot.Pin==1 &&
              slot.Heroes[0].Escapes==1 && slot.Heroes[1].Expeditions==0,"重启后不再扣料，另一角色尚无成长");
        int wood=slot.Delivered[1];
        var second=Play(Hero.Prism,true);
        check(second.Manifest?.Outcome==Ending.Escaped && second.Supplied && second.Seed!=first.Seed &&
              second.City.Props[0]!=first.City.Props[0] && first.Gates[0].Center!=second.Gates[0].Center,
              "第二局更换角色和街巷，经同一便利店补给再撤离");
        check(slot.Deliver(1)==12-wood && slot.Pin==-1,"第二局累计交付只补缺口");
        Reload();
        var next=new Run(4133,Schedule.All[0],kit:new(Hero.Prism,Technique.Blink),slot:slot);
        check(next.Haste==1 && next.Motion.Energy==5 && next.Level==1 && next.BellForm==Branch.Single
            && slot.Heroes.All(h=>h.Expeditions==1) && slot.Home.Settled.Count==2
            && book.Slots[1].Home.Settled.Count==0 && book.Achievements.Contains("安全归来"),"永久研发、独立成长和账号成就与局内进化分离");

        // 在正式 T01 时钟上检查 20 分钟以后的路线取舍，关闭战斗以隔离行走时间。
        var late=new Run(2861,Schedule.All[0],combat:false,kit:new(Hero.Prism,Technique.Blink),slot:slot);
        var exit=late.Gates[0];
        while(late.Tick<exit.Deadline-Run.Hz*6)
        {
            Vector2 move=exit.Contains(late.Player)?default:exit.Center-late.Player;
            late.Step(new(move,default,false),late.Tick/60d);
        }
        check(late.Overlap && late.Budget(exit)?.Spare>0 && late.ViaShop(exit)<0 &&
              late.ViaShop(late.Gates[1])>0,"T01 22:54 直走可锁 A，绕店赶不上 A，仍可转 B");
        for(int i=0;i<Gate.StartTicks+Gate.HoldTicks+10 && late.Result==null;i++)
            late.Step(new(default,default,true),late.Tick/60d);
        check(late.Manifest?.Outcome==Ending.Escaped && exit.Closed,"超时坚守能完成撤离");

        // 用第三槽制造绝境放弃和陈旧中断副本，模拟写盘后重启。
        var third=book.Slots[2];
        var doomed=new Run(1729,new("test",1,2,3,4),kit:new(Hero.Ember,Technique.Blink),slot:third);
        doomed.Bag.Add(0,6);
        third.Suspend(doomed);
        var stale=third.Active;
        for(int i=0;i<245 && doomed.Result==null;i++) doomed.Step(new(default,Vector2.UnitX,false,true),i/60d);
        check(book.Settle(2,doomed),"绝境结算写入");
        third.Active=stale;
        Reload();
        third=book.Slots[2];
        int kept=third.Home.Stock[0];
        check(third.Active==null && !book.Settle(2,doomed) && third.Home.Stock[0]==kept &&
              third.Home.Condition.All(n=>n==90) && third.Heroes[0].Expeditions==1,"重启忽略已结算的中断副本，货物与耐久仅入账一次");
        var damaged=File.ReadAllBytes(path);
        damaged[damaged.Length-15]^=1;
        File.WriteAllBytes(path+".damaged",damaged);
        bool blocked=false;
        try { Campaign.Read(path+".damaged"); }
        catch(Exception e) when(e is InvalidDataException or System.Text.Json.JsonException) {blocked=true;}
        check(blocked && Campaign.Read(path).Slots[0].Home.Settled.Count==2,"损坏副本拒绝读取，原件完好");

        void Reload()
        {
            book.Write(path);
            book=Campaign.Read(path);
            slot=book.Slots[0];
        }

        Run Play(Hero hero,bool visit)
        {
            check(slot.Select(hero),"结算后可换人 "+hero);
            var run=new Run(Run.Seeds[slot.NextSeed],Schedule.All[0],kit:new(hero,Technique.Pulse),slot:slot);
            slot.Suspend(run);
            Reload();
            run=slot.Resume();
            var routes=new Routes();
            bool saved=false,guard=false;
            while(run.Tick<90*Run.Hz && run.Result==null)
            {
                var gate=run.Gates[0];
                bool wood=run.Bag.Normal[1]<6;
                bool shop=visit && !run.Supplied && !wood;
                bool chest=!visit && run.Chests.Count==5 && !wood;
                var target=wood?new Vector2(-85,27):shop?Run.Counter:chest?new Vector2(66,12):gate.Center;
                bool stop=shop?run.NearCounter:chest?run.Near()?.Kind==Source.Chest:!wood && gate.Contains(run.Player);
                routes.Update(run.City,target);
                var move=stop?Vector2.Zero:(run.City.Trace(run.Player,target,7)==1?target:routes.Next(run.Player,target))-run.Player;
                var foe=run.Enemies.Where(e=>run.City.Trace(run.Player,e.Foot)==1).MinBy(e=>Vector2.DistanceSquared(e.Foot,run.Player));
                run.Step(new(move,(foe?.Foot??Vector2.UnitX)-run.Player,stop),run.Tick/60d);
                if(run.Offer()) run.Choose(run.Level==3?1:0);
                if(!saved && (visit?run.Supplied:run.Search>=30) || !guard && gate.Held>=150)
                {
                    if(saved) guard=true;
                    saved=true;
                    var bytes=run.Capture();
                    slot.Suspend(run);
                    Reload();
                    run=slot.Resume();
                    check(bytes.SequenceEqual(run.Capture()) && !slot.Select(hero==Hero.Ember?Hero.Prism:Hero.Ember),
                        "保存重读并锁定原角色 "+hero+" "+run.Tick);
                }
            }
            check(saved && guard && run.Result!=null && book.Settle(0,run),"完整结算 "+hero+" "+run.Result?.Result);
            Reload();
            return run;
        }
    }
}
