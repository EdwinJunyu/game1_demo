using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;
using Overlap.Core;

namespace Overlap;

public partial class Game
{
    public int Trial { get; private set; }
    public int PerfectCount { get; private set; }
    public int CrossCount { get; private set; }
    private readonly List<object> _trials=[];
    private int _aimLosses,_cameraLosses,_switches;
    private bool _priorPad;

    private void StartDrill()
    {
        Clock=new();
        _trials.Clear();
        Trial=CrossCount=PerfectCount=0;
        Report=Toast="";
        _clock.Restart();
        _confirm=false;
        Map.Arrange(StreetPlan.Open);
        Map.SetHardware(0);
        Map.SetStore(_shop=2);
        Map.SetLighting(_light=true);
        Zoom=1;
        Switch(Page.Play);
        NextTrial();
    }
    private void NextTrial()
    {
        Match=Run.Drill(Trial,Pad);
        _aimLosses=_cameraLosses=_switches=0;
        _priorPad=Pad;
        _moving=false;
        Toast="";
        PaintWorld();
    }

    private void RecordTrial(Controls input)
    {
        var r=Match;
        if(_priorPad!=input.Pad) _switches++;
        _priorPad=input.Pad;
        if(!float.IsFinite(r.Aim.X) || r.Aim.LengthSquared()<.9f) _aimLosses++;
        if(!Map.GetViewportRect().HasPoint(Map.GetCanvasTransform()*G(r.Player))) _cameraLosses++;
        if(r.Tick<168) return;
        if(Trial>0)
        {
            PerfectCount+=r.Motion.Perfects;
            if(r.Motion.Crossed>0) CrossCount++;
        }
        _trials.Add(new {Trial,Scenario=Trial==0?"无攻击":Trial<8?"预警":"低体力",
            r.PadTicks,r.KeyboardTicks,DeviceSwitches=_switches,InvalidAimTicks=_aimLosses,
            PlayerOffscreenTicks=_cameraLosses,r.BlockedTicks,r.LongestBlock,Damage=100-r.Hp,
            r.Motion.Attempts,r.Motion.Dodges,r.Motion.Rejected,r.Motion.Crossed,r.Motion.Perfects,r.Events});
        if(Trial<10)
        {
            Trial++;
            NextTrial();
            return;
        }
        _clock.Stop();
        Switch(Page.DrillEnd);
        try
        {
            var dir=_smoke ? Path.Combine(CaptureDir,"drills"):ProjectSettings.GlobalizePath("user://drills");
            Directory.CreateDirectory(dir);
            var file=Path.Combine(dir,r.Id+".json");
            File.WriteAllText(file,JsonSerializer.Serialize(new {Version="M3",Automated=_smoke,
                PerfectCount,CrossCount,Trials=_trials},JsonOptions));
            Report="已保存演练记录  /  "+r.Id.ToString()[..8];
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {
            Report="演练记录未能写入";
            GD.PushWarning(ex.Message);
        }
    }
}
