using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Overlap.Core;

static class CampaignChecks
{
    internal static void Verify(Action<bool,string> check)
    {
        var folder=Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory,"campaign",Guid.NewGuid().ToString())).FullName;
        var path=Path.Combine(folder,"campaign-v1.json");
        var old=Path.Combine(folder,"stock.json");
        File.WriteAllBytes(old,System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new Depot {Coins=231}));
        var book=Campaign.Read(path);
        var slot=book.Slots[0];
        var r=new Run(1729,Schedule.All[0],100,kit:new(Hero.Ember,Technique.Pulse),slot:slot);
        void Advance(Run run,int count)
        {
            for(int i=0;i<count;i++)
                run.Step(new(default,Vector2.UnitX,false,Dodge:i==count-3,Q:i%200==0),run.Tick/60d);
        }
        Advance(r,290);
        r.Enemies.Add(new(new(88,10),true){Windup=7});
        r.Gates[1].Charge=27;
        slot.Suspend(r,7);
        book.Write(path);
        var next=Campaign.Read(path);
        var other=next.Slots[1];
        check(!next.Slots[0].Select(Hero.Prism) && other.Select(Hero.Prism) && other.Home.Coins==150
              && next.Slots[0].Home.Coins==231,"迁移旧仓库，原槽锁角色，其他槽独立");
        check(!slot.Sell(4) && !slot.Mark(0) && slot.Deliver(0)==0 && !slot.Repair(),"中断时锁定基地物资");
        var copy=next.Slots[0].Resume();
        check(copy.Capture().SequenceEqual(r.Capture()),"磁盘恢复含闪避、敌群、资源与出口读条");
        Advance(copy,240);Advance(r,240);
        check(copy.Capture().SequenceEqual(r.Capture()),"续玩后同输入随机流和状态一致");
        other.Home.Stock=[7,8,2,0,0];
        check(other.Mark(0) && other.Deliver(0)==5 && other.Deliver(0)==0 && other.Pin==-1
            && other.Home.Stock[0]==2 && other.Sell(0) && other.Home.Coins==151,"修店后剩余材料可出售且不能重复扣料");
        check(other.Deliver(1)==8 && other.Missing(1)==4 && other.Deliver(2)==2 && other.Assign(),"跨局研发、特殊材料和店员分配");
        foreach(int seed in Run.Seeds)
        {
            var fresh=new Run(seed,Schedule.All[0],kit:new(Hero.Prism,Technique.Pulse),slot:other);
            fresh.Paths.Update(fresh.City,default);
            check(fresh.Paths.Reachable(Run.Counter) && fresh.Gates.All(g=>fresh.Paths.Reachable(g.Center))
                && fresh.City.Props[2].Foot==StreetPlan.Open.Props[2].Foot,"地标与双出口可达 "+seed);
            for(int i=0;i<14;i++) fresh.Step(new(-Vector2.UnitY,default,false),0);
            fresh.Step(new(default,default,true),0);
            fresh.Step(new(default,default,true,Q:true),0);
            check(fresh.Supplied && fresh.Motion.Energy==50 && fresh.QReady==fresh.Tick+210
                  && fresh.Haste==0,"投影急救、回路生效及未完成武器隔离 "+seed);
        }
        next.Write(path);
        bool stale=false;
        try { book.Write(path); } catch(IOException){ stale=true; }
        check(stale && Campaign.Read(path).Revision==2 && Depot.Read(old).Coins==231,"阻止旧进程覆盖且保留 M3 仓库");
    }
}
