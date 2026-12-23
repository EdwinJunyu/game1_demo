using System;
using System.Collections.Generic;

using System.IO;
using System.Linq;
using Godot;
using Overlap.Core;

namespace Overlap;

public partial class Game
{
    private Bench? _bench;
    private readonly record struct Frame(double Ms,double Cpu,double Gpu);

    // 物理拆分按 60Hz 的模拟时间离线执行；全开模式按真实墙钟计时，正常走游戏的物理和绘制回调。
    private sealed class Bench
    {
        private static readonly int[] Counts=[50,200,250,300,350,500];
        private readonly Game _game;
        private readonly bool _layers, _quick, _slice;
        private readonly List<Frame> _frames=new(24000);
        private readonly string _dir;
        private readonly Rid _rid;
        private readonly System.Diagnostics.Process _proc=System.Diagnostics.Process.GetCurrentProcess();
        private int _index;
        private long _peak;
        private double _start,_prev;
        private Trial _test=null!;
        private int Warm=>_quick?1:30;
        private int Seconds=>_quick?3:60;
        private int Round=>_index/(_layers?24:6)+1;
        private int Count=>Counts[_index%6];
        private Layer Level=>_layers?(Layer)(_index/6%4):Layer.Navigation;
        private int Runs=>(_quick?1:3)*(_layers?24:6);
        private static double Now=>Godot.Time.GetTicksUsec()/1e6;

        internal Bench(Game game,bool layers,bool quick,bool slice)
        {
            _game=game;
            _slice=slice;
            _layers=layers;
            _quick=quick;
            Engine.MaxFps=0;
            if(!layers) DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            _rid=game.GetViewport().GetViewportRid();
            if(!layers) RenderingServer.ViewportSetMeasureRenderTime(_rid,true);
            _dir=Path.Combine(Path.GetDirectoryName(game.CaptureDir)!,(_slice?"M5-":"M1-")+(quick?"quick-":"")+
                (layers?"layers-":"full-")+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(_dir);
            File.WriteAllText(Path.Combine(_dir,"host.txt"),
                $"Godot {Engine.GetVersionInfo()["string"]} debug={OS.IsDebugBuild()} .NET {System.Environment.Version}\n"+
                $"{OS.GetProcessorName()} RAM {OS.GetMemoryInfo()["physical"]}\n"+
                $"{RenderingServer.GetVideoAdapterName()} {RenderingServer.GetVideoAdapterApiVersion()}\n"+
                $"window {DisplayServer.WindowGetSize()} vsync {DisplayServer.WindowGetVsyncMode()} cap {Engine.MaxFps} seed 1729\n"+
                $"warmup={Warm} sample={Seconds} clock={(layers?"simulation":"wall")} ticks={Engine.PhysicsTicksPerSecond}\n");
            File.WriteAllText(Path.Combine(_dir,"summary.csv"),
                "round,stage,count,min_visible,max_visible,steps,kills,hits,step_median,step_p95,contact_p95,nav_p95,attack_p95,working_mib,frames,seconds,median_ms,p95_ms,fps,render_cpu_p95,render_gpu_p95\n");
            Begin();
        }

        private void Begin()
        {
            _frames.Clear();
            _peak=0;
            _test=new Trial(Count,Level,_slice);
            if(_slice) _game.Map.SetHardware(2);
            _game.Match=Run.Load(_test);
            _game.Toast="";
            _game.Zoom=1;
            _game._moving=true;
            _prev=_start=Now;
        }

        public void Physics()
        {
            if(_layers) return;
            _game.Advance(_test.Input(_game.Match.Tick));
        }

        public void Process()
        {
            if(_layers)
            {
                // 不进行渲染。每轮 1800 步预热、3600 步计时，逐个增加真实模拟组件。
                for(int i=0;i<(Warm+Seconds)*Run.Hz;i++)
                {
                    _game.Match.Step(_test.Input(i),i/(double)Run.Hz);
                    if(i==Warm*Run.Hz-1) _test.Samples.Clear();
                    if(i>=Warm*Run.Hz && i%60==0) Memory();
                }
                Finish();
                return;
            }
            double now=Now;
            if(_prev<_start+Warm) _test.Samples.Clear();
            else
            {
                _frames.Add(new((now-_prev)*1000,RenderingServer.ViewportGetMeasuredRenderTimeCpu(_rid),
                    RenderingServer.ViewportGetMeasuredRenderTimeGpu(_rid)));
                if(_frames.Count%60==1) Memory();
            }
            _prev=now;
            if(now-_start>=Warm+Seconds) Finish();
        }

        private void Memory()
        {
            _proc.Refresh();
            _peak=Math.Max(_peak,_proc.WorkingSet64);
        }

        private static double P(IEnumerable<double> data,double p=.95)
        {
            var values=data.Order().ToArray();
            return values[(int)Math.Ceiling(values.Length*p)-1];
        }

        private void Finish()
        {
            string stage=_layers?Level.ToString():"Full";
            string prefix=Path.Combine(_dir,$"{Round}-{stage}-{Count}");
            var steps=_test.Samples;
            using(var output=new StreamWriter(prefix+"-steps.csv"))
            {
                output.WriteLine("step_ms,contact_ms,nav_ms,attack_ms,visible,active,kills,hits");
                foreach(var s in steps)
                    output.WriteLine(FormattableString.Invariant($"{s.Total:F6},{s.Contact:F6},{s.Nav:F6},{s.Attack:F6},{s.Visible},{s.Active},{s.Kills},{s.Hits}"));
            }
            string row=FormattableString.Invariant($"{Round},{stage},{Count},{steps.Min(s=>s.Visible)},{steps.Max(s=>s.Visible)},{steps.Count},{steps[^1].Kills},{steps[^1].Hits},{P(steps.Select(s=>s.Total),.5):F6},{P(steps.Select(s=>s.Total)):F6},{P(steps.Select(s=>s.Contact)):F6},{P(steps.Select(s=>s.Nav)):F6},{P(steps.Select(s=>s.Attack)):F6},{_peak/1048576d:F2}");
            if(_layers) row+=",,,,,,,";
            else
            {
                using var output=new StreamWriter(prefix+"-frames.csv");
                output.WriteLine("interval_ms,render_cpu_ms,render_gpu_ms");
                foreach(var f in _frames)
                    output.WriteLine(FormattableString.Invariant($"{f.Ms:F6},{f.Cpu:F6},{f.Gpu:F6}"));
                double seconds=_frames.Sum(f=>f.Ms)/1000;
                row+=FormattableString.Invariant($",{_frames.Count},{seconds:F5},{P(_frames.Select(f=>f.Ms),.5):F6},{P(_frames.Select(f=>f.Ms)):F6},{_frames.Count/seconds:F3},{P(_frames.Select(f=>f.Cpu)):F6},{P(_frames.Select(f=>f.Gpu)):F6}");
            }
            File.AppendAllText(Path.Combine(_dir,"summary.csv"),row+"\n");
            GD.Print(row);
            if(++_index<Runs) Begin();
            else { _proc.Dispose(); _game.GetTree().Quit(); }
        }
    }
}
