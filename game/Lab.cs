using Godot;
using Overlap.Core;
using System;

namespace Overlap;

public partial class Game
{
    private static readonly int[] Lengths=[30,60,120,180,300,600,900,1200,1500,1800];
    private int _length=1;
    private Hero _tester;
    private Technique _ability;
    public int TestSeconds=>Lengths[_length];
    public bool LabActive {get;private set;}
    public string LabHero=>_tester==Hero.Ember?"焰":"澪";
    public string Ability=>_ability==Technique.Blink?"瞬步":"脉冲";
    private void LeaveLab()
    {
        LabActive=false;
        _clock.Stop();
        Switch(Page.Title);
    }
    private void NewTest()
    {
        // 独立库存，无存档读取、结算入账或正式逐局日志。
        var sandbox=new Slot();
        sandbox.Home.Stock[0]=15;sandbox.Deliver(0);sandbox.Deliver(3);
        Array.Fill(sandbox.Home.Condition,80);
        Match=Run.Practice(Run.Seeds[SeedIndex],TestSeconds,new(_tester,_ability),sandbox);
        LabActive=true;
        StartSession(0);
    }
    private void LabAction(int row,int step)
    {
        if(row==0) { _length=(_length+Lengths.Length+step)%Lengths.Length;return; }
        if(row==1) { NewTest();return; }
        if(row==24) { _tester=_tester==Hero.Ember?Hero.Prism:Hero.Ember;return; }
        if(row==25) { _ability=_ability==Technique.Blink?Technique.Pulse:Technique.Blink;return; }
        if(row==26) { if(LabActive) Switch(Page.Play);else NewTest();return; }
        if(row==27) { LeaveLab();return; }
        if(!LabActive) NewTest();
        Switch(Page.Play);
        string hint=Match.Trigger(row);
        Advance(default);
        if(Screen==Page.Play) { Message(hint);PaintWorld(); }
    }
}

public partial class Hud
{
    private void LabView()
    {
        DrawTextureRect(_dusk,new Rect2(0,0,1920,1080),false);
        Box(123,48,1674,985,new Color("0b1329f8"));
        Box(123,48,1674,7,_amber);
        Text("TEST    /    事件控制台",183,128,42,_amber,true);
        Text("仅测试    ·    不读写正式进度    ·    F8 返回    ·    时长和配装在重开后生效",782,126,24,_sub);
        int t=Game.TestSeconds;
        var p=Run.ShortPlan(t);
        Text($"末出口关闭 {TimeText(t)}    /    预警 {TimeText(p.Warning)}    /    灾变 {TimeText(p.Collapse)}    /    A 关闭 {TimeText(p.First)}",185,185,24,_white);
        Text(Game.LabActive?$"当前 {TimeText(Game.Match.Tick/60)}   /   {TimeText(Game.Match.Plan.Last)}":"点事件直接开测",1350,185,25,_teal);
        string[] rows=[$"时长  ◀  {TimeText(t)}  ▶","重开测试局","中度广播","高度广播","临界广播","灾变预警","完全重叠","关闭 A 通道","关闭全部通道","立即增援 24 名","召唤三种特殊敌人","前往末班车长","世界 Boss 入场","召唤追猎者","升级与进化 +120","恢复与重置冷却",Game.LabActive && Game.Match.Invincible?"关闭无敌":"开启无敌","揭示双出口","传送到 A","传送到 B","立即锁定坚守","完成撤离","触发死亡","传送到便利店","角色    "+Game.LabHero,"技能    "+Game.Ability,Game.LabActive?"继续测试":"开始测试","结束测试回标题","传送到五金店"];
        for(int i=0;i<rows.Length;i++) Option(i,rows[i],"",i==22);
        Text("跳时事件只向前推进，保留已锁定的通道。方向键或鼠标选择，Enter 确认。退出后丢弃本局。",575,972,20,_sub);
    }
}
