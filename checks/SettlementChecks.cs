using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Overlap.Core;

static class SettlementChecks
{
    internal static void Verify(Action<bool,string> check)
    {
        Run Sample()
        {
            var run=new Run(1729,new("test",1,2,3,4),1,kit:new(Hero.Ember,Technique.Pulse));
            run.Bag.Add(0,9);run.Bag.Add(0,3,true);run.Bag.Add(2,1);
            run.Reward(50);
            return run;
        }
        // 设置最后一格坚守进度，第四次追猎攻击恰好同帧落下。
        foreach(bool lethal in new[]{true,false})
        {
            var last=new Run(1729,Schedule.All[0],1,kit:new(Hero.Ember,Technique.Pulse));
            var gate=last.Gates[0];
            var attacker=new Foe(new(0,300),true){Recover=2000};
            last.Enemies.Add(attacker);
            while(!gate.Contains(last.Player) && last.Tick<900)
                last.Step(new(gate.Center-last.Player,default,false),0);
            check(gate.Contains(last.Player),"同帧用例先走到出口");
            gate.Locked=true;
            for(int i=0;i<=180;i++)
            {
                if(i%60==0 && (lethal || i<180))
                {
                    attacker.Foot=last.Player+new Vector2(14,0);
                    attacker.Recover=0;attacker.Windup=1;attacker.Target=last.Player;
                }
                else attacker.Recover=2;
                if(i==180) gate.Held=Gate.HoldTicks-1;
                last.Step(new(default,Vector2.UnitY,false,true),i/60d);
            }
            check(last.Manifest?.Outcome==(lethal?Ending.Killed:Ending.Escaped),
                  lethal?"致命伤害优先于坚守完成":"非致命对照正常撤离");
        }
        var a=Sample();
        check(a.Estimate==20 && a.Protected==7,"9 铁与遗物，安全区 3 铁，撤离 20、失败 7");
        a.Bag.Add(1,3);a.Bag.Add(4,1,true);
        check(a.Protected==8 && a.Estimate==26,"铁木分别向下取整，药品优先归还带入库存");
        a.Bag.Move(4,false);a.Bag.Move(4,false);
        check(a.Protected==11 && a.Bag.Value(true)==26,"安全格同 ID 跨区只算一次新增物");
        var fail=Sample();
        var quit=Sample();
        foreach(var r in new[]{fail,quit})
        {
            var foe=new Foe(new(15,0),true);
            r.Enemies.Add(foe);
            for(int i=1;i<=240;i++)
            {
                if(i==60 || i==120 || i==180 || i==240 && r==fail)
                {
                    foe.Recover=0;foe.Windup=1;foe.Target=r.Player;
                }
                else foe.Recover=2;
                r.Step(new(default,Vector2.UnitY,false,i==240),i/60d);
            }
            r.Step(new(default,default,false,true),5);
        }
        var fatal=fail.Manifest!;
        var abandon=quit.Manifest!;
        check(fatal.Outcome==Ending.Killed && fatal.Cause=="追猎者重击" && abandon.Outcome==Ending.Abandoned,
              "末门同帧关闭且致命命中优先于放弃");
        check(fatal.Rows.SequenceEqual(abandon.Rows) && fatal.Score==7 && fatal.Wear.SequenceEqual(abandon.Wear)
              && quit.Gold==0 && fail.Gold==0,"主动和被动失败同物同损，金币清零");
        // 重开文件模拟写入后中断，重复提交不得再次发放或扣耐久。
        string file=Path.GetFullPath(Path.Combine(".tools","ledger-tests",Guid.NewGuid()+".json"));
        Depot.Commit(file,fatal);
        var d=Depot.Commit(file,fatal);
        check(d.Stock[0]==7 && d.Stock[4]==0 && d.Condition.All(n=>n==90) && d.Settled.Count==1,"持久化冒险编号防重放");
        d=Depot.Commit(file,null);
        check(d.Condition.All(n=>n==100) && d.Coins==100 && d.RepairSpent==50,"五件独立维修，费用不进得分");
        d.Condition[0]=3;d.Coins=0;
        var broken=new Run(1729,Schedule.All[0],kit:new(Hero.Prism,Technique.Pulse),depot:d);
        d.Apply(broken.Preview(Ending.Killed));
        bool refused=false;
        try { _=new Run(1729,Schedule.All[0],kit:new(Hero.Prism,Technique.Pulse),depot:d); }
        catch(InvalidOperationException) {refused=true;}
        check(refused && d.Condition[0]==0 && d.Repair() && !d.Broken,"耐久到零锁定，破产仍可换基础套");
    }
}
