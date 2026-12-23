using System;
using Godot;
using Overlap.Core;
using static Overlap.Game;

namespace Overlap;

public partial class Hud
{
    private Rect2 HomeRow(int i)=>Game.Screen switch {
        Page.Slots=>new(510,342+i*139,900,86),
        Page.Board when i==8=>new(965,859,777,67),
        Page.Board=>new(965+i%2*394,258+i/2*154,383,61),
        _=>new(965,353+i*93,777,74)
    };
    private void Slots()
    {
        Box(0,0,1920,1080,new Color("080d21af"));
        Box(432,109,1056,855,_plate);
        Box(432,109,1056,6,_teal);
        Text("SAVE   /   商店街",510,193,24,_teal,true);
        Text("选择存档",510,267,50,_white,true);
        Text($"账号成就  {Game.Book.Achievements.Count} / 3",1182,259,25,_amber,true);
        Text("中断冒险仅限原角色续玩。结算后可换人，同档共享基地。",510,312,23,_sub);
        for(int i=0;i<3;i++)
        {
            var s=Game.Book.Slots[i];
            string hero=s.Selected==Hero.Ember?"焰":"澪";
            Option(i,$"0{i+1}    /    {hero}     ·     {s.Home.Settled.Count} 局     ·     {s.Home.Coins} 基地币",
                s.Active!=null?"续玩  "+s.Active.Seed:"进入基地");
            Text(s.Active!=null?"冒险中断，基地锁定":s.Complete(0)?"便利店营业中":"站前便利店待修",537,456+i*139,22,s.Active!=null?_amber:_sub);
        }
        Option(3,"返回标题");
        Text(Game.DepotMessage!=""?Game.DepotMessage:"已获成就   "+string.Join("   /   ",Game.Book.Achievements),510,905,23,_teal);
    }

    private void Warehouse()
    {
        var s=Game.Current;
        var d=s.Home;
        bool forge=Game.Screen==Page.Board && Game.Selection is 6 or 7 || Game.Screen==Page.Base && Game.Selection==1;
        bool open=s.Complete(forge?3:0);
        Color gold=new("ffca78");
        Box(0,0,1920,1080,new Color("100f25a8"));
        Box(105,71,1710,938,new Color("10162df7"));
        Box(105,71,1710,6,gold);
        Text($"表东京    /    站前商店街    •    存档 0{Game.SlotIndex+1}",171,150,26,gold,true);
        Text((forge?"西街五金店":"夜灯便利店")+(open?"   ·   营业中":"   ·   待修"),169,225,44,_white,true);
        Text(forge?"K02":"K01",788,221,24,gold,true);
        // 同一组门框、店招、站钟贴图，营业后加暖光和柜台店员。
        Box(170,259,690,298,new Color(open?"553548":"212842"));
        Box(170,511,690,46,new Color(open?"895549":"39445d"));
        void Sprite(string key,int x,int y,int scale,Color color)
        {
            var art=GD.Load<Texture2D>("res://art/"+key+".png");
            DrawTextureRect(art,new Rect2(x,y-art.GetHeight()*scale,art.GetWidth()*scale,art.GetHeight()*scale),false,color);
        }
        if(open)
            for(int i=0;i<6;i++) Box(366-i*23,340-i*12,380+i*46,200+i*13,new Color("ffb2530b"));
        Sprite("clock",206,528,3,Colors.White);
        if(forge) Sprite(open?"forge1":"forge0",390,535,2,Colors.White);
        else
        {
            Sprite(open?"shop1":"shop0",370,535,2,Colors.White);
            Sprite(open?"roof1":"roof0",370,535,2,Colors.White);
            if(!open)
                DrawTextureRectRegion(GD.Load<Texture2D>("res://art/roof1.png"),new Rect2(374,375,344,34),new Rect2(2,32,172,17),new Color(.56f,.57f,.68f));
        }
        if(open) Sprite("runner0",531,544,2,new Color(1,.87f,.65f));
        Text(forge?(open?"五金店开业，基地维修半价。":"交付 10 铁料，修复西街维修台。"):open?s.Staffed?"小晴  「灯还亮着！我给补给箱多装了电池。」":"小晴  「久等了，街角的灯又亮了。」":
            "卷帘门紧闭。东边箱子里的铁料能用来修门。",173,603,24,gold);
        Text("关闭现实锚，居民与店铺会被吞没。",173,649,22,_sub);
        Text("开着它，影怪会循信号而来。投影只补给，撤离请找 A / B。",173,685,22,_sub);
        Text($"共享仓库    /    {d.Coins} 基地币      ·      图鉴 {s.Catalog.Count}/5",173,753,26,_white,true);
        string[] gear=["防具","鞋","饰品一","饰品二","背包"];
        for(int i=0;i<5;i++)
        {
            int x=170+i*140;
            Box(x,781,130,90,new Color("222e49"));
            Text(Pack.Items[i].Name,x,814,21,_sub,false,130);
            Text(d.Stock[i].ToString(),x,855,29,_teal,true,130);
            Text(gear[i]+" "+d.Condition[i],x,911,21,d.Condition[i]==0?_red:_white,false,130);
        }
        Box(907,142,2,790,new Color("344461"));
        if(Game.Screen==Page.Board) Projects(s);
        else if(Game.Screen==Page.Trade)
        {
            Text("物资出售",965,211,45,_white,true);
            Text("每次出售一件。已出售的材料无法再交付。",965,292,25,_sub);
            for(int i=0;i<5;i++) Option(i,Pack.Items[i].Name+"    ×"+d.Stock[i],$"+{Pack.Items[i].Value} 基地币");
            Option(5,"返回基地");
        }
        else
        {
            int goal=s.Pin;
            for(int i=0;i<Slot.Board.Length && goal<0;i++) if(!s.Complete(i)) goal=i;
            Text("基地整备",965,211,45,_white,true);
            Text($"累计维修 {d.RepairSpent}    /    结算 {d.Settled.Count} 局",1415,206,22,_sub);
            if(goal>=0)
            {
                var p=Slot.Board[goal];
                Text((s.Pin>=0?"已标记    ":"可选目标    ")+p.Name+"   ·   "+Pack.Items[p.Item].Name+
                    (s.Missing(goal)==0?" 已备齐":" 还缺 "+s.Missing(goal)),965,270,27,gold,true);
                Text($"里东京  /  {p.Source}    →    {p.Benefit}",965,313,22,_sub);
            }
            else Text("修复与研发全部完成",965,293,26,_teal);
            Option(0,"换人 / 准备出发","街区 "+Run.Seeds[Game.SeedIndex]);
            bool free=d.Broken && d.Coins<s.RepairFee;
            Option(1,free?"换免费基础套装":s.Complete(3)?"五金店维修   /   半价":"修理全部装备",free?"免费":s.RepairFee+" 基地币");
            Option(2,"目标板    /    修店与研发",s.Pin<0?"交付材料":"已标记");
            Option(3,"出售物资","换基地币");
            Option(4,"店员小晴    /    补给能量 +25",!open?"等待修店":s.Staffed?"安排休息":"安排值班");
            Option(5,"切换存档");
        }
        Text(Game.DepotMessage!=""?Game.DepotMessage:Game.Pad?"方向键 选择     A 确认     B 返回":"↑ ↓  选择     Enter  确认     Esc  返回",965,960,23,gold);
    }

    private void Projects(Slot s)
    {
        Text("目标板   /   自由交付",965,145,33,_white,true);
        Text("配方  01",1604,145,22,_sub);
        for(int i=0;i<Slot.Board.Length;i++)
        {
            var p=Slot.Board[i];
            int y=197+i*154;
            bool done=s.Complete(i);
            Text((s.Pin==i?"★  ":"")+p.Name,965,y,27,done?_teal:_amber,true);
            Text(p.Benefit,1242,y,22,_white);
            Text($"{Pack.Items[p.Item].Name}    已交 {s.Delivered[i]}/{p.Cost}    ·    库存 {s.Home.Stock[p.Item]}    ·    还缺 {s.Missing(i)}",965,y+32,21,_white);
            Text($"里东京 / {p.Source}",1460,y+32,20,_sub);
            Box(1450,y+42,292,8,new Color("32405b"));
            Box(1450,y+42,292f*s.Delivered[i]/p.Cost,8,_teal);
            Option(i*2,done?"已完成":"交付所需材料");
            Option(i*2+1,done?"已解锁":s.Pin==i?"取消标记":"标记目标");
        }
        Option(8,"返回基地");
    }
}
