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
        if(r.Kit!=null)
        {
            if(!r.Stranded) foreach(var s in r.Sites)
            {
                if(s.Ready>r.Tick || s.Kind==Source.Chest) continue;
                var a=G(s.At);
                if((p-a).LengthSquared()>540*540) continue;
                Color c=s.Id switch {0=>new Color("9bd5ff"),1=>Amber,2=>Red,3=>new Color("ca94ff"),_=>Teal};
                DrawRect(new Rect2(a+new V(-8,-2),new(16,4)),new Color("090c1f"));
                if(s.Breakable)
                {
                    for(int i=0;i<3;i++)
                    {
                        V offset=a+new V(i*6-9,-12+(i%2)*4);
                        DrawRect(new Rect2(offset,new(5,12)),c);
                        DrawRect(new Rect2(offset,new(5,2)),Colors.White);
                    }
                    if(s.Hits>0) DrawLine(a+new V(-9,3),a+new V(-9+4*s.Hits,3),c,2);
                }
                else if(s.Id==4)
                {
                    DrawRect(new Rect2(a-new V(2,12),new(4,12)),c);
                    DrawRect(new Rect2(a-new V(6,8),new(12,4)),c);
                }
                else
                {
                    float dy=1.5f*Mathf.Sin(r.Tick*.06f+a.X);
                    var b=a+new V(0,-7+dy);
                    DrawColoredPolygon([b+V.Up*7,b+V.Right*6,b+V.Down*7,b+V.Left*6],c);
                    DrawLine(b+V.Up*4,b+V.Left*3,Colors.White,1.5f);
                }
                if((r.Filter.Highlight&(1<<s.Id))!=0)
                    DrawArc(a-new V(0,7),12,0,Mathf.Tau,12,new Color(c,.8f),1);
            }
            if(!r.Stranded) foreach(var box in r.Chests)
            {
                V at=G(box);
                DrawRect(new Rect2(at-new V(11,15),new V(22,16)),new Color("17122e"));
                DrawRect(new Rect2(at-new V(10,14),new V(20,13)),new Color("8664db"));
                DrawRect(new Rect2(at-new V(10,10),new V(20,2)),new Color("291c52"));
                DrawRect(new Rect2(at-new V(2,11),new V(4,5)),Amber);
                DrawLine(at-new V(9,14),at+new V(9,-14),new Color("e4cbff"),2);
            }
            if(r.Tick<r.FieldEnd)
            {
                DrawCircle(G(r.Field),92,new Color("42e5ff21"));
                DrawArc(G(r.Field),92,0,Mathf.Tau,64,Teal,1);
                DrawArc(G(r.Field),88,-Mathf.Pi/2,Mathf.Tau*(r.FieldEnd-r.Tick)/210-Mathf.Pi/2,64,Teal,2);
            }
            foreach(var w in r.Waves)
            {
                float t=(r.Tick-w.Start)/20f;
                Color c=w.Kind=="R"?Amber:Teal;
                DrawArc(G(w.Center),w.Radius*(.3f+.7f*Mathf.Sqrt(t)),0,Mathf.Tau,64,new Color(c,1-t),2);
            }
        }
        foreach(var e in r.Enemies)
        {
            var top=G(e.Foot)-new V(0,e.Hunter?60:42);
            if(e.MarkUntil>r.Tick)
                DrawPolyline([top+V.Up*4,top+V.Right*4,top+V.Down*4,top+V.Left*4,top+V.Up*4],Teal,1.75f);
            if(e.StunUntil>r.Tick) DrawLine(top+V.Left*6,top+V.Right*6,Amber,2);
            if(e.Windup<=0 || e.Role!=Role.Commuter) continue;
            var target=G(e.Target);
            DrawCircle(target,22,new Color("ff304838"));
            bool perfect=e.Windup<=Mobility.PerfectWindow;
            DrawArc(target,22,0,Mathf.Tau,48,perfect?Amber:Red,perfect?2:1);
            var warning=G(e.Foot)-new V(0,e.Hunter?49:32);
            DrawRect(new Rect2(warning-new V(1,8),new(2,6)),perfect?Amber:Red);
            DrawCircle(warning,1,perfect?Amber:Red);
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
                var beam=(G(b.End)-start).Normalized();
                if(b.Charged) DrawLine(start,G(b.End),new Color(Teal,.35f*a),10);
                DrawLine(start+beam*12,G(b.End),new Color(b.Charged?Amber:Teal,(a-.5f)*1.45f),b.Charged?3:1);
                DrawCircle(start+(G(b.End)-start).Normalized()*14,a*3,Amber);
            }
        }
        if(r.Motion.Dodging)
        {
            V from=G(r.Motion.From);
            for(int i=0;i<5;i++)
            {
                V d=new(0,-4-4*i);
                DrawLine(from+d+(p-from)*(.1f*(i%3)),p+d,new Color(Teal,.42f+i*.1f),i%2==0?2:1);
            }
            DrawArc(p-new V(0,13),18,0,Mathf.Tau,36,Teal,1);
        }
        int since=r.Tick-r.Motion.LastPerfect;
        if(since>=0 && since<22)
        {
            DrawArc(G(r.Motion.From),18+since*2,0,Mathf.Tau,48,new Color(Teal,1-since/22f),2);
            for(int i=0;i<12;i++)
            {
                V dir=V.FromAngle(i*Mathf.Tau/12);
                DrawLine(G(r.Motion.From)+dir*(18+since*2),G(r.Motion.From)+dir*(27+since*2),new Color(Amber,1-since/22f),1);
            }
        }
        if(r.Kit!=null)
        {
            // 焰的赤色双飘带与澪的环绕印片在相同武器下仍能区分角色。
            float phase=r.Tick*.09f;
            if(r.Close)
            {
                float side=r.Aim.X<0?1:-1;
                for(int j=0;j<2;j++)
                    DrawPolyline([p+new V(3*side,-19),p+new V(10*side,-18+j*2),
                        p+new V((19-4*j)*side,-19+j*4+2*Mathf.Sin(phase))],j==0?Red:Amber,2);
            }
            else for(int j=0;j<3;j++)
            {
                V d=V.FromAngle(phase*.45f+j*Mathf.Tau/3);
                V at=p+new V(18*d.X,6*d.Y-13);
                DrawLine(at+new V(-1,2),at+new V(1,-2),Teal,2);
            }
        }
        // 把特殊攻击范围放在技能特效上层，实线是封路带，细虚线为锁定方向。
        foreach(var h in r.Hazards)
        {
            if(h.Kind==HazardKind.Signal)
            {
                var at=G(h.Projectile(r.Tick));
                DrawCircle(at,7,Red);DrawCircle(at,4,Colors.White);
            }
            if(h.Kind!=HazardKind.Barrier) continue;
            DrawLine(G(h.At),G(h.End),new Color("ff325b66"),20);
            DrawDashedLine(G(h.At),G(h.End),Amber,4,6);
        }
        foreach(var e in r.Enemies)
        {
            if(e.Role==Role.Commuter || e.Windup<=0) continue;
            var rail=Run.Blocking(e);
            var a=G(rail?e.Target-Run.Rail(e):e.Foot);
            var b=G(rail?e.Target+Run.Rail(e):e.Target);
            var tint=e.Windup<=7?Amber:Red;
            DrawLine(a,b,new Color(tint,.26f),rail?22:e.Role==Role.Conductor?34:24);
            DrawDashedLine(a,b,tint,2,5);
            DrawArc(b,10,0,Mathf.Tau,20,tint,2);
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
