using System;
using System.Collections.Generic;
using V = System.Numerics.Vector2;

namespace Overlap.Core;

public readonly record struct Prop(string Art, V Foot);
public readonly record struct Wall(V Min, V Max)
{
    public bool Inside(V p, float pad) => p.X>Min.X-pad && p.X<Max.X+pad &&
                                           p.Y>Min.Y-pad && p.Y<Max.Y+pad;
    // 线段对膨胀后的矩形做裁剪。返回第一次触墙的参数，射击和导航共用。
    public float Cut(V p, V d, float pad)
    {
        float near=0, far=1;
        static bool Clip(float a,float b,float v,ref float lo,ref float hi)
        {
            if (Math.Abs(v)<1e-6f) return a<0 && b>0;
            a/=v; b/=v;
            lo=Math.Max(lo,Math.Min(a,b));
            hi=Math.Min(hi,Math.Max(a,b));
            return lo<hi;
        }
        return Clip(Min.X-pad-p.X,Max.X+pad-p.X,d.X,ref near,ref far) &&
               Clip(Min.Y-pad-p.Y,Max.Y+pad-p.Y,d.Y,ref near,ref far) ? near : 1;
    }
}

public sealed class StreetPlan
{
    public static readonly V Hardware=new(-268,-130);
    public static readonly V Store = new(0,-53);
    public static readonly Wall Door = new(new(-12,-102),new(12,-53));
    public static readonly StreetPlan Open = new(false), Shut = new(true);
    private static readonly StreetPlan Alternate=new(false,true),AlternateShut=new(true,true);
    public bool Closed {get;}
    public static StreetPlan For(int seed,bool closed)
    {
        if(Array.IndexOf(Run.Seeds,seed)%2==1) return closed?AlternateShut:Alternate;
        return closed?Shut:Open;
    }
    public readonly List<Prop> Props = [];
    private readonly List<Wall> _walls = [];
    private const int Bin=32, Columns=71;
    private readonly List<Wall>?[] _bins = new List<Wall>?[Columns*46];
    public const int Cell=8, Width=281, Height=181;
    public readonly bool[] Clear = new bool[Width*Height];

    private StreetPlan(bool closed,bool alternate=false)
    {
        Closed=closed;
        // 从同一份脚底数据生成美术和地面轮廓。店面留出 24 px 的通道。
        void Add(string art,V at,float half,float depth)
        {
            Props.Add(new(art,at));
            _walls.Add(new(at-new V(half,depth),at+new V(half,0)));
        }
        for(int x=-2;x<=2;x++) for(int y=-2;y<=2;y++)
        {
            V corner=new(x*512,y*384);
            // 站钟与店门固定。第二种街巷布局移动树木与售货机，绘制和碰撞共用坐标。
            Add("tree",corner+(alternate?new V(168,-86):new V(-182,83)),5,8);
            Add("vend",corner+(alternate?new V(-150,69):new V(133,-55)),15,13);
            Add("clock",corner+new V(-125,-38),6,6);
        }
        _walls.Add(new(new(-85,-102),new(-12,-53)));
        _walls.Add(new(new(12,-102),new(85,-53)));
        if(closed) _walls.Add(Door);
        _walls.Add(new(Hardware-new V(76,38),Hardware+new V(76,0)));
        foreach(var w in _walls)
        {
            V lo=V.Clamp(w.Min-new V(12),-Run.Limit,Run.Limit)+Run.Limit;
            V hi=V.Clamp(w.Max+new V(12),-Run.Limit,Run.Limit)+Run.Limit;
            for(int y=(int)lo.Y/Bin;y<=(int)hi.Y/Bin;y++)
            for(int x=(int)lo.X/Bin;x<=(int)hi.X/Bin;x++)
                (_bins[y*Columns+x]??=[]).Add(w);
        }
        for(int i=0;i<Clear.Length;i++) Clear[i]=Fits(Point(i),8);
    }

    private List<Wall>? Nearby(V p) => _bins[(int)(p.X+Run.Limit.X)/Bin+
                                            (int)(p.Y+Run.Limit.Y)/Bin*Columns];
    public bool Fits(V p,float radius)
    {
        if(V.Abs(p).X>Run.Limit.X || V.Abs(p).Y>Run.Limit.Y) return false;
        if(Nearby(p) is { } walls)
            foreach(var w in walls) if(w.Inside(p,radius)) return false;
        return true;
    }

    public V Slide(V from,V delta,float radius)
    {
        // 拆轴保留沿墙分量。单步位移小于最薄的膨胀墙体，闪避也不能穿墙。
        V p=V.Clamp(from+delta,-Run.Limit,Run.Limit);
        if(Nearby(p) is not { } walls) return p;
        foreach(var w in walls)
        {
            if(w.Inside(new(p.X,from.Y),radius))
                p.X=delta.X>0 ? w.Min.X-radius : w.Max.X+radius;
            if(w.Inside(p,radius))
                p.Y=delta.Y>0 ? w.Min.Y-radius : w.Max.Y+radius;
        }
        return p;
    }

    public float Trace(V from,V to,float pad=0)
    {
        V lo=V.Min(from,to)-new V(pad),hi=V.Max(from,to)+new V(pad);
        float t=1;
        foreach(var w in _walls)
        {
            if(w.Min.X>=hi.X || w.Max.X<=lo.X || w.Min.Y>=hi.Y || w.Max.Y<=lo.Y) continue;
            t=Math.Min(t,w.Cut(from,to-from,pad));
        }
        return t;
    }

    public bool GateFits(V center)
    {
        float margin=Gate.Radius+Crowd.PlayerRadius;
        if(Math.Abs(center.X)+margin>Run.Limit.X || Math.Abs(center.Y)+margin>Run.Limit.Y) return false;
        foreach(var w in _walls)
        {
            var closest=V.Clamp(center,w.Min-new V(Crowd.PlayerRadius),w.Max+new V(Crowd.PlayerRadius));
            if(V.DistanceSquared(center,closest)<Gate.Radius*Gate.Radius) return false;
        }
        return true;
    }

    public V GateSite(V seedPoint)
    {
        // 不再只检查圆心。用固定序列找最近的空旷街面，不额外消耗敌潮随机流。
        if(GateFits(seedPoint)) return seedPoint;
        for(int radius=4;radius<=256;radius+=4)
        for(int i=0;i<32;i++)
        {
            float angle=MathF.Tau*i/32;
            V p=seedPoint+V.Round(new V(MathF.Cos(angle),MathF.Sin(angle))*radius);
            if(GateFits(p)) return p;
        }
        throw new InvalidOperationException("街区无可用撤离区");
    }

    public V NearbyFree(V p,float radius)
    {
        if(Fits(p,radius)) return p;
        for(int r=4;r<=200;r+=4)
        for(int i=0;i<8;i++)
        {
            V q=p+new V(MathF.Cos(i*MathF.PI/4),MathF.Sin(i*MathF.PI/4))*r;
            if(Fits(q,radius)) return q;
        }
        throw new InvalidOperationException("街区没有可用落脚点");
    }

    public static V Point(int i) => new V(i%Width,i/Width)*Cell-Run.Limit;
    public static int Index(V p) => (int)MathF.Round((p.X+Run.Limit.X)/Cell)+
                                   (int)MathF.Round((p.Y+Run.Limit.Y)/Cell)*Width;
}

// 所有追踪者共享从目标倒推的距离场。目标换格才刷新，避免逐敌求整条路径。
public sealed class Routes
{
    private readonly int[] _distance=new int[StreetPlan.Width*StreetPlan.Height];
    private readonly int[] _queue=new int[StreetPlan.Width*StreetPlan.Height];
    private int _goal=-1;
    private StreetPlan? _plan;
    public void Update(StreetPlan map,V target)
    {
        const int w=StreetPlan.Width;
        int goal=StreetPlan.Index(target);
        if(_plan==map && goal==_goal) return;
        _plan=map;
        _goal=goal;
        Array.Fill(_distance,int.MaxValue);
        int head=0, tail=0;
        void Visit(int index,int distance)
        {
            if((uint)index>=(uint)_distance.Length || !map.Clear[index] || _distance[index]!=int.MaxValue) return;
            _distance[index]=distance;
            _queue[tail++]=index;
        }
        Visit(goal,0);
        if(tail==0)
        {
            for(int y=-1;y<=1;y++) for(int x=-1;x<=1;x++)
            {
                int i=goal+y*w+x;
                if((uint)i<(uint)_distance.Length && map.Trace(target,StreetPlan.Point(i),6.5f)==1)
                    Visit(i,0);
            }
        }
        while(head<tail)
        {
            int i=_queue[head++],d=_distance[i]+1;
            if(i%w!=0) Visit(i-1,d);
            if(i%w!=w-1) Visit(i+1,d);
            Visit(i-w,d); Visit(i+w,d);
        }
    }

    public bool Reachable(V p) => _distance[StreetPlan.Index(p)]<int.MaxValue;
    public V Next(V p,V target)
    {
        const int w=StreetPlan.Width;
        int cell=StreetPlan.Index(p);
        float best=float.MaxValue;
        V point=target;
        for(int y=-1;y<=1;y++) for(int x=-1;x<=1;x++)
        {
            int i=cell+y*w+x;
            if((uint)i>=(uint)_distance.Length || Math.Abs(i%w-cell%w)>1 || _distance[i]==int.MaxValue) continue;
            if(x!=0 && y!=0 && (!_plan!.Clear[cell+x] || !_plan.Clear[cell+y*w])) continue;
            V q=StreetPlan.Point(i);
            float cost=_distance[i]*StreetPlan.Cell+V.Distance(p,q)*.35f;
            if(cost>=best) continue;
            best=cost;
            point=q;
        }
        return point;
    }
}
