using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using Overlap.Core;
using V = Godot.Vector2;
using N = System.Numerics.Vector2;

namespace Overlap;

public partial class Game : Node
{
    public enum Page { Title, Play, Pause, Confirm, Result }
    public Page Screen { get; private set; }
    public Run Match = null!;
    public Street Map = null!;
    public int PlanIndex, SeedIndex, CapIndex = 2, Selection;
    public readonly int[] Caps = [200,350,500];
    public string Toast = "", Report = "";
    public bool Muted;
    public float Zoom = 1;
    private readonly Stopwatch _clock = new();
    private readonly Hud _hud = new();
    private readonly Fx _fx = new() { ZIndex=5 };
    private readonly Sounds _sounds = new();
    private int _until, _shop = 2;
    private bool _confirm, _light = true, _moving;
    private static readonly JsonSerializerOptions JsonOptions = new() {
        WriteIndented=true, Converters={new JsonStringEnumConverter()},
        Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public override void _Ready()
    {
        Map = GetNode<Street>("Street");
        var args = OS.GetCmdlineUserArgs();
        if (args.Contains("--bench") || args.Contains("--film"))
        {
            SetProcess(false);
            SetPhysicsProcess(false);
            SetProcessInput(false);
            AddChild(new Study(Map,args.Contains("--film"),args.Contains("--quick")));
            _fx.Free(); _hud.Free(); _sounds.Free();
            return;
        }
        if (GetWindow().Mode==Window.ModeEnum.Windowed)
        {
            GetWindow().Size=new Vector2I(1280,720);
            GetWindow().MoveToCenter();
        }
        Map.AddChild(_fx);
        _fx.Game = this;
        var layer = new CanvasLayer();
        AddChild(layer);
        layer.AddChild(_hud);
        _hud.Game = this;
        AddChild(_sounds);
        Engine.MaxFps = 120;
        _smoke = OS.GetCmdlineUserArgs().Contains("--smoke");
        if (_smoke) Muted=true;
        Switch(Page.Title);
    }

    private void Switch(Page page)
    {
        Screen = page;
        Selection = 0;
        Input.MouseMode = page == Page.Play ? Input.MouseModeEnum.Hidden : Input.MouseModeEnum.Visible;
        Map.Visible = page != Page.Title;
    }

    public void Begin()
    {
        Match = new(Run.Seeds[SeedIndex],Schedule.All[PlanIndex],Caps[CapIndex]);
        _confirm = _moving = false;
        Zoom = 1;
        _light = true;
        _shop = 2;
        Map.SetLighting(true);
        Map.SetStore(2);
        Switch(Page.Play);
        Toast = Report = "";
        _clock.Restart();
        Sound(1);
        PaintWorld();
    }

    public static V G(N v) => new(v.X,v.Y);
    private static N Num(V v) => new(v.X,v.Y);
    public void Sound(int id) { if (!Muted) _sounds.Cue(id); }
    public void Message(string value)
    {
        Toast = value;
        _until = Match.Tick + 120;
    }

    public override void _Notification(int what)
    {
        if (!_smoke && what == NotificationApplicationFocusOut && Screen is Page.Play or Page.Confirm)
        {
            _confirm = false;
            Switch(Page.Pause);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_smoke || Screen != Page.Play) return;
        int Axis(Key pos, Key neg) => (Input.IsPhysicalKeyPressed(pos)?1:0) - (Input.IsPhysicalKeyPressed(neg)?1:0);
        var move = new N(Axis(Key.D,Key.A),Axis(Key.S,Key.W));
        _moving = move != N.Zero;
        // 通过当前画布的逆变换取得鼠标世界位置，枪口与伤害使用同一瞄准向量。
        var cursor = Num(Map.GetGlobalMousePosition());
        var origin = Match.Player - new N(0,12);
        Advance(new(move,cursor-origin,Input.IsPhysicalKeyPressed(Key.F),_confirm));
        _confirm = false;
    }

    private void Advance(Controls input)
    {
        var r = Match;
        int hp = r.Hp, kills = r.Kills;
        bool locked = r.Locked != null, stranded = r.Stranded;
        r.Step(input,_clock.Elapsed.TotalSeconds);
        if (r.Tick >= _until) Toast = "";
        if (r.Hp < hp) { Sound(3); if(r.Gates.Any(g=>g.Charge>0)) Message("受击中断  ·  继续按住 F"); }
        else if (r.Kills > kills) Sound(2);
        else if (r.Tick % 8 == 1) Sound(0);
        if (r.Locked != null && !locked) { Sound(1); Message("通道已锁定  ·  留在光圈内"); }
        if (r.Stranded && !stranded) Sound(3);
        if (r.Result == null) return;
        _clock.Stop();
        Switch(Page.Result);
        Sound(r.Result.Result == Ending.Escaped ? 1 : 3);
        Save();
        PaintWorld();
    }

    private void Save()
    {
        var r = Match;
        try
        {
            string directory = _smoke ? CaptureDir : ProjectSettings.GlobalizePath("user://runs");
            Directory.CreateDirectory(directory);
            // 每局一份独立文件。只写本地，重复写入不会覆盖已存在的结算。
            string path = Path.Combine(directory,r.Id + ".json");
            var bytes = JsonSerializer.SerializeToUtf8Bytes(new {
                Version="M0-v0.10", TickRate=Run.Hz, r.Seed, r.Plan, r.Cap,
                r.Result, r.Events, r.Hp, r.Pending,
                FirstBored=r.Events.Find(e=>e.Event=="首次无聊"),
                FirstExitIntent=r.Events.Find(e=>e.Event=="首次想撤"),
                Missing="null 表示未观察到，WallSeconds 含暂停",
                Gates=r.Gates.Select(g=>new{g.Name,g.Center.X,g.Center.Y,g.Deadline})
            },JsonOptions);
            using var stream = new FileStream(path,FileMode.CreateNew,System.IO.FileAccess.Write);
            stream.Write(bytes);
            Report = "已保存本局记录  /  " + r.Id.ToString()[..8];
        }
        catch (Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {
            Report="记录写入失败，结算仍有效";
            GD.PushWarning(ex.Message);
        }
    }

    public override void _Process(double delta)
    {
        if (_smoke) TestFrame();
        if (Screen==Page.Play) PaintWorld();
        _hud.QueueRedraw();
    }

    private void PaintWorld()
    {
        float t = Match.Tick / 60f;
        Map.Follow(G(Match.Player),G(Match.Aim),t,_moving,Zoom);
        for (int i=0;i<Match.Enemies.Count;i++)
        {
            var e=Match.Enemies[i];
            Map.Actor(i,G(e.Foot),Match.Tick/11+i,e.Hunter,e.Flash>0);
        }
        Map.EndActors(Match.Enemies.Count);
        _fx.QueueRedraw();
    }

    public int Choices => Screen switch {
        Page.Title=>6, Page.Pause=>Match.CanAbandon ? 3 : 2, Page.Play=>0, _=>2
    };
    public void Activate(int row,int step=1)
    {
        if (row < 0 || row >= Choices) return;
        Selection=row;
        Sound(4);
        switch (Screen)
        {
            case Page.Title:
                if(row==0) Begin();
                if(row==1) PlanIndex=(PlanIndex+3+step)%3;
                if(row==2) SeedIndex=(SeedIndex+5+step)%5;
                if(row==3) CapIndex=(CapIndex+3+step)%3;
                if(row==4) Muted=!Muted;
                if(row==5) GetTree().Quit();
                break;
            case Page.Pause:
                if (row==0) Switch(Page.Play);
                if (row==1) Muted=!Muted;
                if (row==2 && Match.CanAbandon) Switch(Page.Confirm);
                break;
            case Page.Confirm:
                // 确认提交到下一个模拟步，优先处理同帧致命攻击。
                _confirm = row==1 && Match.CanAbandon;
                Switch(Page.Play);
                break;
            case Page.Result:
                if(row==0) Begin();
                else Switch(Page.Title);
                break;
        }
    }

    public override void _Input(InputEvent ev)
    {
        if (ev is InputEventMouseMotion m && Choices>0)
        {
            int i = _hud.Row(m.Position);
            if(i>=0) Selection=i;
        }
        if(ev is InputEventMouseButton { Pressed:true } b)
        {
            if (b.ButtonIndex==MouseButton.Left) Activate(_hud.Row(b.Position));
            if (Screen==Page.Play && b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
                Zoom=Mathf.Clamp(Zoom+(b.ButtonIndex==MouseButton.WheelUp?.1f:-.1f),.8f,1.2f);
        }
        if (ev is not InputEventKey {Pressed:true,Echo:false} key) return;
        Key k=key.Keycode;
        if (k==Key.F11)
        {
            GetWindow().Mode=GetWindow().Mode==Window.ModeEnum.Fullscreen ? Window.ModeEnum.Windowed : Window.ModeEnum.Fullscreen;
            return;
        }
        if(k==Key.Escape)
        {
            if(Screen is Page.Pause or Page.Confirm) Switch(Page.Play);
            else if(Screen==Page.Play) Switch(Page.Pause);
            else if(Screen==Page.Result) Switch(Page.Title);
            return;
        }
        if (Choices>0)
        {
            if(k==Key.Down || k==Key.Up) Selection=(Selection+Choices+(k==Key.Up?-1:1))%Choices;
            if(k==Key.Enter || k==Key.Space || (Screen==Page.Title && Selection is >=1 and <=3 && k is Key.Left or Key.Right))
                Activate(Selection,k==Key.Left?-1:1);
            return;
        }
        if(k==Key.F6 || k==Key.F7)
        {
            Match.Mark(k==Key.F6);
            Message(k==Key.F6?"已记录首次无聊":"已记录首次想撤");
        }
        if(k==Key.F2)
        {
            if(!Match.SetStore((_shop+1)%3)) { Message("门口有人，暂时无法关门"); return; }
            Map.SetStore(_shop=(_shop+1)%3);
            Message(new[]{"关门","营业","里东京投影"}[_shop]);
            Sound(5+_shop);
        }
        if(k==Key.F3)
        {
            Map.SetLighting(_light=!_light);
            Message(_light?"灯影与淡化开启":"灯影与淡化关闭");
        }
    }
}
