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
    private int _frame=-102;
    // 用真实事件检查入口、慢速面板与升级。仅在这段预检注入经验和能量。
    private bool MenuSmoke(Action<string> shot,Action<Key> press)
    {
        void Button(JoyButton button)=>_Input(new InputEventJoypadButton {ButtonIndex=button,Pressed=true});
        switch(_frame)
        {
            case -99: press(Key.F8);break;
            case -96:
                shot("lab");
                _sounds.ExportSamples(CaptureDir);
                press(Key.Backspace);
                if(TestSeconds!=30) return false;
                Activate(0);
                if(Screen!=Page.Lab) return false;
                Activate(0);Activate(11);
                if(!LabActive || Match.Plan.Last!=120 || Match.Conductor?.Windup<=0) return false;
                break;
            case -92:
                shot("captain");
                press(Key.F8);Activate(10);
                break;
            case -89:
                shot("wave-types");
                press(Key.F8);Activate(12);
                if(!Match.Enemies.Any(e=>e.Role==Role.World)) return false;
                press(Key.F8);Activate(6);
                if(!Match.Overlap || Match.Enemies.Any(e=>e.Role==Role.World)) return false;
                press(Key.F8);Activate(20);press(Key.F8);Activate(8);
                if(Match.Locked==null || !Match.Locked.Closed) return false;
                break;
            case -86:
                shot("overtime");
                press(Key.F8);Activate(21);
                if(Match.Result?.Result!=Ending.Escaped || Current.Active!=null || Home.Settled.Count!=0) return false;
                Activate(0);press(Key.F8);Activate(22);
                if(Match.Result?.Result!=Ending.Killed) return false;
                Activate(2);
                if(LabActive || Screen!=Page.Title || File.Exists(BookPath)) return false;
                GD.Print("M5 lab=True overtime=True isolated=True");
                break;
            case -82: press(Key.F8);Activate(28);break;
            case -79:
                shot("forge");
                Advance(new(default,default,true));
                if(!Match.Serviced) return false;
                press(Key.Tab);press(Key.Escape);Activate(2);
                if(Screen!=Page.Overlay || Clock.Top!=Core.Panel.Bag) return false;
                press(Key.Tab);
                press(Key.F8);Activate(27);
                break;
            case -54:
                // 单独的风险预览场景，不写入基地或结算。额定负重旁有 5 秒稀有点。
                Begin();
                Match=new Run(1729,new Schedule("risk",1,2,12,38),combat:false,kit:new(Character,Skill));
                Match.Gates[0].Known=Match.Gates[1].Known=true;
                Match.Bag.Add(0,68);
                Match.Sites.Add(new(new N(-28,0),2,1,Source.Relic));
                PaintWorld();
                break;
            case -51:
                shot("risk");
                press(Key.Tab);Activate(5);
                if(Clock.Top!=Core.Panel.Filter || Clock.Rate!=7) return false;
                Activate(1);
                break;
            case -48:
                shot("filter");
                Activate(6);Activate(0);press(Key.Backspace);
                if(Match.Bag.Safe[0]!=1 || Match.Bag.Weight!=69 || Match.Filter.Limit!=40) return false;
                press(Key.Tab);
                Switch(Page.Title);
                break;
            case -33: press(Key.Enter);press(Key.Right);break;
            case -30: shot("equip");press(Key.Down);press(Key.Right);press(Key.Down);press(Key.Enter);break;
            case -27:
                if(Match.Kit!=new Loadout(Hero.Prism,Technique.Pulse)) return false;
                press(Key.Tab);
                break;
            case -24:
                shot("bag");
                if(Clock.Rate!=7) return false;
                press(Key.Escape);
                if(Clock.Rate!=0) return false;
                press(Key.Escape);
                if(Clock.Rate!=7) return false;
                press(Key.Tab);
                if(Clock.Rate!=10) return false;
                Button(JoyButton.Back);
                break;
            case -21:
                shot("map");
                if(Clock.Top!=Core.Panel.Map) return false;
                Button(JoyButton.Start);
                if(Screen!=Page.Pause) return false;
                Button(JoyButton.Start); Button(JoyButton.B);
                Match.Reward(100);
                Advance(default);
                break;
            case -18: shot("upgrade");press(Key.Enter);Advance(default);break;
            case -15: shot("evolve");press(Key.Down);press(Key.Enter);Advance(default);break;
            case -12: press(Key.Enter);Advance(default);press(Key.Enter);press(Key.B);break;
            case -9:
                shot("shop"); press(Key.Down);press(Key.Enter);press(Key.B);
                if(Match.BellForm!=Branch.Return || Match.ESlot!=Support.Shock || Screen!=Page.Play) return false;
                Match.Motion.Gain(100);
                foreach(var axis in new[]{JoyAxis.TriggerLeft,JoyAxis.TriggerRight})
                    _Input(new InputEventJoypadMotion{Axis=axis,AxisValue=1});
                Button(JoyButton.Y);Button(JoyButton.X);
                var action=_controls.Consume(default,false);
                if(!action.Q || !action.E || !action.R || !action.Heal || _controls.Consume(default,false).Q) return false;
                Advance(action);
                if(Match.QReady==0 || Match.EReady==0 || Match.RReady==0) return false;
                break;
            case -6:
                shot("burst");
                press(Key.Q);press(Key.E);press(Key.R);press(Key.Key1);
                var keys=_controls.Consume(default,false);
                if(!keys.Q || !keys.E || !keys.R || !keys.Heal) return false;
                Character=Hero.Ember;Skill=Technique.Blink;
                Switch(Page.Title);
                GD.Print("M4 menus=True rates=True casting=True evolution=True");
                break;
        }
        return true;
    }
    private bool _win, _restart, _death, _cancelled;
    // 每次回归独立存档，避免截图被覆盖或把前一次的演练当成重复结果。
    private readonly string _batch="M5-smoke-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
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
        if(++_frame<=0)
        {
            if(!MenuSmoke(Shot,k=>Press(k))) { GD.PrintErr($"Menu smoke failed {_frame} {Screen}"); GetTree().Quit(1); }
            return;
        }
        switch (_frame)
        {
            case 8: Shot("title"); Press(Key.Enter); Activate(2); break;
            case 12: Shot("closed"); Press(Key.F2); break;
            case 15: Shot("open"); Press(Key.F2); break;
            case 18: Shot("street"); Press(Key.F2); Press(Key.F6); Press(Key.F7); break;
            case 22: Press(Key.Escape); break;
            case 25: Shot("pause"); Press(Key.Escape); break;
            case 27: Shot("wave"); break;
            case 30: Shot("action"); break;
            case 46: Shot("guard"); break;
            case 96: Shot("result"); break;
            case 97: Activate(1);break;
            case 99:
                Shot("details");Press(Key.Escape);
                _win=Match.Result?.Result==Ending.Escaped && Match.Result.Score==Match.Manifest?.Before && Match.Result.Score>0 && Home.Settled.Count==1;
                Press(Key.Enter);
                _restart=Match.Tick==0 && Match.Points==0 && Match.Result==null;
                // 在标准时间表上原地不动，确认死亡走同一条写盘路径。
                for(int i=0;i<7200 && Screen==Page.Play;i++)
                    Advance(new(default,N.UnitX,false));
                return;
            case 103:
                Shot("death");
                _death=Match.Result?.Result==Ending.Killed && Match.Result.Score==Match.Protected && Home.Condition.All(v=>v==90) && !Match.CanAbandon;
                Switch(Page.Play);
                // 仅这个 UI 用例缩短关门时间，不改正式时间表。先取消再重开确认。
                Match=new Run(1729,new Schedule("smoke",1,2,3,4),kit:new(Character,Skill),depot:Home);
                if(!SaveRun()) { GetTree().Quit(1);return; }
                Array.Fill(Match.Regional,Pack.RegionLimit);
                Match.Bag.Add(0,9); Match.Bag.Add(0,3,true);Match.Bag.Add(2,1);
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
                bool abandoned=Match.Result is {Result:Ending.Abandoned,Before:20,Score:7} && Match.Result.Score==Match.Protected && Home.Settled.Count==3 && Home.Condition.All(v=>v==80);
                GD.Print($"Smoke escaped={_win} restarted={_restart} death={_death} cancelled={_cancelled} abandoned={abandoned}");
                _endings=_win&&_restart&&_death&&_cancelled&&abandoned;
                if(!_endings) { GetTree().Quit(1); return; }
                GD.Print($"Connected pads: {Input.GetConnectedJoypads().Count}");
                Activate(2);
                break;
            case 114:
                Shot("base");
                Activate(1);
                if(Home.RepairSpent!=100 || Home.Condition.Any(v=>v!=100)) { GetTree().Quit(1); return; }
                GD.Print("M4 ledger=True wear=True repair=True");
                Activate(2);
                return;
            case 116: Shot("board");Selection=6;return;
            case 117:
                Shot("forge-shut");
                Activate(0);
                Activate(3);
                Activate(6);
                break;
            case 119:
                Shot("hardware");
                Press(Key.Escape);
                Activate(4);
                if(!Current.Staffed || Current.Pin!=1 || Current.Active!=null) { GetTree().Quit(1);return; }
                return;
            case 120:
                Shot("lit");
                Activate(0);Activate(0);Activate(2);
                for(int i=0;i<14;i++) Advance(new(-N.UnitY,default,false));
                Press(Key.Escape);Activate(2);
                return;
            case 123:
                Shot("slots");
                if(Screen!=Page.Slots || Current.Select(Hero.Ember) || Current.Sell(0)) { GetTree().Quit(1);return; }
                Activate(1);
                if(Home.Settled.Count!=0 || Current.Complete(0)) { GetTree().Quit(1);return; }
                Activate(5);Activate(0);
                if(Screen!=Page.Pause || Match.Tick!=14 || Match.Kit?.Hero!=Hero.Prism || !Match.Projection)
                    { GetTree().Quit(1);return; }
                Press(Key.Escape);
                return;
            case 126:
                Shot("projection");
                foreach(var exit in Match.Gates) exit.Known=true;
                return;
            case 129:
                Shot("detour");
                Advance(new(default,default,true));
                Press(Key.Escape);Activate(2);Activate(0);Press(Key.Escape);
                Advance(new(default,default,true));
                if(!Match.Supplied || Match.Motion.Energy!=50 || Match.Events.Count(e=>e.Event=="K01 投影补给")!=1)
                    { GetTree().Quit(1);return; }
                GD.Print("M4 slots=True resume=True projects=True supply=True");
                Press(Key.Escape);Activate(2);Press(Key.Escape);
                break;
        }
        if(_frame is >=111 and <129) return;
        if(_frame>=129)
        {
            if(_frame>350) { GD.PrintErr("Drill timeout"); GetTree().Quit(1); return; }
            TestDevice(Shot);
            return;
        }
        if (_frame<26 || Screen!=Page.Play) return;
        for (int i=0;i<55 && Screen==Page.Play;i++)
        {
            if (_frame == 26) { Advance(new(default,N.UnitY,false)); continue; }
            if(Match.Tick<185)
            {
                Advance(new(Match.Tick<88?N.UnitX:N.Zero,N.UnitY,true));
                continue;
            }
            var gate=Match.Gates[0];
            var foe=Match.Enemies.MinBy(e=>N.DistanceSquared(e.Foot,Match.Player));
            var move=gate.Contains(Match.Player)?N.Zero:gate.Center-Match.Player;
            _moving=move!=N.Zero;
            Advance(new(move,(foe?.Foot??N.Zero)-Match.Player,true));
            if(Screen==Page.Overlay) Activate(0);
        }
    }
}
