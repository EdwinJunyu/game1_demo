using Godot;
using System;
using System.Collections.Generic;
using Overlap.Core;

namespace Overlap;

public partial class Street : Node2D
{
    private readonly Node2D _sorted = new() { YSortEnabled = true };
    public readonly Camera2D Lens = new() { Zoom = new(3, 3), PositionSmoothingEnabled = false };
    private readonly Dictionary<string, Texture2D> _textures = [];
    private readonly List<Sprite2D> _props = [], _actors = [];
    private readonly List<PointLight2D> _lights = [];
    private readonly Dictionary<Sprite2D,LightOccluder2D> _shadows=[];
    private readonly Dictionary<Sprite2D,PointLight2D> _machines=[];
    private Sprite2D _front = null!, _awning = null!, _hero = null!;
    private Sprite2D _hardware=null!;
    private PointLight2D _forgeLight=null!;
    private Sprite2D _lettering=null!;
    private PointLight2D _sign = null!, _torch = null!;
    public static readonly Vector2 StoreFoot = Game.G(StreetPlan.Store);
    private bool _lit = true;
    private int _count;
    private Texture2D Art(string key)
    {
        if (!_textures.TryGetValue(key, out var tex))
            _textures[key] = tex = GD.Load<Texture2D>("res://art/" + key + ".png");
        return tex;
    }

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        AddChild(Lens);
        AddChild(_sorted);
        for (int x = -3; x <= 3; x++)
        for (int y = -2; y <= 2; y++)
        {
            AddChild(new Sprite2D { Texture = Art("street"), ZIndex = -4,
                Position = new Vector2(x * 512 - 170, y * 384 - 100) });

        }
        foreach(var prop in StreetPlan.Open.Props) Prop(prop.Art,Game.G(prop.Foot));
        _front = Prop("shop2", StoreFoot);
        _awning = Prop("roof2", StoreFoot);
        // 三态共用同一块 NIGHT MART 字牌，只切换亮度和色温。
        _lettering=new Sprite2D {Texture=Art("roof1"),RegionEnabled=true,Centered=false,
            RegionRect=new Rect2(2,32,172,17),Position=new(-86,-80)};
        _awning.AddChild(_lettering);
        _hardware=Prop("forge0",Game.G(StreetPlan.Hardware));
        _hero = Sprite("runner0", default);
        // 共用径向衰减纹理。光影多边形仅用于绘制，脚底碰撞由 StreetPlan 处理。
        var image = Image.CreateEmpty(256, 256, false, Image.Format.Rgba8);
        for (int x=0;x<256;x++) for(int y=0;y<256;y++)
        {
            float a = Mathf.Clamp(1 - new Vector2(x-128,y-128).Length()/128, 0, 1);
            image.SetPixel(x,y,new Color(1,1,1,a*a));
        }
        var glow = ImageTexture.CreateFromImage(image);
        _sign = Light(StoreFoot + new Vector2(0,-32), "4ccfff", glow);
        _forgeLight=Light(_hardware.Position+new Vector2(0,-40),"434361",glow);
        _torch = Light(default, "ffdf9a", glow);
        _torch.ShadowEnabled = true;
        _torch.ShadowColor = new Color("14132792");
        foreach (var p in _props)
        {
            if (p == _awning) continue;
            float half = p.Texture.GetWidth() * .18f;
            foreach (int dir in p == _front ? new[] {-1,1} : new[] {0})
            {
                var poly = new OccluderPolygon2D {
                    Polygon = [new(-half,-4),new(half,-4),new(half,0),new(-half,0)] };
                var shadow=new LightOccluder2D { Position=p.Position + new Vector2(dir*51,0), Occluder=poly };
                AddChild(shadow);
                if(dir==0) _shadows[p]=shadow;
            }
            if (p.Texture == Art("vend")) _machines[p]=Light(p.Position + new Vector2(0,-15), "ff3887", glow);
        }
        SetStore(2);
        Follow(default, Vector2.Right, 0, false);
    }

    private PointLight2D Light(Vector2 point, string tint, Texture2D glow)
    {
        var light = new PointLight2D { Texture=glow, Color=new Color(tint), Position=point, Energy=.85f };
        AddChild(light);
        _lights.Add(light);
        return light;
    }

    private Sprite2D Sprite(string key, Vector2 foot)
    {
        var tex = Art(key);
        var sprite = new Sprite2D { Position=foot, Offset=new(0,-tex.GetHeight()/2f), Texture=tex };
        _sorted.AddChild(sprite);
        return sprite;
    }
    private Sprite2D Prop(string key, Vector2 foot)
    {
        var s = Sprite(key,foot);
        _props.Add(s);
        return s;
    }

    public void SetLighting(bool on)
    {
        _lit = on;
        foreach(var l in _lights) l.Visible = on;
        foreach(var p in _props) p.Modulate = Colors.White;
    }
    public void Arrange(StreetPlan plan)
    {
        for(int i=0;i<plan.Props.Count;i++)
        {
            var p=_props[i];
            _shadows[p].Position=p.Position=Game.G(plan.Props[i].Foot);
            if(_machines.TryGetValue(p,out var light)) light.Position=p.Position+new Vector2(0,-15);
        }
    }
    public void SetHardware(int state)
    {
        _hardware.Texture=Art("forge"+state);
        _forgeLight.Color=new Color(state==0?"434361":state==1?"ffbc55":"4edffa");
    }

    public void SetStore(int state)
    {
        _front.Texture = Art("shop" + state);
        _awning.Texture = Art("roof" + state);
        _lettering.Modulate=state==0?new Color(.56f,.57f,.68f):state==2?new Color(.5f,1,1.8f):Colors.White;
        _sign.Color = new Color(new[]{"38415a","ffb751","49eaff"}[state]);
    }

    public void Follow(Vector2 foot, Vector2 aim, float time, bool moving, float zoom=1, Vector2 offset=default)
    {
        // 相机和精灵在同一像素网格上取整，连续缩放时按屏幕像素对齐相机。
        float scale = zoom*3;
        Lens.Zoom = Vector2.One * scale;
        Lens.Position = ((foot + offset) * scale).Round() / scale;
        _hero.Position = foot.Round();
        _hero.FlipH = aim.X < 0;
        _hero.Texture = Art(moving ? ((int)(time*10)%2 == 0 ? "runner1" : "runner2") : "runner0");
        _torch.Position = foot + new Vector2(0,-14);
        _sign.Energy = 1 + .14f * Mathf.Sin(time*4);
        if (!_lit) return;
        foreach(var prop in _props)
        {
            var rel = prop.Position - foot;
            bool hidden = rel.Y >= 0 && rel.Y < prop.Texture.GetHeight() + 12 &&
                          Math.Abs(rel.X) < prop.Texture.GetWidth()/2 + 9;
            prop.Modulate = new Color(1,1,1,hidden ? .28f : 1);
        }
    }

    // 渲染池与模拟列表分开，降低上限或切换场景时只收起多余的绘制节点。
    public void Actor(int i, Vector2 foot, int frame, bool hunter=false, bool flash=false,Role role=Role.Commuter)
    {
        if (i == _actors.Count) _actors.Add(Sprite("shade0", foot));
        var s = _actors[i];
        s.Visible = true;
        s.Position = foot.Round();
        s.Texture = role is Role.Commuter or Role.World?Art(frame%2==0?"shade0":"shade1"):Art(role.ToString()+(frame%2));
        s.Offset=new(0,-s.Texture.GetHeight()/2f);
        s.Scale = Vector2.One * (hunter || role==Role.Conductor ? 1.55f : 1);
        s.Modulate = flash ? new Color(3,3,3) : hunter ? new Color(2,.5f,.6f) : Colors.White;
    }
    public void ShowDodge(bool active,bool prism=false)
    {
        _hero.ZIndex=active?4:0;
        _hero.Modulate=active?new Color(1.1f,1.65f,1.9f):prism?new Color(.64f,1.28f,1.8f):Colors.White;
    }

    public void EndActors(int count)
    {
        for (int i = count; i < _count; i++) _actors[i].Visible = false;
        _count = count;
    }
}
