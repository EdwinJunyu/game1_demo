using System;
using System.Collections.Generic;
using System.Linq;
using V=System.Numerics.Vector2;

namespace Overlap.Core;

// 所有系统只读同一个 60 Hz 步进。保留小数余量，菜单切换不重置时钟。
public enum Panel { Bag, Map, Shop, Upgrade, Evolution, Settings }
public sealed class SessionClock
{
    private readonly List<Panel> _stack=[];
    public Panel? Top => _stack.Count==0?null:_stack[^1];
    public int Rate => _stack.Count==0?10:_stack.All(p=>p is Panel.Bag or Panel.Map)?7:0;
    private int _tenths;
    public bool Open(Panel panel,bool busy=false)
    {
        if(_stack.Contains(panel) || busy && panel is Panel.Bag or Panel.Map) return false;
        _stack.Add(panel);
        return true;
    }
    public void Back() { if(_stack.Count>0) _stack.RemoveAt(_stack.Count-1); }
    public bool Pulse()
    {
        _tenths+=Rate;
        if(_tenths<10) return false;
        _tenths-=10;
        return true;
    }
}

public record Item(string Id,string Name,int Weight,int Stack,int Value);
public sealed class Pack
{
    public const string Version="E01-V1";
    public const int Rated=70,Hard=100,Slots=16,Secure=4,DurabilityLoss=10,RegionLimit=20;
    public static readonly Item[] Items=[
        new("mat_iron","铁料",1,10,1),new("mat_wood","木料",1,10,1),
        new("rare_relic","稀有遗物",4,2,8),new("gear_spare","备用装备",6,1,12),
        new("med_vial","医疗药品",1,3,3)];
    // E01 冻结的分区计数。正式结算与跨局耐久在 M3 接入。
    public const int NormalDrops=10,RepairPrice=1;
    public static (float Speed,float Cost,float Regen) Multipliers(int weight)
    {
        float t=Math.Clamp((weight-Rated)/(float)(Hard-Rated),0,1);
        return (1-.2f*t,1+.3f*t,1-.2f*t);
    }
    public int[] Normal { get; }=new int[Items.Length];
    public int[] Safe { get; }=new int[Items.Length];
    public int Weight=>Items.Select((it,i)=>it.Weight*(Normal[i]+Safe[i])).Sum();
    public int Used(bool safe)=>Items.Select((it,i)=>((safe?Safe:Normal)[i]+it.Stack-1)/it.Stack).Sum();
    // 同 ID 合并计格，移区不重复计重。返回实际收到的数量。
    public int Add(int id,int count,bool safe=false,bool auto=false,int limit=Rated)
    {
        if(auto && safe) return 0;
        var dest=safe?Safe:Normal;
        var item=Items[id];
        int free=(safe?Secure:Slots)-Used(safe);
        int room=free*item.Stack+(item.Stack-dest[id]%item.Stack)%item.Stack;
        int allowed=((auto?Math.Min(Rated,limit):Hard)-Weight)/item.Weight;
        int taken=Math.Max(0,Math.Min(count,Math.Min(room,allowed)));
        dest[id]+=taken;
        return taken;
    }
    public bool Move(int id,bool fromSafe)
    {
        var src=fromSafe?Safe:Normal;
        if(src[id]==0) return false;
        src[id]--;
        if(Add(id,1,!fromSafe)==1) return true;
        src[id]++;
        return false;
    }
}
public record Choice(string Id,string Title,string Detail);
public sealed partial class Run
{
    public Pack Bag { get; }=new();
    public readonly List<V> Chests=[new(66,12),new(-246,130),new(390,-206),new(-480,-306),new(665,270)];
    public int Search,Medical;
    public bool Busy=>Search>0 || Medical>0;
    public int NearbyChest=>Chests.FindIndex(p=>V.DistanceSquared(p,Player)<=38*38 && City.Trace(Player,p)==1);
    public int Level { get; private set; }=1;
    public int Gold { get; private set; }
    public int XP { get; private set; }
    public int Needed=>10+(Level-1)*8;
    public int Refreshes { get; private set; }
    public readonly List<Choice> Offers=[];
    public readonly List<string> Build=[];
    public bool Evolving=>Level==3 || Level==5;
    private int _rotation;
    private static readonly Choice[] Pool=[
        new("resonance","同频共振","声波与 E 伤害 +1"),
        new("tempo","急速节拍","普攻间隔缩短 1 步，最多三级"),
        new("surge","充能电池","立即获得 45 点能量"),
        new("power","聚焦放大","声波、Q 和近身大招伤害 +1"),
        new("supply","应急补给","恢复 25 生命与 40 体力")];

    internal void Reward(int kills)
    {
        Gold+=kills;
        XP+=kills;
    }

    // 升级选择使用独立的轮转顺序，刷新和选项不会扰动刷怪随机数。
    public bool Offer()
    {
        if(Kit==null || Result!=null || Busy || Offers.Count>0 || XP<Needed) return false;
        XP-=Needed;
        Level++;
        if(Level==2)
        {
            Offers.Add(new("frost","冷凝场","装备 E，持续减速并积累控制"));
            Offers.Add(new("shock","震荡雷","装备 E，在远处引爆冲击波"));
            Offers.Add(new("reserve","战术储备","装备冷凝场并获得 15 金币，先冷却 15 秒"));
        }
        else if(Level==3)
        {
            Offers.Add(new("fan","扇形","三道声波覆盖近处，后续解锁回响"));
            Offers.Add(new("pierce","贯穿","声波穿过整列敌人，后续解锁折返"));
        }
        else if(Level==5)
        {
            Offers.Add(BellForm==Branch.Fan?new("echo","回响","扇形声波追加一次齐射"):new("return","折返","贯穿声波沿射线折返一次"));
        }
        else Roll();
        return true;
    }

    private void Roll()
    {
        Offers.Clear();
        while(Offers.Count<3)
        {
            var choice=Pool[_rotation++%Pool.Length];
            if(choice.Id=="tempo" && Haste>=3) continue;
            Offers.Add(choice);
        }
    }

    public bool Refresh()
    {
        if(Offers.Count==0 || Level<=3 || Evolving || Gold<5) return false;
        Gold-=5;
        Refreshes++;
        Roll();
        return true;
    }
    public void Choose(int row)
    {
        if((uint)row>=(uint)Offers.Count) return;
        string id=Offers[row].Id;
        switch(id)
        {
            case "frost": ESlot=Support.Frost; break;
            case "shock": ESlot=Support.Shock; break;
            case "reserve": ESlot=Support.Frost; Gold+=15; EReady=Tick+900; break;
            case "fan": BellForm=Branch.Fan; break;
            case "pierce": BellForm=Branch.Pierce; break;
            case "echo": BellForm=Branch.Echo; break;
            case "return": BellForm=Branch.Return; break;
            case "resonance": Resonance++; break;
            case "power": Power++; break;
            case "tempo": Haste++; break;
            case "surge": Motion.Gain(45); break;
            case "supply": Hp=Math.Min(100,Hp+25); Motion.Restore(40); break;
            default: throw new InvalidOperationException(id);
        }
        Build.Add(id);
        Note("升级 "+id);
        Offers.Clear();
    }

    public bool Buy(int row)
    {
        if(Gold<10 || row is <0 or >2 || row==2 && Stranded) return false;
        if(row==2)
        {
            if(Bag.Add(4,1)==0) return false;
        }
        else ESlot=row==0?Support.Frost:Support.Shock;
        Gold-=10;
        Note("购买 "+row);
        return true;
    }

    private void Interact(Controls input,V move)
    {
        if(move!=V.Zero || Motion.Dodging || input.Q || input.E || input.R)
        {
            if(Busy) Hint("交互已取消");
            Search=Medical=0;
            return;
        }
        if(input.Heal && !Busy)
        {
            if(Bag.Normal[4]==0 || Hp==100) Hint(Hp==100?"生命已满":"普通区没有药品");
            else {Medical=90; Note("医疗开始");}
        }
        if(Medical>0)
        {
            if(--Medical==0)
            {
                Bag.Normal[4]--;
                Hp=Math.Min(100,Hp+35);
                Note("医疗完成");
                Hint("使用药品  +35");
            }
            return;
        }
        if(!input.Activate || Stranded || NearbyChest<0) {Search=0;return;}
        if(++Search<90) return;
        Search=0;
        Chests.RemoveAt(NearbyChest);
        int metal=Bag.Add(0,5),vials=Bag.Add(4,1);
        Gold+=10;
        Hint($"铁料 ×{metal}   药品 ×{vials}   金币 +10");
        Note("搜箱完成");
    }
}
