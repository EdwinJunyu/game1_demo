using System;
using System.Collections.Generic;
using V = System.Numerics.Vector2;

namespace Overlap.Core;

// 每步重建空间桶，只枚举相邻格。桶的边长大于避让距离，每对只处理一次。
public sealed class Crowd
{
    public const float Radius=6.5f, PlayerRadius=7, Contact=Radius+PlayerRadius;
    private const int Size=22, Stride=105;
    private readonly int[] _head=new int[Stride*69], _next=new int[500];
    private readonly V[] _push=new V[500];

    public static V MovePlayer(StreetPlan map,List<Foe> enemies,V from,V delta,bool evade)
    {
        V p=map.Slide(from,delta,PlayerRadius);
        if(evade) return p;
        foreach(var foe in enemies)
        {
            V d=p-foe.Foot;
            if(d.LengthSquared()>=Contact*Contact) continue;
            V normal=d.LengthSquared()>.001f ? V.Normalize(d) : V.UnitX;
            // 保留切向滑动，避免连续按住方向键时推着整群敌人走。
            p=map.Slide(p,normal*(Contact-d.Length()),PlayerRadius);
        }
        return p;
    }

    public void Resolve(StreetPlan map,List<Foe> enemies,V player,bool evade,bool avoid)
    {
        int count=enemies.Count;
        for(int pass=0;pass<2;pass++)
        {
            Array.Fill(_head,-1);
            Array.Clear(_push,0,count);
            for(int i=0;i<count;i++)
            {
                var pos=enemies[i].Foot;
                int cell=((int)pos.X+1120)/Size+1+(((int)pos.Y+720)/Size+1)*Stride;
                for(int y=cell-Stride;y<=cell+Stride;y+=Stride)
                for(int k=y-1;k<=y+1;k++)
                for(int j=_head[k];j>=0;j=_next[j])
                {
                    V d=pos-enemies[j].Foot;
                    float sq=d.LengthSquared();
                    if(sq>=20*20) continue;
                    float distance=MathF.Sqrt(sq);
                    float correction=(2*Radius-distance)*.5f;
                    if(correction<=0)
                    {
                        if(!avoid || pass!=0) continue;
                        correction=(20-distance)*.027f;
                    }
                    V direction=distance<.001f ? ((i+j)%2==0 ? V.UnitX:V.UnitY) : d/distance;
                    _push[i]+=direction*correction;
                    _push[j]-=direction*correction;
                }
                _next[i]=_head[cell];
                _head[cell]=i;
            }
            for(int i=0;i<count;i++)
            {
                V push=_push[i];
                if(push.LengthSquared()>9) push=V.Normalize(push)*3;
                V pos=map.Slide(enemies[i].Foot,push,Radius);
                var d=pos-player;
                if(!evade && d.LengthSquared()<Contact*Contact)
                {
                    var normal=d.LengthSquared()>.0001f?V.Normalize(d):V.UnitX;
                    pos=map.Slide(pos,normal*(Contact-d.Length()),Radius);
                }
                enemies[i].Foot=pos;
            }
        }
    }
}
