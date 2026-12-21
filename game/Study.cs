using Godot;
using System;
using System.Collections.Generic;

using System.IO;
using System.Linq;
using V=Godot.Vector2;

namespace Overlap;

// 单独的渲染实验，完全绕开 Run、物理、战斗和逐局存储。
public partial class Study(Street map, bool film, bool quick) : Node2D
{
    private static readonly int[] Counts=[50,200,250,300,350,500];
    private readonly List<double> _ms=[], _cpu=[], _gpu=[];
    private readonly V[] _points=new V[500];
    private readonly System.Diagnostics.Process _process=System.Diagnostics.Process.GetCurrentProcess();
    private int _index, _frame;
    private long _peak;
    private double _start, _previous;
    private string _folder="";
    private Rid _viewport;
    private float _time;
    private V _foot;
    private int Count => Counts[_index%6];
    private bool Lit => _index%12<6;
    private static double Now()=>Godot.Time.GetTicksUsec()/1e6;
    private int Warm=>quick?1:30;
    private int Duration=>quick?3:60;

    public override void _Ready()
    {
        Engine.MaxFps=0;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        ZIndex=8;
        _viewport=GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(_viewport,!film);
        var rng=new Random(1729);
        for(int i=0;i<_points.Length;i++) _points[i]=new(rng.Next(-279,280),rng.Next(-115,140));
        if(film) return;

        _folder=Path.Combine(OS.GetExecutablePath().GetBaseDir(),"captures",
            (quick?"quick-":"bench-")+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder,"host.txt"),
            $"Godot {Engine.GetVersionInfo()["string"]} debug={OS.IsDebugBuild()} .NET {System.Environment.Version}\n"+
            $"{OS.GetProcessorName()} RAM {OS.GetMemoryInfo()["physical"]}\n"+
            $"{RenderingServer.GetVideoAdapterName()} {RenderingServer.GetVideoAdapterApiVersion()}\n"+
            $"window {DisplayServer.WindowGetSize()} vsync {DisplayServer.WindowGetVsyncMode()} cap {Engine.MaxFps} seed 1729\n"+
            $"warmup {Warm}s sample {Duration}s collision NA navigation NA\n");
        File.WriteAllText(Path.Combine(_folder,"summary.csv"),
            "round,lighting,count,frames,seconds,median_ms,p95_ms,fps,peak_working_set_mib,render_cpu_p95_ms,render_gpu_p95_ms,budget_ms\n");
        BeginRound();
    }

    private void BeginRound()
    {
        _ms.Clear(); _cpu.Clear(); _gpu.Clear();
        _peak=0;
        map.SetLighting(Lit);
        _previous=_start=Now();
    }

    public override void _Process(double delta)
    {
        if(film)
        {
            // 八段各 241 帧。30 fps，4 秒去程 1000 px，4 秒回到原点。
            int part=_frame/241;
            int frame=_frame%241;
            if(part>=8) { GetTree().Quit(); return; }
            if(frame==0) map.SetLighting(part<4);
            _time=frame/30f;
            float z=(part%4) switch {0=>.8f,1=>1,2=>1.2f,_=>1-.2f*Mathf.Cos(_time*Mathf.Pi/4)};
            _foot=new(-500+1000*(1-Math.Abs(frame-120)/120f),-70);
            map.Follow(_foot,frame<120?V.Right:V.Left,_time,true,z);
            _frame++;
            return;
        }
        double now=Now(), elapsed=now-_start;
        if(_previous-_start>=Warm)
        {
            // 用实际相邻帧的墙钟差，规避引擎平滑 delta 或暂停追帧造成的低估。
            _ms.Add((now-_previous)*1000);
            _cpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(_viewport));
            _gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(_viewport));
            if (_ms.Count%60==1)
            {
                _process.Refresh();
                _peak=Math.Max(_peak,_process.WorkingSet64);
            }
        }
        _previous=now;
        if(elapsed>=Warm+Duration && _ms.Count>0)
        {
            SaveRound();
            if(++_index>=(quick?12:36)) { GetTree().Quit();return; }
            BeginRound();
            elapsed=0;
        }
        _time=(float)elapsed;
        _foot=new(140*Mathf.Sin(_time*.9f),-70+47*Mathf.Sin(_time*.65f));
        map.Follow(_foot,V.Right,_time,true);
        for(int i=0;i<Count;i++)
        {
            var orbit=V.FromAngle(_time*1.6f+i*2.39f)*17;
            map.Actor(i,_foot+_points[i]+orbit,(int)(_time*8)+i);
        }
        map.EndActors(Count);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if(film) return;
        for(int i=0;i<24;i++)
        {
            V dir=V.FromAngle(i*2.39f+_time*.6f);
            V pos=_foot+dir*(28+(_time*60+i*11)%113);
            DrawLine(pos,pos+dir*9,i%2==0?new Color("ffc651"):new Color("56e9ff"),1);
        }
    }

    private static double Percentile(List<double> values,double p) =>
        values.Order().ElementAt((int)Math.Ceiling(p*values.Count)-1);

    private void SaveRound()
    {
        int round=_index/12+1;
        string mode=Lit?"on":"off";
        double secs=_ms.Sum()/1000;
        double limit=Count<=200?16.67:Count<300?22.22:33;
        string row=FormattableString.Invariant($"{round},{mode},{Count},{_ms.Count},{secs:F4},{Percentile(_ms,.5):F4},{Percentile(_ms,.95):F4},{_ms.Count/secs:F2},{_peak/1048576d:F1},{Percentile(_cpu,.95):F4},{Percentile(_gpu,.95):F4},{limit}");
        using (var file=new StreamWriter(Path.Combine(_folder,$"{round}-{mode}-{Count}.csv")))
        {
            file.WriteLine("interval_ms,cpu_ms,gpu_ms");
            for(int i=0;i<_ms.Count;i++)
                file.WriteLine(FormattableString.Invariant($"{_ms[i]:F4},{_cpu[i]:F4},{_gpu[i]:F4}"));
        }
        File.AppendAllText(Path.Combine(_folder,"summary.csv"),row+"\n");
        GD.Print(row);
    }
}
