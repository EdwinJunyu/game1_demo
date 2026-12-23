using System;
using Godot;
using Overlap.Core;
using Sheet=Overlap.Core.Panel;
using V=Godot.Vector2;
namespace Overlap;

public partial class Hud
{
    private readonly Color _violet=new("b3a2ff");
    private static string Form(Branch b)=>b switch {
        Branch.Fan=>"扇形",Branch.Pierce=>"贯穿",Branch.Echo=>"扇形 · 回响",Branch.Return=>"贯穿 · 折返",_=>"单发"
    };
    private static string SupportName(Support e)=>e==Support.None?"待获取":e==Support.Frost?"冷凝场":"震荡雷";

    private void Equip()
    {
        bool ember=Game.Character==Hero.Ember;
        Color accent=ember?_amber:_teal;
        Box(0,0,1920,1080,new Color("030719bc"));
        Box(455,125,1010,810,new Color("0a1128f9"));
        Box(455,125,1010,7,accent);
        Text("出发准备     /     01   站前街区",525,208,30,_white,true);
        Text("回声铃    •    单发声波",1015,208,26,_sub,true);
        Box(525,248,870,220,new Color("17213d"));
        Box(525,248,7,220,accent);
        var hero=GD.Load<Texture2D>("res://art/runner0.png");
        DrawTextureRect(hero,new Rect2(571,277,130,155),false,ember?Colors.White:new Color(.64f,1.28f,1.8f));
        Text(ember?"焰   /   近身反击":"澪   /   远端连锁",745,321,40,accent,true);
        Text(ember?"贴身普攻更强，完美闪避积攒双倍能量。":"瞄准远处挂印，连续命中远敌加快蓄能。",745,378,24,_white);
        Text(ember?"R  破阵   ·   震晕并重击周围的敌人":"R  星链   ·   优先跳向标记目标，最多 14 次",745,426,24,_sub);
        var stats=Game.Current.Heroes[(int)Game.Character];
        Option(0,$"角色    ·    撤离 {stats.Escapes} 次    /    初始能量 +{Math.Min(3,stats.Escapes)*5}",ember?"焰":"澪");
        Option(1,Game.Skill==Technique.Blink?"Q    向前突进后震击":"Q    原地释放扩散波",Game.Skill==Technique.Blink?"瞬步":"脉冲");
        Option(2,"进入街区");
        Option(3,"返回标题");
        Text(Game.Pad?"左右切换     A  确认      B  返回":"左右切换     Enter  确认      Esc  返回",525,891,22,_sub);
    }

    private Rect2 SheetRow(int i)=>Game.Clock.Top switch {
        Sheet.Map=>new(662,827,596,68),
        Sheet.Bag or Sheet.Filter=>new(540,324+i*74,840,63),
        Sheet.Shop=>new(540,358+i*108,840,85),
        _=>new(475,355+i*111,970,93)
    };

    private void SheetView(Run r)
    {
        var panel=Game.Clock.Top;
        string title=panel switch {
            Sheet.Filter=>"自动拾取规则",Sheet.Map=>"街区地图",Sheet.Bag=>"随身物资",Sheet.Shop=>"远程商店",
            Sheet.Evolution=>"回声铃   /   武器进化",_=>"等级提升   /   三选一"
        };
        Box(394,132,1132,810,new Color("091126fa"));
        Box(394,132,1132,6,_teal);
        Text(title,475,224,45,_white,true);
        Text(Game.Clock.Rate==0?"暂停   0×":"缓行   0.7×",1220,220,26,_amber,true);
        if(panel==Sheet.Map)
        {
            Text("青色 通道    /    黄色 玩家    /    紫色 箱子    /    红色 遗物    /    白色 资源",475,286,24,_sub);
            V Project(System.Numerics.Vector2 point)=>new V(960,554)+Game.G(point)*.34f;
            Box(579,309,762,490,new Color("182741"));
            for(int j=-2;j<=2;j++)
            {
                Box(958+j*174,309,4,490,new Color("263956"));
                Box(579,552+j*131,762,4,new Color("263956"));
            }
            foreach(var prop in r.City.Props)
                if(Math.Abs(prop.Foot.X)<=Run.Limit.X && Math.Abs(prop.Foot.Y)<=Run.Limit.Y)
                    DrawCircle(Project(prop.Foot),3,new Color("546487"));
            var hardware=Project(StreetPlan.Hardware);
            Box(hardware.X-23,hardware.Y-13,46,13,r.Forge?_amber:_sub);
            Text(r.Forge?"K02 维修":"K02 待修",hardware.X-64,hardware.Y-23,19,_amber);
            Box(931,519,58,16,r.Projection?_amber:_sub);
            Text(!r.Projection?"K01 待修":r.Supplied || r.Stranded?"K01 已停供":"K01 补给",903,508,20,_amber,true);
            // 限制地图绘制范围，背景装饰包括街区外的重复地块。
            foreach(var gate in r.Gates)
            {
                if(!gate.Known) continue;
                var p=Project(gate.Center);
                DrawArc(p,28,0,Mathf.Tau,40,gate.Closed?_red:_teal,3);
                Text(gate.Name,p.X-9,p.Y+8,23,_white,true);
            }
            if(!r.Stranded) foreach(var s in r.Sites)
            {
                if(s.Ready>r.Tick || s.Kind==Source.Enemy) continue;
                DrawCircle(Project(s.At),s.Kind==Source.Chest?7:4,s.Kind==Source.Chest?_violet:s.Id==2?_red:_white);
            }
            if(r.Conductor is {} boss)
            {
                var at=Project(boss.Foot);
                DrawCircle(at,10,_red);
                Text("末班车长",at.X-42,at.Y-18,20,_red,true);
            }
            DrawCircle(Project(r.Player),10,_amber);
            Option(0,"返回街区");
            return;
        }
        if(panel==Sheet.Filter)
        {
            var f=r.Filter;
            string[] labels=["无","铁料","木料","铁料和木料"];
            Text("只自动收基础材料，黑名单优先。稀有和装备始终手选。",540,291,23,_teal);
            Option(0,"自动收取材料",f.Materials?"开启":"关闭");
            Option(1,"自动负重上限",f.Limit.ToString());
            Option(2,"每种材料数量上限",f.MaxCount.ToString());
            Option(3,"白名单",labels[f.White]);
            Option(4,"黑名单",labels[f.Black]);
            Option(5,"高亮预设",f.Highlight==12?"稀有和装备":f.Highlight==31?"全部":"无");
            Option(6,"返回背包");
        }
        else if(panel==Sheet.Bag)
        {
            var b=r.Bag;
            Text($"普通 {b.Used(false)}/16    安全 {b.Used(true)}/4    重量 {b.Weight}/100     左右切换  ·  {(Game.SafeSide?"安全 → 普通":"普通 → 安全")}",540,298,24,_teal);
            for(int i=0;i<5;i++) Option(i,Pack.Items[i].Name,$"{b.Normal[i]}    /    {b.Safe[i]}");
            Option(5,"自动拾取规则");
            Option(6,"返回街区");
        }
        else if(panel==Sheet.Shop)
        {
            Text($"金币   {r.Gold}      /      当前 E    {SupportName(r.ESlot)}",540,301,27,_teal);
            Option(0,"替换 E   ·   冷凝场   /   持续减速","10 金币");
            Option(1,"替换 E   ·   震荡雷   /   远程爆破","10 金币");
            Option(2,"医疗药品   ·   恢复 35 生命","10 金币");
            Option(3,"返回街区");
        }
        else
        {
            Text($"Lv.{r.Level}     回声铃 · {Form(r.BellForm)}     /     金币 {r.Gold}",475,298,26,_teal);
            for(int i=0;i<r.Offers.Count;i++)
            {
                var rect=Bounds(i);
                var choice=r.Offers[i];
                bool selected=i==Game.Selection;
                DrawRect(rect,selected?_amber:new Color("15223e"));
                Text(choice.Title,506,rect.Position.Y+59,30,selected?_ink:_white,true);
                Text(choice.Detail,783,rect.Position.Y+57,24,selected?_ink:_sub);
            }
            if(Game.PanelRows>r.Offers.Count) Option(r.Offers.Count,"刷新选项","5 金币");
        }
        Text(Game.Notice!=""?Game.Notice:panel==Sheet.Bag?(Game.Pad?"A 转移   X 丢弃一件   B 返回":"Enter 转移    Backspace 丢弃一件    Tab 返回"):Game.Pad?"方向键选择    A 确认    Menu 设置":"方向键选择    Enter 确认    Esc 设置",540,885,24,_amber);
    }

    private void SkillBar(Run r)
    {
        Box(40,330,412,88,_plate);
        Text($"Lv.{r.Level}   回声铃 · {Form(r.BellForm)}",65,366,23,_white,true);
        Text($"经验  {r.XP}/{r.Needed}       金币  {r.Gold}",65,400,22,_amber);
        Box(40,414,412*Math.Min(1,r.XP/(float)r.Needed),4,_teal);
        void Slot(int i,string key,string name,int remaining,bool available=true)
        {
            int x=1364+i*126;
            Color c=remaining>0 || !available?_sub:i==2?_amber:_teal;
            Box(x,913,116,126,_plate);
            Box(x,913,116,4,c);
            Text(key,x,953,24,c,true,116);
            Text(name,x,991,22,_white,true,116);
            Text(remaining>0?$"{remaining/60f:F1}s":available?"就绪":i==2?$"{r.Motion.Energy}%":"—",x,1023,20,c,false,116);
        }
        if(r.Motion.Empowered) Text("强化就绪",1380,885,24,_teal,true);
        if(r.Combo>=4) Text($"{r.Combo} 连击",1710,885,24,_amber,true);
        Slot(0,Game.Pad?"LT":"Q",r.Kit!.Q==Technique.Blink?"瞬步":"脉冲",r.QReady-r.Tick,r.Motion.Stamina>=15*Pack.Multipliers(r.Bag.Weight).Cost);
        Slot(1,Game.Pad?"RT":"E",SupportName(r.ESlot),r.EReady-r.Tick,r.ESlot!=Support.None);
        Slot(2,Game.Pad?"Y":"R",r.Close?"破阵":"星链",r.RReady-r.Tick,r.Motion.Energy==100);
        Slot(3,Game.Pad?"X":"1","药品 ×"+r.Bag.Normal[4],r.Medical,r.Bag.Normal[4]>0 && r.Hp<100);
    }
}
