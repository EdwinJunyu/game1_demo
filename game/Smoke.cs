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
                bool win=Match.Result?.Result==Ending.Escaped;
                Press(Key.Enter);
                bool restarted=Match.Tick==0 && Match.Points==0 && Match.Result==null;
                GD.Print($"Smoke escaped={win} restarted={restarted}");
                GetTree().Quit(win&&restarted ? 0:1);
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
