using System;
using System.Linq;
using V=System.Numerics.Vector2;

namespace Overlap.Core;

// 测试局只能从独立工厂创建。所有捷径都校验实例标志，正式冒险无法调用。
public sealed partial class Run
{
    public bool Testing {get;private set;}
    public bool Invincible {get;private set;}
    public static Schedule ShortPlan(int seconds)
    {
        if(seconds<30 || seconds>3600) throw new ArgumentOutOfRangeException(nameof(seconds));
        return new("LAB",seconds*72/100,seconds*80/100,seconds*92/100,seconds);
    }
    public static Run Practice(int seed,int seconds,Loadout kit,Slot sandbox)
    {
        return new(seed,ShortPlan(seconds),kit:kit,slot:sandbox){Testing=true};
    }

    public string Trigger(int action)
    {
        if(!Testing || Result!=null) throw new InvalidOperationException("仅限测试局");
        // 时间跳转只向前，下一次 Step 仍执行正式的关门、攻击与撤离判定。
        int target=action switch {
            2=>Plan.Collapse/4,3=>Plan.Collapse/2,4=>Plan.Collapse*3/4,
            5=>Plan.Warning,6=>Plan.Collapse,7=>Plan.First,8=>Plan.Last,_=>0};
        if(target>0)
        {
            if(Tick>=target*Hz) return "该时间点已过，请重开测试";
            Tick=target*Hz-1;
            _wave=Tick/(60*Hz);
            _next=Tick+1;
            if(target>Plan.Collapse) ClearWorld();
        }
        else switch(action)
        {
            case 9: Pending+=24;break;
            case 10:
                for(int i=1;i<=3 && Enemies.Count<Cap;i++)
                {
                    var at=City.NearbyFree(Player+new V(100+i*22,(i-2)*60),8);
                    Enemies.Add(new(at){Serial=++_serial,Role=(Role)i,Life=i==3?10:i==2?5:3});
                }
                break;
            case 11:
                if(Conductor==null) return "车长已击败，请重开测试";
                Player=Platform-new V(120,0);break;
            case 12:
                if(_worldSpawned || Overlap || Enemies.Count>=Cap) return "世界 Boss 已出现、已灾变或敌群已满";
                SummonWorld();break;
            case 13: _hunters++;break;
            case 14: Reward(120);break;
            case 15: Hp=100;Motion.Gain(100);Motion.Restore(100);QReady=EReady=RReady=0;break;
            case 16: Invincible=!Invincible;return Invincible?"无敌开启":"无敌关闭";
            case 17: foreach(var gate in Gates) gate.Known=true;break;
            case 18: case 19: Player=Gates[action-18].Center;break;
            case 20: case 21:
                var g=Locked??Gates.FirstOrDefault(x=>!x.Closed);
                if(g==null) return "无可用通道，请重开测试";
                Player=g.Center;g.Known=g.Locked=true;g.Outside=0;
                g.Held=action==21?Gate.HoldTicks-1:0;
                break;
            case 22: Invincible=false;Immunity=0;Hp=0;LastHit="测试伤害";break;
            case 28: Player=Workbench;break;
            case 23: Player=Counter;break;
            default: throw new ArgumentOutOfRangeException(nameof(action));
        }
        Note("测试操作 "+action);
        return "测试事件已触发";
    }
}
