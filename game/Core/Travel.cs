using System;
using V=System.Numerics.Vector2;

namespace Overlap.Core;

public record Travel(double Close,double Work,double Walk,double Start)
{
    public double Spare=>Close-Work-Walk-Start;
    public bool Late=>Spare<=0;
}

public sealed partial class Run
{
    private Routes? _counterRoute;
    private readonly Routes?[] _toward=new Routes?[2];

    // 只走到坚守圈边缘。视线受阻才沿距离场前进，无法证实连通就不报余量。
    public double? WalkLength(Gate gate)
    {
        ref var routes=ref _toward[gate==Gates[0]?0:1];
        return Length(Player,gate.Center,Gate.Radius,ref routes);
    }

    // 按当前负重估算途经柜台再去出口的启动余量。绕路会放弃现有启动进度。
    public double? ViaShop(Gate gate)
    {
        if(!Projection || Supplied || Locked!=null || gate.Closed || !gate.Known) return null;
        var toShop=Length(Player,Counter,0,ref _counterRoute);
        var toExit=Length(Counter,gate.Center,Gate.Radius,ref _toward[gate==Gates[0]?0:1]);
        return (gate.Deadline-Tick-Gate.StartTicks-1)/(double)Hz-
            (toShop+toExit)/(108*Pack.Multipliers(Bag.Weight).Speed);
    }

    private double? Length(V at,V end,int radius,ref Routes? routes)
    {
        if(V.Distance(at,end)<=radius) return 0;
        var map=City;
        double walked=0;
        float pad=Crowd.PlayerRadius;
        if(map.Trace(at,end,pad)==1) return V.Distance(at,end)-radius;
        routes??=new Routes();
        routes.Update(map,end);
        for(int i=0;i<StreetPlan.Width+StreetPlan.Height;i++)
        {
            V next=routes.Next(at,end);
            if(next==at || map.Trace(at,next,pad)<1) return null;
            walked+=V.Distance(at,next);
            at=next;
            if(map.Trace(at,end,pad)==1)
                return walked+Math.Max(0,V.Distance(at,end)-radius);
        }
        return null;
    }

    public Travel? Budget(Gate gate,Pickup? plan=null)
    {
        if(gate.Locked || gate.Closed || !gate.Known) return null;
        var length=WalkLength(gate);
        if(!length.HasValue) return null;
        int work=0,weight=Bag.Weight;
        if(plan!=null && !gate.Contains(Player))
        {
            weight=PlanPickup(plan).Weight;
            work=plan.Duration-(plan==_working?Search:0);
        }
        return new((gate.Deadline-Tick)/(double)Hz,work/(double)Hz,
            length.Value/(108*Pack.Multipliers(weight).Speed),(Gate.StartTicks-gate.Charge)/(double)Hz);
    }
}
