using System;
using System.Collections.Generic;
using Godot;
using Overlap.Core;
using N=System.Numerics.Vector2;

namespace Overlap;

// 键鼠及手柄使用同一个动作帧。闪避只消费按下沿，连续两次物理步之间的短按也能触发。
internal sealed class PlayerInput
{
    public bool Pad { get; private set; }
    public int Device { get; private set; }=-1;
    private readonly HashSet<Key> _held=[];
    private N _left,_right;
    private bool _dodge,_run,_use;
    private int _x,_y;
    private bool _q,_e,_r,_heal,_lt,_rt;

    public void Clear()
    {
        _held.Clear();
        _q=_e=_r=_heal=_lt=_rt=false;
        _run=_use=_dodge=false;
        _left=_right=N.Zero;
        // 菜单和局内共用左杆。换页后重新允许第一次拨动，避免漏掉已回中的轴。
        _x=_y=0;
    }

    private void Select(bool pad,int device=-1)
    {
        if(Pad!=pad || Device!=device) Clear();
        Pad=pad;
        Device=device;
    }

    public void Disconnect()
    {
        Select(false);
    }

    // 返回菜单动作；左右摇杆保留各自的二维方向，松开右杆时保持上次瞄准。
    public Key Read(InputEvent ev,bool playing)
    {
        if(ev is InputEventMouseMotion m && m.Relative.LengthSquared()>1 || ev is InputEventMouseButton)
            Select(false);
        if(ev is InputEventKey { Echo:false } key)
        {
            Key k=key.PhysicalKeycode!=Key.None?key.PhysicalKeycode:key.Keycode;
            if(!key.Pressed) { _held.Remove(k); return Key.None; }
            Select(false);
            if(playing && _held.Add(k))
            {
                _dodge|=k==Key.Space;
                _q|=k==Key.Q; _e|=k==Key.E; _r|=k==Key.R; _heal|=k==Key.Key1;
            }
            return k;
        }
        if(ev is InputEventJoypadMotion axis)
        {
            // 扳机按下和释放采用不同阈值，持续按住只向模拟提交一次。
            if(axis.Axis is JoyAxis.TriggerLeft or JoyAxis.TriggerRight)
            {
                if(!playing) return Key.None;
                if(axis.AxisValue>.55f) Select(true,axis.Device);
                if(!Pad || Device!=axis.Device) return Key.None;
                bool left=axis.Axis==JoyAxis.TriggerLeft;
                ref bool latched=ref (left?ref _lt:ref _rt);
                if(axis.AxisValue<.25f) latched=false;
                if(!latched && axis.AxisValue>.55f)
                {
                    latched=true;
                    if(left) _q=true; else _e=true;
                }
                return Key.None;
            }
            if(axis.Axis is not (JoyAxis.LeftX or JoyAxis.LeftY or JoyAxis.RightX or JoyAxis.RightY)) return Key.None;
            if((!Pad || Device!=axis.Device) && Math.Abs(axis.AxisValue)<.21f) return Key.None;
            Select(true,axis.Device);
            float v=axis.AxisValue;
            switch(axis.Axis)
            {
                case JoyAxis.LeftX: _left.X=v; break;
                case JoyAxis.LeftY: _left.Y=v; break;
                case JoyAxis.RightX: _right.X=v; break;
                case JoyAxis.RightY: _right.Y=v; break;
            }
            if(!playing && axis.Axis is JoyAxis.LeftX or JoyAxis.LeftY)
            {
                ref int state=ref (axis.Axis==JoyAxis.LeftX?ref _x:ref _y);
                if(Math.Abs(v)<.32f) state=0;
                if(Math.Abs(v)>.62f && state!=Math.Sign(v))
                {
                    state=Math.Sign(v);
                    return axis.Axis==JoyAxis.LeftX?(v<0?Key.Left:Key.Right):(v<0?Key.Up:Key.Down);
                }
            }
        }
        if(ev is InputEventJoypadButton b)
        {
            if(!b.Pressed && (!Pad || b.Device!=Device)) return Key.None;
            Select(true,b.Device);
            if(playing)
            {
                if(b.ButtonIndex==JoyButton.Y && b.Pressed) _r=true;
                if(b.ButtonIndex==JoyButton.X && b.Pressed) _heal=true;
                if(b.ButtonIndex==JoyButton.LeftShoulder) _run=b.Pressed;
                if(b.ButtonIndex==JoyButton.A) _use=b.Pressed;
                if(b.ButtonIndex==JoyButton.RightShoulder && b.Pressed) _dodge=true;
            }
            if(!b.Pressed) return Key.None;
            return b.ButtonIndex switch {
                JoyButton.Back=>Key.M,
                JoyButton.DpadLeft when playing=>Key.G,
                JoyButton.X when !playing=>Key.Backspace,
                JoyButton.DpadUp when playing=>Key.Tab,
                JoyButton.DpadRight when playing=>Key.B,
                JoyButton.DpadUp=>Key.Up,JoyButton.DpadDown=>Key.Down,
                JoyButton.DpadLeft=>Key.Left,JoyButton.DpadRight=>Key.Right,
                JoyButton.A when !playing=>Key.Enter,
                JoyButton.B when !playing=>Key.Escape,
                JoyButton.Start when !playing=>Key.F10,
                JoyButton.Start=>Key.Escape,_=>Key.None
            };
        }
        return Key.None;
    }

    private static N Stick(N value)
    {
        float length=value.Length();
        return length<=.21f?N.Zero:value/length*Math.Min(1,(length-.21f)/.79f);
    }

    public Controls Consume(N mouseAim,bool confirm)
    {
        int Axis(Key pos,Key neg)=>(_held.Contains(pos)?1:0)-(_held.Contains(neg)?1:0);
        N move=Pad?Stick(_left):new N(Axis(Key.D,Key.A),Axis(Key.S,Key.W));
        var frame=new Controls(move,Pad?Stick(_right):mouseAim,
            Pad?_use:_held.Contains(Key.F),confirm,_dodge,Pad?_run:_held.Contains(Key.Shift),Pad,_q,_e,_r,_heal);
        _q=_e=_r=_heal=false;
        _dodge=false;
        return frame;
    }
}
