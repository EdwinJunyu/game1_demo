using Godot;
using Overlap.Core;
using static Overlap.Game;
using V=Godot.Vector2;

namespace Overlap;

public partial class Fx : Node2D
{
    public Game Game=null!;
    private static readonly Color Teal=new("59ffdc"), Red=new("ff536d"), Amber=new("ffca56");

    public override void _Draw()
    {
        var r=Game.Match;
        if(r==null) return;
        var p=G(r.Player);
        // 圈、前摇、射击提示统一置于会遮挡角色的前景上方。
        DrawRect(new Rect2(-G(Run.Limit),G(Run.Limit)*2),new Color("fa637baa"),false,3);
        foreach(var g in r.Gates)
        {
            if(!g.Known) continue;
            V center=G(g.Center);
            Color c=g.Locked ? Amber : g.Closed ? Red : Teal;
            DrawCircle(center,Gate.Radius,new Color(c,.08f));
            DrawArc(center,Gate.Radius,0,Mathf.Tau,96,c,1.5f);
            for(int i=0;i<40;i++)
            {
                V dir=V.FromAngle(i*Mathf.Tau/40);
                DrawLine(center+dir*76,center+dir*80,c,1);
            }
            for(int i=-1;i<=1;i+=2)
            {
                DrawRect(new Rect2(center+new V(35*i-3,-27),new(6,35)),new Color("151832"));
                DrawRect(new Rect2(center+new V(35*i-2,-26),new(4,25)),c);
            }
            DrawLine(center+new V(-37,-27),center+new V(37,-27),c,2);
        }
        foreach(var e in r.Enemies)
        {
            if(e.Windup<=0) continue;
            var target=G(e.Target);
            DrawCircle(target,22,new Color("ff304838"));
            DrawArc(target,22,0,Mathf.Tau,48,Red,1);
            DrawArc(target,22*e.Windup/(e.Hunter?22f:32f),0,Mathf.Tau,48,Amber,1);
        }
        foreach(var b in r.Effects)
        {
            float a=1-(r.Tick-b.Tick)/9f;
            V start=G(b.At);
            if (b.Hit)
            {
                for(int i=0;i<6;i++)
                {
                    V v=V.FromAngle(i*1.047f+b.Tick);
                    DrawLine(start+v*(1-a)*16,start+v*(1-a)*22,new Color(i%2==0?Amber:Red,a),2);
                }
            }
            else if (a>.5f)
            {
                DrawLine(start+(G(b.End)-start).Normalized()*12,G(b.End),new Color(Teal,(a-.5f)*1.45f),1);
                DrawCircle(start+(G(b.End)-start).Normalized()*14,a*3,Amber);
            }
        }
        // 玩家高亮始终在前景上方，密集人群中保留位置参照。
        DrawColoredPolygon([p+new V(-4,-38),p+new V(4,-38),p+new V(0,-34)],Amber);
        var gun=p-new V(0,12);
        DrawLine(gun+rToV(4),gun+rToV(14),new Color("121128"),5);
        DrawLine(gun+rToV(5),gun+rToV(14),Teal,1.5f);
        V rToV(float length)=>G(r.Aim)*length;
        if(r.Immunity>0) DrawArc(p-new V(0,14),19,0,Mathf.Tau,40,new Color(Red,r.Immunity/52f),1);
        for(int i=0;i<45;i++)
        {
            float t=r.Tick/60f;
            var petal=new V((i*113+t*16)%800-400,(i*47+t*22+Mathf.Sin(i+t)*6)%480-240);
            DrawRect(new Rect2((p+petal).Round(),new(2,1)),new Color("ffa2be97"));
        }
    }
}
