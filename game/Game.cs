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
    public enum Page { Title, Play, Pause, Confirm, Result, DrillEnd, Equip, Overlay, Base, Details, Slots, Board, Trade, Lab }
    public Page Screen { get; private set; }
    public Run Match = null!;
    public Street Map = null!;
    public int PlanIndex, SeedIndex, CapIndex = 2, Selection;
    public readonly int[] Caps = [200,350,500];
    public string Toast = "", Report = "";
    public bool Muted;
    private readonly PlayerInput _controls=new();
    public bool Pad=>_controls.Pad;
    public float Zoom = 1;
    private readonly Stopwatch _clock = new();
    private readonly Hud _hud = new();
    private readonly Fx _fx = new() { ZIndex=5 };
    private readonly Sounds _sounds = new();
    private int _until, _shop = 2;
    private bool _confirm, _light = true, _moving, _connected;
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
        bool layers=args.Contains("--m1-layers");
        bool slice=args.Contains("--m5-bench");
        bool bench=slice || layers || args.Contains("--m1-bench");
        if (!bench && GetWindow().Mode==Window.ModeEnum.Windowed)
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
        if (_smoke) { Muted=true;GD.Print($"M5 ChineseVoice={_sounds.HasVoice}"); }
        if(bench)
        {
            SetProcessInput(false);
            _bench=new Bench(this,layers,args.Contains("--quick"),slice);
            Switch(Page.Play);
            return;
        }
        Input.JoyConnectionChanged+=Connection;
        _connected=true;
        GetTree().AutoAcceptQuit=false;
        Ledger();
        SlotIndex=Book.LastSlot;
        SeedIndex=Current.NextSeed;
        Switch(Page.Title);
    }

    public override void _ExitTree()
    {
        if(_connected) Input.JoyConnectionChanged-=Connection;
    }

    private void Connection(long id,bool connected)
    {
        if(connected || !Pad || _controls.Device!=id) return;
        _controls.Disconnect();
        if(Screen is Page.Play or Page.Confirm or Page.Overlay)
        {
            _confirm=false;
            PauseGame();
        }
    }

    private void Switch(Page page)
    {
        _controls.Clear();
        Screen = page;
        if(page is Page.Title or Page.Pause or Page.Result or Page.Lab) _sounds.Silence();
        Selection = 0;
        Input.MouseMode = page == Page.Play ? Input.MouseModeEnum.Hidden : Input.MouseModeEnum.Visible;
        Map.Visible = page is not (Page.Title or Page.Equip or Page.Base or Page.Slots or Page.Board or Page.Trade or Page.Lab);
    }

    public void Begin()
    {
        if(!Ledger()) return;
        if(Current.Active!=null) { EnterSlot(SlotIndex);return; }
        if(Home.Broken) { Switch(Page.Base);return; }
        Match=new(Run.Seeds[SeedIndex],Schedule.All[PlanIndex],Caps[CapIndex],pad:Pad,kit:new(Character,Skill),slot:Current);
        if((!_smoke || _frame>0) && !Ledger(change:s=>{s.Select(Character);s.Suspend(Match);}))
        {
            Switch(Page.Slots);
            return;
        }
        StartSession(0);
    }

    private void StartSession(int fraction)
    {
        _menuStats.Clear();
        _openAt.Clear();
        Clock=new(){Fraction=fraction};
        _sounds.Silence();
        _elapsed=Match.WallSeconds;
        _confirm = _moving = false;
        Zoom = 1;
        _light = true;
        _shop = Match.Projection?2:0;
        Map.Arrange(Match.City);
        Map.SetHardware(Match.Forge?2:0);
        Map.SetLighting(true);
        Map.SetStore(_shop);
        Switch(Page.Play);
        Toast = Report = "";
        _clock.Restart();
        Sound(1);
        PaintWorld();
    }

    public static V G(N v) => new(v.X,v.Y);
    private static N Num(V v) => new(v.X,v.Y);
    public string Broadcast=>_sounds.Caption;
    public void Sound(int id) { if (!Muted) _sounds.Cue(id); }
    public void Message(string value)
    {
        Toast = value;
        _until = Match.Tick + 120;
    }

    public override void _Notification(int what)
    {
        if(what==NotificationWMCloseRequest && _connected && !_smoke)
        {
            if(LabActive) { GetTree().Quit();return; }
            if(PendingCargo!=null && !Ledger()) return;
            if(Screen is Page.Play or Page.Overlay or Page.Confirm or Page.Pause && !Match.Drilling && !SaveRun())
            {
                PauseGame();
                return;
            }
            GetTree().Quit();
            return;
        }
        if (_bench==null && !_smoke && what == NotificationApplicationFocusOut && Screen is Page.Play or Page.Confirm or Page.Overlay)
        {
            _confirm = false;
            PauseGame();
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_bench!=null) { _bench.Physics(); return; }
        if (_smoke || Screen is not (Page.Play or Page.Overlay) || !Clock.Pulse()) return;
        if(Screen==Page.Overlay)
        {
            _moving=false;
            Advance(new(default,Match.Aim,false,Pad:Pad));
            return;
        }

        // 通过当前画布的逆变换取得鼠标世界位置，枪口与伤害使用同一瞄准向量。
        var cursor = Num(Map.GetGlobalMousePosition());
        var origin = Match.Player - new N(0,12);
        var action=_controls.Consume(cursor-origin,_confirm);
        _moving = action.Move!=N.Zero;
        Advance(action);
        _confirm = false;
    }

    private void Advance(Controls input)
    {
        var r = Match;
        int hp = r.Hp, kills = r.Kills;
        bool locked = r.Locked != null, stranded = r.Stranded;
        int rejected=r.Motion.Rejected;
        r.Step(input,_elapsed+_clock.Elapsed.TotalSeconds);
        if(r.FeedbackTick==r.Tick) { Message(r.Feedback);if(r.Feedback.StartsWith("五金店")) Sound(7); }
        if(r.Kit!=null && (r.QReady-r.Tick is 150 or 180 or 210 or 240 && input.Q || r.EReady-r.Tick==360)) Sound(8);
        if(r.RReady-r.Tick==480) Sound(9);
        if(r.Motion.Rejected!=rejected)
            Message(r.Motion.Cooldown>0?"闪避冷却中":"体力不足  ·  暂停冲刺");
        if(r.Motion.Ticks==Mobility.Duration) Sound(8);
        if(r.Motion.LastPerfect==r.Tick) Sound(9);
        if (r.Tick >= _until) Toast = "";
        if (r.Hp < hp) { Sound(3); if(r.Gates.Any(g=>g.Charge>0)) Message(Pad?"受击中断  ·  继续按住 A":"受击中断  ·  继续按住 F"); }
        else if (r.Kills > kills) Sound(2);
        else if (r.Kit==null?r.Tick%8==1:r.Effects.Exists(b=>b.Tick==r.Tick && !b.Hit)) Sound(0);
        if (r.Locked != null && !locked) { Sound(1); Message("通道已锁定  ·  留在光圈内"); }
        if (r.Stranded && !stranded) Sound(3);
        if(r.Kit!=null && r.Tick==r.Plan.Warning*Run.Hz)
        {
            Sound(5);
            Message("广播  /  影怪正追踪锚点信号");
        }
        if(r.Drilling) { RecordTrial(input); return; }
        if(_bench!=null) { if(r.Offer()) r.Choose(0);return; }
        if(r.Kit!=null && r.Result==null) _sounds.UpdateBroadcast(r,Muted);
        if (r.Result == null)
        {
            if(r.Offer()) { Open(r.Evolving?Core.Panel.Evolution:Core.Panel.Upgrade); Sound(1); }
            if(!LabActive && !_smoke && r.Tick%(30*Run.Hz)==0 && !SaveRun()) PauseGame();
            return;
        }
        _clock.Stop();
        foreach(var panel in _openAt.Keys.ToArray()) CloseTimer(panel);
        _after.Restart();
        Switch(Page.Result);
        if(LabActive) { Report="测试局  /  未计入存档";PaintWorld();return; }
        PendingCargo=r.Manifest;
        Ledger(false);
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
                Version="M5-v0.10", SlotIndex, Goal=Current.Pin, r.Projection, r.Supplied, r.Manifest, r.Acquired, r.Distance, r.Regional, r.GatherStarts, r.GatherTicks, r.GatherSeconds, Panels=_menuStats, Economy=Pack.Version, r.Kit, r.ESlot, r.Build, r.Level, r.Gold, r.Refreshes,
                r.Strikes, r.Bag, Automated=_smoke, TickRate=Run.Hz, r.Seed, r.Plan, r.Cap,
                r.Result, r.Events, r.Hp, r.Pending, r.KeyboardTicks, r.PadTicks, r.BlockedTicks, r.LongestBlock,
                Actions=new {r.Motion.Attempts,r.Motion.Dodges,r.Motion.Crossed,r.Motion.Perfects,
                             r.Motion.Rejected,r.Motion.SprintTicks,r.Motion.Stamina,r.Motion.Energy},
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
        _bench?.Process();
        if(_bench==null)
        {
            _sounds.Ambient(!Muted && Screen is Page.Title or Page.Base or Page.Board or Page.Trade or Page.Slots or Page.Equip);
            if(Muted && _sounds.HasVoice && DisplayServer.TtsIsSpeaking()) _sounds.Silence();
        }
        if (_smoke) TestFrame();
        if (Screen is Page.Play or Page.Overlay) PaintWorld();
        _hud.QueueRedraw();
    }

    private void PaintWorld()
    {
        float t = Match.Tick / 60f;
        var offset=_bench==null?Vector2.Zero:G(Core.Trial.Camera(Match.Tick)-Match.Player);
        Map.Follow(G(Match.Player),G(Match.Aim),t,_moving,Zoom,offset);
        for (int i=0;i<Match.Enemies.Count;i++)
        {
            var e=Match.Enemies[i];
            Map.Actor(i,G(e.Foot),Match.Tick/11+i,e.Hunter,e.Flash>0,e.Role);
        }
        Map.EndActors(Match.Enemies.Count);
        Map.ShowDodge(Match.Motion.Dodging,Match.Kit?.Hero==Hero.Prism);
        _fx.QueueRedraw();
    }

    public int Choices => Screen switch {
        Page.Lab=>29, Page.Title=>9, Page.Base or Page.Trade=>6, Page.Slots=>4, Page.Board=>Slot.Board.Length*2+1, Page.Result=>3, Page.Details=>1, Page.Equip=>4, Page.Overlay=>PanelRows, Page.Pause=>Match.CanAbandon && !Match.Drilling ? 4 : 3, Page.Play=>0, _=>2
    };
    public void Activate(int row,int step=1)
    {
        if (row < 0 || row >= Choices) return;
        Selection=row;
        Sound(4);
        switch (Screen)
        {
            case Page.Lab: LabAction(row,step);break;
            case Page.Equip:
                if(row==0) Character=Character==Hero.Ember?Hero.Prism:Hero.Ember;
                if(row==1) Skill=Skill==Technique.Blink?Technique.Pulse:Technique.Blink;
                if(row==2) Begin();
                if(row==3) Switch(Page.Title);
                break;
            case Page.Overlay: SelectPanel(row); break;
            case Page.Title:
                if(row==0) EnterSlot(SlotIndex,true);
                if(row==1) PlanIndex=(PlanIndex+3+step)%3;
                if(row==2) SeedIndex=(SeedIndex+5+step)%5;
                if(row==3) CapIndex=(CapIndex+3+step)%3;
                if(row==4) Muted=!Muted;
                if(row==5) StartDrill();
                if(row==6 && Ledger()) { Switch(Page.Slots);Selection=SlotIndex; }
                if(row==7) GetTree().Quit();
                if(row==8) Switch(Page.Lab);
                break;
            case Page.Pause:
                if (row==0) Resume();
                if (row==1) Muted=!Muted;
                if (row==2 && Match.Drilling) Switch(Page.Title);
                else if (row==2 && Match.CanAbandon) Switch(Page.Confirm);
                else if(row>=2 && LabActive)
                {
                    // 从背包或升级页进入暂停时先回到原面板，避免留下冻结的时钟。
                    Clock.Back();
                    if(Clock.Top==null) Switch(Page.Lab);else Switch(Page.Overlay);
                }
                else if(row>=2) SaveAndLeave();
                break;
            case Page.Confirm:
                // 确认提交到下一个模拟步，优先处理同帧致命攻击。
                _confirm = row==1 && Match.CanAbandon;
                if(_confirm) { Clock=new(); Switch(Page.Play); } else Resume();
                break;
            case Page.DrillEnd:
                if(row==0) StartDrill(); else Switch(Page.Title);
                break;
            case Page.Result:
                if(LabActive && row==0) NewTest();
                else if(LabActive && row==2) LeaveLab();
                else if(row==0) Begin();
                else if(row==1) Switch(Page.Details);
                else ReturnHome();
                break;
            case Page.Details: Switch(Page.Result); break;
            case Page.Base: BaseAction(row);break;
            case Page.Board: ProjectAction(row);break;
            case Page.Trade: SellAction(row);break;
            case Page.Slots:
                if(row==3) Switch(Page.Title); else EnterSlot(row);
                break;
        }
    }

    public override void _Input(InputEvent ev)
    {
        Key k=_controls.Read(ev,Screen==Page.Play);
        // 后台自动回归由脚本驱动，忽略系统生成的鼠标悬停，以免改动键盘选项。
        if (!_smoke && ev is InputEventMouseMotion m && Choices>0)
        {
            int i = _hud.Row(m.Position);
            if(i>=0) Selection=i;
        }
        if(ev is InputEventMouseButton { Pressed:true } b)
        {
            if(Screen==Page.Lab && _hud.Row(b.Position)==0 &&
               b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown or MouseButton.Left)
            {
                bool previous=b.ButtonIndex==MouseButton.WheelDown ||
                    b.ButtonIndex==MouseButton.Left && b.Position.X<340;
                Activate(0,previous?-1:1);
                return;
            }
            if (b.ButtonIndex==MouseButton.Left) Activate(_hud.Row(b.Position));
            if (Screen==Page.Play && b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
                Zoom=Mathf.Clamp(Zoom+(b.ButtonIndex==MouseButton.WheelUp?.1f:-.1f),.8f,1.2f);
        }
        if(k==Key.None) return;
        if (k==Key.F11)
        {
            GetWindow().Mode=GetWindow().Mode==Window.ModeEnum.Fullscreen ? Window.ModeEnum.Windowed : Window.ModeEnum.Fullscreen;
            return;
        }
        if(k==Key.F10)
        {
            if(Screen==Page.Overlay) { PauseGame(); return; }
            if(Screen!=Page.Pause && Screen!=Page.Confirm) return;
            k=Key.Escape;
        }
        if(Screen==Page.Lab)
        {
            if(k is Key.F8 or Key.Escape) { if(LabActive) Switch(Page.Play);else LeaveLab();return; }
            if(k==Key.Backspace && Selection==0) { Activate(0,-1);return; }
            if(k is Key.Left or Key.Right or Key.Up or Key.Down)
            {
                if(k==Key.Up) Selection=Selection>=4?Selection-4:Selection==0?28:Selection+24;
                else if(k==Key.Down) Selection=Selection<25?Selection+4:Selection%4;
                else Selection=(Selection+29+(k==Key.Left?-1:1))%29;
                return;
            }
        }
        if(k==Key.F8 && (Screen==Page.Title || LabActive && Screen==Page.Play))
        { Switch(Page.Lab);return; }
        if(MenuKey(k)) return;
        if(k==Key.Escape)
        {
            if(Screen is Page.Pause or Page.Confirm) Resume();
            else if(Screen==Page.Play) PauseGame();
            else if(Screen==Page.Result && LabActive) LeaveLab();
            else if(Screen==Page.Details) Switch(Page.Result);
            else if(Screen is Page.Board or Page.Trade) ReturnHome();
            else if(Screen is Page.Result && PendingCargo!=null) ReturnHome();
            else if(Screen is Page.Base or Page.Slots or Page.Result or Page.DrillEnd) Switch(Page.Title);
            return;
        }
        if (Choices>0)
        {
            if(k==Key.Down || k==Key.Up) Selection=(Selection+Choices+(k==Key.Up?-1:1))%Choices;
            if(k==Key.Enter || k==Key.Space || ((Screen==Page.Title && Selection is >=1 and <=3 || Screen==Page.Equip && Selection<2) && k is Key.Left or Key.Right))
                Activate(Selection,k==Key.Left?-1:1);
            return;
        }
        if(Match.Drilling) return;
        if(k==Key.G) { Match.DirectSafe=!Match.DirectSafe; Message(Match.DirectSafe?"手选送入安全区":"手选送入普通区"); }
        if(k==Key.F6 || k==Key.F7)
        {
            Match.Mark(k==Key.F6);
            Message(k==Key.F6?"已记录首次无聊":"已记录首次想撤");
        }
        if(_smoke && k==Key.F2)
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
