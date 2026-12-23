using Godot;
using Overlap.Core;
using System;
using System.Linq;
using static Overlap.Game;
using V=Godot.Vector2;
using N=System.Numerics.Vector2;
namespace Overlap;

public partial class Hud : Control
{
    public Game Game=null!;
    private readonly SystemFont _font=new(){FontNames=["Microsoft YaHei UI","Microsoft YaHei","Noto Sans CJK SC","SimHei"],FontWeight=600};
    private readonly SystemFont _heavy=new(){FontNames=["Microsoft YaHei UI","Microsoft YaHei","Noto Sans CJK SC","SimHei"],FontWeight=900};
    private readonly Color _ink=new("080e22"), _teal=new("6cf8de"), _red=new("ff677c"),
        _amber=new("ffd05b"), _white=new("f4f6fc"), _sub=new("abbdd6"), _plate=new("090f24ed");
    private Texture2D _dusk=null!;
    private static string TimeText(int seconds)=>$"{seconds/60:00}:{seconds%60:00}";
    private static string Left(int ticks)=>TimeText(Math.Max(0,(ticks+59)/60));
    public override void _Ready()
    {
        _dusk=GD.Load<Texture2D>("res://art/dusk.png");
        Size=new(1920,1080);
        MouseFilter=MouseFilterEnum.Ignore;
    }
    private void Box(float x,float y,float w,float h,Color c)=>DrawRect(new Rect2(x,y,w,h),c);
    private void Text(string s,float x,float y,int size,Color c,bool bold=false,int centerWidth=0)
    {
        DrawString(bold?_heavy:_font,new(x,y),s,centerWidth==0?HorizontalAlignment.Left:HorizontalAlignment.Center,
                   centerWidth==0?-1:centerWidth,size,c);
    }
    private Rect2 Bounds(int i) => Game.Screen switch {
        Page.Equip=>new(525,502+i*88,870,74),
        Page.Overlay=>SheetRow(i),
        Page.Lab when i==28=>new(185,913,369,76),
        Page.Lab=>new(185+(i%4)*393,227+i/4*98,369,76),
        Page.Title when i==8=>new(1340,889,445,62),
        Page.Title=>new(126,468+i*65,520,58),
        Page.Slots or Page.Base or Page.Trade or Page.Board=>HomeRow(i),
        Page.Result=>new(535,665+i*80,850,66),
        Page.Details=>new(535,815,850,68),
        Page.DrillEnd=>new(677,653+i*84,566,68),
        _=>new(677,509+i*86,566,68)
    };
    public int Row(V pos)
    {
        for(int i=0;i<Game.Choices;i++) if(Bounds(i).HasPoint(pos)) return i;
        return -1;
    }
    private void Option(int i,string label,string value="",bool danger=false)
    {
        var rect=Bounds(i);
        float x=rect.Position.X,y=rect.Position.Y;
        bool sel=Game.Selection==i;
        Color accent=danger?_red:_amber;
        DrawRect(rect,sel?accent:new Color("121e38ee"));
        Color color=sel?_ink:danger?_red:_white;
        Box(x,y,5,rect.Size.Y,sel?_white:danger?_red:new Color("374766"));
        Text(label,x+26,y+43,27,color,true);
        if(value.Length>0) Text(value,x+rect.Size.X-228,y+43,25,sel?_ink:_teal,false,190);
        else Text(">>",x+rect.Size.X-67,y+42,25,color,true);
    }

    public override void _Draw()
    {
        if(Game.Screen==Page.Lab) { LabView();return; }
        string sound=Game.Muted?"关闭":"开启";
        if(Game.Screen is Page.Title or Page.Equip or Page.Base or Page.Trade or Page.Board or Page.Slots)
        {
            DrawTextureRect(_dusk,new Rect2(0,0,1920,1080),false);
            for(int i=0;i<90;i++) Box(i*10,0,10,1080,new Color(_ink,.54f*(1-i/90f)));
            float t=Godot.Time.GetTicksMsec()*.001f;
            for(int i=0;i<50;i++)
                Box(690+(i*117+t*39)%1230,(i*73+t*56+Mathf.Sin(t+i)*17)%1080,6,3,new Color("ffb0c681"));
            if(Game.Screen==Page.Slots) { Slots();return; }
            if(Game.Screen is Page.Base or Page.Trade or Page.Board) { Warehouse();return; }
            Box(130,143,52,6,_red);
            Text("O V E R L A P    /    T O K Y O",201,154,24,_teal,true);
            Text("异界东京",119,321,132,new Color("bc385c"),true);
            Text("异界东京",113,315,132,_white,true);
            Text("里东京   //   夜行撤离",132,390,32,_amber,true);
            if(Game.Screen==Page.Equip) { Equip(); return; }
            Text(Game.DepotMessage!=""?Game.DepotMessage:"收集物资，守住通道，安全带回基地。",130,444,25,_sub);
            Option(0,Game.Current.Active!=null?"继续中断冒险":"选择角色出发",$"存档 0{Game.SlotIndex+1}");
            Option(1,"时间表",new[]{"T01   基线","T02   延长","T03   短局"}[Game.PlanIndex]);
            Option(2,"街区种子",Run.Seeds[Game.SeedIndex].ToString());
            Option(3,"敌群上限",Game.Caps[Game.CapIndex].ToString());
            Option(4,"音效",sound);
            Option(5,"穿群演练","10 次预警");
            Option(6,"存档与基地","修店 / 研发");
            Option(7,"退出游戏");
            Option(8,"测试设置","F8");
            Text(Game.Pad?"方向键  选择 / 切换     A  确认     B  返回":"↑ ↓  选择     ← →  切换     Enter  确认     F11  全屏",128,1010,22,_sub);
            Text("M5   /   0.10",1715,1020,22,_white,true);
            return;
        }
        var r=Game.Match;
        if(Game.Screen is Page.Result or Page.Details) { Debrief(r);return; }
        PlayHud(r);
        if(Game.Screen==Page.Play) return;
        Box(0,0,1920,1080,new Color("030615bd"));
        if(Game.Screen==Page.Overlay) { SheetView(r); return; }
        bool result=Game.Screen==Page.DrillEnd;
        Box(590,202,740,result?688:712,_plate);
        Box(590,202,740,6,_amber);
        Text("OVERLAP   /   "+r.Plan.Name+"    •    "+r.Seed,677,278,23,_teal,true);
        if(Game.Screen==Page.DrillEnd)
        {
            Text("演练完成",677,365,54,_teal,true);
            Text($"完美闪避    {Game.PerfectCount} / 10",677,450,42,_amber,true);
            Text($"穿群成功    {Game.CrossCount} / 10",677,510,30,_white);
            Text("热身不计分   ·   最后三次仅够一次闪避",677,562,24,_sub);
            Text(Game.Report,677,613,22,_sub);
            Option(0,"再练一次"); Option(1,"返回标题");
        }
        else if(Game.Screen==Page.Confirm)
        {
            Text("确认放弃？",677,366,55,_red,true);
            var loss=r.Preview(Ending.Abandoned);
            Text($"预计保住 {loss.Score} 分   ·   失去 {loss.Before-loss.Score} 分",677,430,28,_white);
            Text($"损失物资 {loss.Rows.Sum(l=>l.Lost)} 件   /   装备耐久共 −{loss.Wear.Sum()}",677,474,23,_sub);
            Option(0,"取消，继续生存");Option(1,"确认放弃",danger:true);
        }
        else
        {
            Text("暂停",677,366,55,_white,true);
            Text($"累计击杀  {r.Kills}    /    可带走  {r.Estimate} 分",677,438,28,_sub);
            Option(0,"继续行动"); Option(1,"音效",sound);
            if(r.Drilling) Option(2,"结束演练");
            else if(r.CanAbandon) Option(2,"放弃并结算",danger:true);
            if(!r.Drilling) Option(r.CanAbandon?3:2,Game.LabActive?Game.Clock.Nested?"返回面板":"测试设置   /   F8":"保存并返回存档");
            if(r.Drilling) Text("金圈出现时闪避   ·   穿过敌群",677,795,23,_sub);
            else Text(Game.DepotMessage!=""?Game.DepotMessage:Game.LabActive?"测试局不写入存档":"中断后，仅限当前角色续玩。",677,875,22,_sub);
        }
    }

    private void PlayHud(Run r)
    {
        if(r.Immunity>38)
        {
            var c=new Color(_red,(r.Immunity-38)*.015f);
            Box(0,0,1920,1080,c);
        }
        Box(40,38,412,214,_plate);
        Box(40,38,6,214,_teal);
        Text("生命",66,85,25,_white,true);
        Text($"{r.Hp} / 100",145,85,25,_white,true);
        Text($"击杀  {r.Kills}",302,85,22,_sub);
        for(int i=0;i<20;i++) Box(68+i*18,102,16,13,r.Hp>i*5 ? (r.Hp<=30?_red:_teal):new Color("2e3550"));
        Text($"可带走  {r.Estimate}",67,157,24,_amber,true);
        Text($"失败损失  {r.Estimate-r.Protected}",252,157,23,_red);
        var action=r.Motion;
        Color stamina=action.Stamina<action.DodgePrice?_red:_amber;
        Box(68,176,356,8,new Color("36425b"));
        Box(68,176,3.56f*action.Stamina,8,stamina);
        for(int i=1;i*action.DodgePrice<=100;i++) Box(67+i*3.56f*action.DodgePrice,175,3,10,_ink);
        string skill=action.Dodging?"闪避中":action.Sprinting?"冲刺中":action.Cooldown>0?"冷却中":Game.Pad?"RB 闪避":"空格 闪避";
        Text($"体力 {(int)action.Stamina}",67,225,22,stamina,true);
        Text(skill,180,225,22,_white);
        Text($"能量 {action.Energy}",302,225,22,_teal);
        if(r.Kit!=null) { SkillBar(r); InventoryHud(r); }
        if(Game.LabActive) { Box(40,872,410,55,_plate);Text("测试局    /    F8 事件控制台",65,910,24,_amber,true); }
        if(!Game.LabActive && r.Kit!=null && Game.Current.Pin is int pin && pin>=0)
        {
            var p=Slot.Board[pin];
            int left=Math.Max(0,Game.Current.Missing(pin)-r.Bag.Normal[p.Item]-r.Bag.Safe[p.Item]);
            Box(40,765,440,92,_plate);
            Text($"{p.Name}   /   {Pack.Items[p.Item].Name} "+(left==0?"已备齐":$"缺 {left}"),65,802,22,_amber,true);
            Text(left==0?"撤离后回基地交付":p.Source,65,839,21,_white);
        }
        if(r.Kit!=null && N.Distance(r.Player,Run.Counter)<154)
        {
            Box(1440,347,440,86,_plate);
            Text(!r.Projection?"K01   /   卷帘门关闭":"K01   /   便利店投影",1460,382,23,_amber,true);
            Text(!r.Projection?"带回 5 铁料可修复":r.Supplied || r.Stranded?"本局补给已结束":"靠近店门急救   ·   非撤离口",1460,415,21,_white);
        }
        if(r.Kit!=null && N.Distance(r.Player,Run.Workbench)<142)
        {
            Box(1440,444,440,86,_plate);
            Text("K02   /   西街五金店",1460,479,23,_amber,true);
            Text(!r.Forge?"带回 10 铁料可修复":r.Serviced || r.Stranded?"本局维修已结束":"靠近柜台免费维修一次",1460,512,21,_white);
        }
        if(r.Tick-action.LastPerfect<42 && (r.Conductor==null || N.Distance(r.Conductor.Foot,r.Player)>=270))
        {
            Box(809,151,302,58,_plate);
            Text(r.Close?"完美闪避   +50":"完美闪避   +25",809,191,27,_teal,true,302);
        }
        // 将时钟与重叠时间并排，保留开局店招的完整轮廓。
        Box(724,32,472,78,_plate);
        Text(TimeText(r.Tick/60),724,85,43,_white,true,184);
        Box(910,51,2,40,new Color("394860"));
        Text(r.Overlap?"完全重叠  /  灾变中":(r.Warning?"预警  ·  ":"")+"完全重叠  "+TimeText(r.Plan.Collapse),
             916,80,23,r.Warning?_red:_sub,true,276);

        if(r.Conductor is {} boss && N.Distance(boss.Foot,r.Player)<270)
        {
            Box(692,119,536,66,_plate);
            Text("末班车长    /    "+(Run.Blocking(boss)?"站台封锁":"贯轨冲锋")+"    ·    可绕行",692,155,23,_white,true,536);
            Box(708,168,504*boss.Life/90f,6,_red);
        }
        if(r.Kit!=null)
        {
            Color signal=r.Stage>=3?_red:_teal;
            Box(1206,32,211,78,_plate);
            for(int i=0;i<5;i++) Box(1227+i*15,86-i*7,10,10+i*7,i<=r.Stage?signal:_sub.Darkened(.6f));
            Text(r.Overlap?"灾变":Run.Stages[r.Stage],1324,82,24,signal,true);
            if(Game.Broadcast!="")
            {
                Box(569,842,782,57,_plate);
                Text("广播    /    "+Game.Broadcast,569,881,23,r.Stranded?_red:_white,true,782);
            }
        }
        int n=0;
        foreach(var gate in r.Gates.Where(g=>g.Known))
        {
            int y=38+142*n++;
            Color c=gate.Closed?_red:gate.Locked?_amber:_teal;
            Box(1440,y,440,69,_plate);
            Text(gate.Name+"  通道",1460,y+44,25,c,true);
            Text(gate.Closed?(gate.Locked?"超时坚守":"已关闭"):"关闭倒计时  "+Left(gate.Deadline-r.Tick),1600,y+44,24,_white);
            if(r.Kit!=null && !gate.Closed && r.Locked==null) MarginHud(r,gate,y+69);
            if(!gate.Closed||gate.Locked) Beacon(gate,r,c,true);
        }
        if(r.Tick>15*60 && !r.Gates.Any(g=>g.Known && !g.Closed))
        {
            var next=r.Gates.Where(g=>!g.Closed).MinBy(g=>N.DistanceSquared(g.Center,r.Player));
            if(next!=null) Beacon(next,r,_teal,false);
        }
        var g=r.Locked??r.Gates.FirstOrDefault(e=>!e.Closed&&e.Contains(r.Player));
        if(r.Drilling)
        {
            Box(1440,38,440,126,_plate);
            string stage=Game.Trial==0?"热身  /  无攻击":(Game.Trial>=8?"低体力":"预警攻击")+$"   {Game.Trial} / 10";
            Text(stage,1466,88,29,_amber,true);
            Text($"完美  {Game.PerfectCount}     穿群  {Game.CrossCount}",1466,137,25,_white);
            string key=Game.Pad?"RB":"空格";
            string hint=Game.Trial==0?$"向右移动，按 {key} 穿过敌群":r.Tick<73?"向右顶住敌群，等待攻击圈变金":r.Tick<98?"攻击即将落下，等金色提示":
                r.Tick<105?$"现在按 {key} 闪避":r.Motion.Perfects>0?"完美闪避！":r.Hp<100?"受到攻击   ·   下一次再试":"已避开   ·   试着再晚一点";
            Banner(hint,r.Tick is >=98 and <105?_amber:_white);
        }
        else if(r.NearForge && r.Forge && !r.Serviced && !r.Stranded && !r.Busy)
            Banner((Game.Pad?"A":"F")+"  五金店维修    /    各件耐久 +10，上限 100",_amber);
        else if(r.NearCounter && r.Projection && !r.Supplied && !r.Stranded && !r.Busy)
            Banner((Game.Pad?"A":"F")+"  原地补给一次   /   生命 +35  ·  回满体力  ·  充能",_amber);
        else if(r.Busy) Banner(r.Medical>0?$"医疗中   {r.Medical/60f:F1} 秒":$"采集中   {(r.WorkTotal-r.Search)/60f:F1} 秒",_amber);
        else if(r.Kit!=null && r.Near()!=null && r.Locked==null) Banner(Game.Pad?"按住 A 拾取    ← 切换入袋位置":"按住 F 拾取    G 切换入袋位置",_amber);
        else if(r.Stranded) Banner($"绝境生存   /   已无法撤离   ·   {(Game.Pad?"Menu":"Esc")} 可放弃并结算",_red);
        else if(g!=null)
        {
            string line=g.Locked?(g.Closed?"超时坚守":"已锁定")+"   /   坚守剩余 "+Math.Ceiling((Gate.HoldTicks-g.Held)/60d)+" 秒":
                (Game.Pad?"原地按住 A 启动   /   ":"原地按住 F 启动   /   ")+((Gate.StartTicks-g.Charge)/60f).ToString("0.0")+" 秒";
            if(g.Outside>0) line+= !g.Closed && g.Outside<=300 ? $"   ·   离区宽限 {Math.Ceiling(5-g.Outside/60d)} 秒":"   ·   离圈立即衰减";
            Banner(line,g.Outside>0?_red:_amber);
            Box(561,1000,798*(g.Locked?(float)g.Held/Gate.HoldTicks:(float)g.Charge/Gate.StartTicks),6,_teal);
        }
        else if(r.Tick<900)
            Banner(Game.Pad?"左杆移动   右杆瞄准   RB 闪避   LB 冲刺   A 启动":
                   "WASD 移动   鼠标瞄准   空格闪避   Shift 冲刺   F 启动",_white);
        if(Game.Toast!="") {Box(40,264,412,54,_plate);Text(Game.Toast,40,300,22,_amber,true,412);}
        Text(Game.Pad?"Menu  暂停    ↑  背包    View  地图    →  商店":"Esc  暂停    Tab  背包    M  地图    B  商店",47,1033,21,_white,true);
        if(Game.Screen!=Page.Play) return;
        var target=Game.Pad?Game.Map.GetCanvasTransform()*(G(r.Player)-new V(0,12)+G(r.Aim)*86):
                     GetViewport().GetMousePosition();
        for(int i=0;i<4;i++)
        {
            var d=V.FromAngle(i*Mathf.Pi/2);
            DrawLine(target+d*7,target+d*19,_ink,6);
            DrawLine(target+d*7,target+d*19,_white,3);
        }
        DrawCircle(target,2,_amber);
    }

    private void Beacon(Gate g,Run r,Color c,bool known)
    {
        V pos=Game.Map.GetCanvasTransform()*G(g.Center);
        V diff=pos-new V(960,540);
        float ratio=Mathf.Max(Math.Abs(diff.X)/805,Math.Abs(diff.Y)/280);
        if (ratio<=1 && g.Contains(r.Player)) return;
        var at=ratio>1?new V(960,540)+diff/ratio:pos-new V(0,94);
        var dir=diff.Normalized();
        Box(at.X-95,at.Y-21,190,44,_plate);
        string label=known?$"{g.Name}   {N.Distance(g.Center,r.Player):0} px":"通道方向";
        Text(label,at.X-95,at.Y+9,22,c,true,190);
        if(ratio<=1)return;
        V tip=at+dir*(Mathf.Min(95/Mathf.Max(.01f,Math.Abs(dir.X)),22/Mathf.Max(.01f,Math.Abs(dir.Y)))+18);
        DrawColoredPolygon([tip+dir*13,tip-dir*8+dir.Orthogonal()*12,tip-dir*8-dir.Orthogonal()*12],c);
    }
    private void Banner(string s,Color c)
    {
        Box(560,930,800,76,_plate);
        Text(s,560,978,27,c,true,800);
    }
}
