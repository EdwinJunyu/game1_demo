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
    private readonly Routes?[] _toward=new Routes?[2];

    // 只走到坚守圈边缘。视线受阻才沿距离场前进，无法证实连通就不报余量。
    public double? WalkLength(Gate gate)
    {
        if(gate.Contains(Player)) return 0;
        var map=City;
        var end=gate.Center;
        var at=Player;
        double walked=0;
        float pad=Crowd.PlayerRadius;
        if(map.Trace(at,end,pad)==1) return V.Distance(at,end)-Gate.Radius;
        var routes=_toward[gate==Gates[0]?0:1]??=new Routes();
        routes.Update(map,end);
        for(int i=0;i<StreetPlan.Width+StreetPlan.Height;i++)
        {
            V next=routes.Next(at,end);
            if(next==at || map.Trace(at,next,pad)<1) return null;
            walked+=V.Distance(at,next);
            at=next;
            if(map.Trace(at,end,pad)==1)
                return walked+Math.Max(0,V.Distance(at,end)-Gate.Radius);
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
