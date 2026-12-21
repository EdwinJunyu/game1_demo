using System;
using System.IO;
using System.Linq;
using Godot;
using Overlap.Core;
using N=System.Numerics.Vector2;

namespace Overlap;

public partial class Game
{
    private bool _smoke;
    private int _frame;
    private bool _win, _restart, _death, _cancelled;
    // 每次回归独立存档，避免截图被覆盖或把前一次的演练当成重复结果。
    private readonly string _batch="M1-smoke-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
    private string CaptureDir => Path.Combine(OS.GetExecutablePath().GetBaseDir(),"captures",_batch);
    // 走与玩家相同的事件入口。没有模拟驱动、USB 延迟或真实握持。
    private void TestDevice(Action<string> shot)
    {
        bool pad=_devices==1;
        void KeyEvent(Key key,bool down=true)=>_Input(new InputEventKey { PhysicalKeycode=key,Pressed=down });
        void Button(JoyButton key,bool down=true)=>_Input(new InputEventJoypadButton {Device=0,ButtonIndex=key,Pressed=down});
        void Axis(JoyAxis axis,float value)=>_Input(new InputEventJoypadMotion {Device=0,Axis=axis,AxisValue=value});
        if(Screen==Page.Title)
        {
            for(int i=0;i<5;i++)
                if(!pad) KeyEvent(Key.Down);
                else if(i<4) Button(JoyButton.DpadDown);
                else Axis(JoyAxis.LeftY,1);
            if(pad) Button(JoyButton.A); else KeyEvent(Key.Enter);
            // 不推进模拟，先检查并按、短按、切换菜单、暂停恢复与断连清理。
            if(pad)
            {
                Axis(JoyAxis.LeftY,0);
                Axis(JoyAxis.LeftX,1); Axis(JoyAxis.RightY,1);
                Button(JoyButton.LeftShoulder); Button(JoyButton.A);
                Button(JoyButton.RightShoulder); Button(JoyButton.RightShoulder,false);
            }
            else
            {
                KeyEvent(Key.D); KeyEvent(Key.Shift); KeyEvent(Key.F);
                KeyEvent(Key.Space); KeyEvent(Key.Space,false);
            }
            var combo=_controls.Consume(N.UnitY,false);
            var held=_controls.Consume(N.UnitY,false);
            if(combo!=new Controls(N.UnitX,N.UnitY,true,false,true,true,pad) || held!=(combo with {Dodge=false}))
            { GD.PrintErr("Short press or simultaneous input failed"); GetTree().Quit(1); return; }
            if(pad)
            {
                Button(JoyButton.Start);
                Axis(JoyAxis.LeftY,1);
                if(Screen!=Page.Pause || Selection!=1)
                { GD.PrintErr("Menu stick did not rearm"); GetTree().Quit(1); return; }
                Button(JoyButton.B);
                Button(JoyButton.LeftShoulder);
                Axis(JoyAxis.LeftX,1);
                Connection(0,false);
            }
            else KeyEvent(Key.Escape);
            if(Screen!=Page.Pause || Pad || _controls.Consume(default,false)!=default)
            { GD.PrintErr("Paused with stale input"); GetTree().Quit(1); return; }
            if(pad) Button(JoyButton.A); else KeyEvent(Key.Enter);
            if(Screen!=Page.Play || _controls.Consume(default,false)!=new Controls(default,default,false,Pad:pad))
            { GD.PrintErr("Resume leaked menu input"); GetTree().Quit(1); return; }
            GD.Print($"Input pad={pad} combo=True shortTap=True resume=True");
            if(pad)
            {
                Button(JoyButton.Start);
                Button(JoyButton.B);
                Axis(JoyAxis.LeftX,.15f);
                if(_controls.Consume(default,false).Move!=N.Zero || Screen!=Page.Play)
                { GD.PrintErr("Controller dead zone or pause failed"); GetTree().Quit(1); return; }
                Axis(JoyAxis.LeftX,1); Axis(JoyAxis.RightY,1);
            }
            else KeyEvent(Key.D);
            return;
        }
        if(Screen==Page.DrillEnd)
        {
            shot(pad?"pad-summary":"keys-summary");
            GD.Print($"Drill pad={pad} perfect={PerfectCount}/10 crossed={CrossCount}/10");
            if(PerfectCount!=10 || CrossCount!=10 || !Report.StartsWith("已保存")) { GetTree().Quit(1); return; }
            if(++_devices==2) { GetTree().Quit(0); return; }
            KeyEvent(Key.Escape);
            return;
        }
        if(Screen!=Page.Play || !Match.Drilling) { GetTree().Quit(1); return; }
        if(Trial==1 && Match.Tick==100) shot(pad?"pad-warning":"keys-warning");
        if(Trial==1 && Match.Tick==108) shot(pad?"pad-dash":"keys-dash");
        int steps=Match.Tick switch {0=>100,100=>8,_=>60};
        for(int i=0;i<steps;i++)
        {
            if(Match.Tick is 100 or 101)
            {
                if(pad) Button(JoyButton.RightShoulder,Match.Tick==100);
                else KeyEvent(Key.Space,Match.Tick==100);
            }
            var action=_controls.Consume(N.UnitY,false);
            if(action.Pad!=pad || action.Aim!=N.UnitY) { GD.PrintErr("Device / aim lost"); GetTree().Quit(1); return; }
            Advance(action);
        }
    }

    private bool _endings;
    private int _devices;
    private void TestFrame()
    {
        void Shot(string key)
        {
            Directory.CreateDirectory(CaptureDir);
            using var image=GetViewport().GetTexture().GetImage();
            image.SavePng(Path.Combine(CaptureDir,key+".png"));
        }
        void Press(Key key)=>_Input(new InputEventKey{Keycode=key,Pressed=true});
        // 只注入动作，并复用真实模拟步和 UI 逻辑。批量推进的时间不可用于真人节奏分析。
        switch (++_frame)
        {
            case 8: Shot("title"); Press(Key.Enter); break;
            case 12: Shot("street"); Press(Key.F2); break;
            case 15: Shot("closed"); Press(Key.F2); break;
            case 18: Shot("open"); Press(Key.F2); Press(Key.F6); Press(Key.F7); break;
            case 22: Press(Key.Escape); break;
            case 25: Shot("pause"); Press(Key.Escape); break;
            case 27: Shot("wave"); break;
            case 30: Shot("action"); break;
            case 46: Shot("guard"); break;
            case 96: Shot("result"); break;
            case 99:
                _win=Match.Result?.Result==Ending.Escaped && Match.Result.Score==Match.Kills && Match.Points==0;
                Press(Key.Enter);
                _restart=Match.Tick==0 && Match.Points==0 && Match.Result==null;
                // 在标准时间表上原地不动，确认死亡走同一条写盘路径。
                for(int i=0;i<7200 && Screen==Page.Play;i++)
                    Advance(new(default,N.UnitX,false));
                return;
            case 103:
                Shot("death");
                _death=Match.Result is { Result:Ending.Killed,Score:0 } && !Match.CanAbandon;
                Press(Key.Enter);
                // 仅这个 UI 用例缩短关门时间，不改正式时间表。先取消再重开确认。
                Match=new Run(1729,new Schedule("smoke",1,2,3,4));
                Match.Enemies.Add(new(new N(14,0)));
                for(int i=0;i<240;i++) Advance(new(default,N.UnitX,false));
                Press(Key.Escape);
                Activate(2);
                Activate(0);
                _cancelled=Screen==Page.Play && Match.Result==null && Match.CanAbandon;
                Press(Key.Escape);
                Activate(2);
                return;
            case 107:
                Shot("confirm");
                Activate(1);
                Advance(new(default,N.UnitX,false,_confirm));
                _confirm=false;
                return;
            case 111:
                Shot("abandon");
                bool abandoned=Match.Result is {Result:Ending.Abandoned,Score:0,Before:>0};
                GD.Print($"Smoke escaped={_win} restarted={_restart} death={_death} cancelled={_cancelled} abandoned={abandoned}");
                _endings=_win&&_restart&&_death&&_cancelled&&abandoned;
                if(!_endings) { GetTree().Quit(1); return; }
                GD.Print($"Connected pads: {Input.GetConnectedJoypads().Count}");
                Press(Key.Escape);
                break;
        }
        if(_frame>=111)
        {
            if(_frame>350) { GD.PrintErr("Drill timeout"); GetTree().Quit(1); return; }
            TestDevice(Shot);
            return;
        }
        if (_frame<26 || Screen!=Page.Play) return;
        for (int i=0;i<55 && Screen==Page.Play;i++)
        {
            if (_frame == 26) { Advance(new(default,N.UnitY,false)); continue; }
            var gate=Match.Gates[0];
            var foe=Match.Enemies.MinBy(e=>N.DistanceSquared(e.Foot,Match.Player));
            var move=gate.Contains(Match.Player)?N.Zero:gate.Center-Match.Player;
            _moving=move!=N.Zero;
            Advance(new(move,(foe?.Foot??N.Zero)-Match.Player,true));
        }
    }
}
