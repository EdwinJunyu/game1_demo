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
    private string CaptureDir => Path.Combine(OS.GetExecutablePath().GetBaseDir(),"captures");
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
                GetTree().Quit(_win&&_restart&&_death&&_cancelled&&abandoned ? 0:1);
                return;
        }
        if (_frame<26 || _frame>=99 || Screen!=Page.Play) return;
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
