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
        var r=new Run(1729,Schedule.All[0],100,kit:new(Hero.Ember,Technique.Pulse),depot:slot.Home);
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
        var copy=next.Slots[0].Resume();
        check(copy.Capture().SequenceEqual(r.Capture()),"磁盘恢复含闪避、敌群、资源与出口读条");
        Advance(copy,240);Advance(r,240);
        check(copy.Capture().SequenceEqual(r.Capture()),"续玩后同输入随机流和状态一致");
        next.Write(path);
        bool stale=false;
        try { book.Write(path); } catch(IOException){ stale=true; }
        check(stale && Campaign.Read(path).Revision==2 && Depot.Read(old).Coins==231,"阻止旧进程覆盖且保留 M3 仓库");
    }
}
