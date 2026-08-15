using Godot;

namespace TriangleBrawl.Game.Shooter;

public sealed partial class ShooterHud : CanvasLayer
{
    private Label _round = null!;
    private Label _ammo = null!;
    private Label _player = null!;
    private Label _enemy = null!;
    private Label _status = null!;
    private Label _schools = null!;
    private ColorRect[] _damageEdges = Array.Empty<ColorRect>();
    private Tween? _damageTween;
    private readonly Dictionary<ActiveSlot, SkillSlotView> _activeSlots = new();
    private HBoxContainer _relics = null!;
    private readonly Dictionary<string, Label> _relicViews = new(StringComparer.Ordinal);

    public PlayerController? Player { get; set; }

    public RoomDirector? Director { get; set; }

    public RunDirector? Run { get; set; }
    public ActiveTheoremRuntime? ActiveTheorems { get; set; }
    public RelicRuntime? Relics { get; set; }

    public override void _Ready()
    {
        Layer = 2;
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);
        CreateDamageEdges(root);
        if (Player is not null)
        {
            Player.HitReceived += ShowDamageDirection;
        }
        if (Relics is not null) Relics.Triggered += AnimateRelic;

        var top = new HBoxContainer
        {
            AnchorRight = 1f,
            OffsetLeft = 30f,
            OffsetTop = 22f,
            OffsetRight = -30f,
            OffsetBottom = 72f,
        };
        top.AddThemeConstantOverride("separation", 18);
        root.AddChild(top);
        top.AddChild(LabelOf("△ 大乱斗", 25, new Color("#EFF4ED")));
        _round = LabelOf("", 16, new Color("#9AB0B2"));
        top.AddChild(_round);
        top.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        _status = LabelOf("", 17, new Color("#8BC6B3"));
        _status.HorizontalAlignment = HorizontalAlignment.Center;
        top.AddChild(_status);
        top.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        _ammo = LabelOf("", 17, new Color("#DCE5DF"));
        _ammo.HorizontalAlignment = HorizontalAlignment.Right;
        top.AddChild(_ammo);

        _schools = LabelOf("", 15, new Color("#C7D2D0"));
        _schools.AnchorLeft = 0.5f;
        _schools.AnchorRight = 0.5f;
        _schools.OffsetLeft = -260f;
        _schools.OffsetTop = 72f;
        _schools.OffsetRight = 260f;
        _schools.OffsetBottom = 102f;
        _schools.HorizontalAlignment = HorizontalAlignment.Center;
        root.AddChild(_schools);
        _relics = new HBoxContainer { Position = new Vector2(30, 76) };
        _relics.AddThemeConstantOverride("separation", 6);
        root.AddChild(_relics);
        if (Run is not null) Run.State.Relics.Changed += RefreshRelicViews;

        var bottom = new HBoxContainer
        {
            AnchorTop = 1f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            OffsetLeft = 30f,
            OffsetTop = -72f,
            OffsetRight = -30f,
            OffsetBottom = -26f,
        };
        root.AddChild(bottom);
        _player = LabelOf("", 17, new Color("#67E8E0"));
        bottom.AddChild(_player);
        bottom.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        _enemy = LabelOf("", 17, new Color("#FF796B"));
        _enemy.HorizontalAlignment = HorizontalAlignment.Right;
        bottom.AddChild(_enemy);
        CreateActiveSlots(root);
    }

    public override void _Process(double delta)
    {
        if (Player is null || Director is null)
        {
            return;
        }

        var player = Player.Structure.State;
        var targetEnemy = Director.Enemies
            .Where(enemy => IsInstanceValid(enemy) && !enemy.Structure.State.IsCollapsed)
            .OrderBy(enemy => enemy.GlobalPosition.DistanceSquaredTo(Player.GetGlobalMousePosition()))
            .FirstOrDefault();
        var enemy = targetEnemy?.Structure.State;
        _schools.Text = Director.Build.ActiveSchoolCount == 0
            ? "尚未激活数学流派"
            : Director.Build.HudSummary();
        _round.Text = $"第 {Math.Max(1, Run?.Floor ?? Director.Floor)}/6 层";
        _ammo.Text = Player.Weapon.IsReloading
            ? "换弹中"
            : $"弹匣 {Player.Weapon.Ammo:00}/{WeaponController.MagazineSize:00}";
        _player.Text = $"自身  A {D(player.Angles.A)}°  B {D(player.Angles.B)}°  C {D(player.Angles.C)}°    专注 {Player.FocusCooldownRemaining:0.0}s";
        _enemy.Text = enemy is null
            ? string.Empty
            : $"目标 {targetEnemy!.Definition.DisplayName}  存活 {Director.AliveEnemyCount}    "
                + $"A {D(enemy.Angles.A)}°  B {D(enemy.Angles.B)}°  C {D(enemy.Angles.C)}°";
        _status.Text = Director.Phase switch
        {
            RoomPhase.Intro => "结构接入",
            RoomPhase.EnemyCollapse => "敌方结构崩坏",
            RoomPhase.PlayerCollapse => "本命结构崩坏",
            RoomPhase.Complete => "公理稳定",
            _ when enemy?.Overload > 0 => $"敌方过载 {enemy.Overload / 1000f:0.0}°",
            _ => "结构稳定",
        };
        _status.AddThemeColorOverride("font_color",
            Director.Phase is RoomPhase.EnemyCollapse or RoomPhase.PlayerCollapse
                ? new Color("#FF796B")
                : enemy?.Overload > 0 ? new Color("#F2B84B") : new Color("#8BC6B3"));
        UpdateActiveSlots();
        UpdateRelics();
    }

    private static int D(int milli) => milli / 1000;

    private void CreateActiveSlots(Control root)
    {
        var row=new HBoxContainer { AnchorTop=1f,AnchorBottom=1f,OffsetLeft=30f,OffsetTop=-142f,OffsetBottom=-82f };
        row.AddThemeConstantOverride("separation",8); root.AddChild(row);
        foreach(var slot in new[]{ActiveSlot.Q,ActiveSlot.E})
        {
            var panel=new ColorRect { Color=new Color("#111B22",.92f),CustomMinimumSize=new Vector2(56,56),MouseFilter=Control.MouseFilterEnum.Ignore };
            var key=LabelOf(slot.ToString(),14,new Color("#EFF4ED")); key.Position=new Vector2(6,3); panel.AddChild(key);
            var name=LabelOf("◇",12,new Color("#9AB0B2")); name.Position=new Vector2(5,25); name.CustomMinimumSize=new Vector2(46,22); name.HorizontalAlignment=HorizontalAlignment.Center; panel.AddChild(name);
            var cooldown=LabelOf("",16,Colors.White); cooldown.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); cooldown.HorizontalAlignment=HorizontalAlignment.Center; cooldown.VerticalAlignment=VerticalAlignment.Center; panel.AddChild(cooldown);
            row.AddChild(panel); _activeSlots[slot]=new SkillSlotView(panel,name,cooldown);
        }
    }

    private void UpdateActiveSlots()
    {
        if(ActiveTheorems is null) return;
        foreach(var pair in _activeSlots)
        {
            var id=ActiveTheorems.Equipped(pair.Key);
            var cooldown=ActiveTheorems.Cooldown(pair.Key);
            pair.Value.Name.Text=id is null ? "◇" : ShortName(id);
            pair.Value.Cooldown.Text=cooldown>0f ? cooldown.ToString("0.0") : string.Empty;
            pair.Value.Panel.Color=id is null ? new Color("#111B22",.75f) : cooldown>0f ? new Color("#17212A",.9f) : new Color("#254047",.95f);
        }
    }

    private void UpdateRelics()
    {
        if (Run is null || _relics is null) return;
        if (_relicViews.Count == 0) BuildRelicViews();
        foreach (var pair in _relicViews)
        {
            pair.Value.Modulate = Run.State.Relics.Has(pair.Key) ? Colors.White : new Color(1,1,1,0);
        }
    }

    private void BuildRelicViews()
    {
        if (Run is null) return;
        foreach (var definition in RelicBuild.Definitions.Values.Take(6))
        {
            var label = LabelOf("◇", 18, RelicColor(definition.Rarity));
            label.TooltipText = $"{definition.Name}\n{definition.Description}";
            label.CustomMinimumSize = new Vector2(30, 30);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.VerticalAlignment = VerticalAlignment.Center;
            label.Modulate = new Color(1,1,1,0);
            _relics.AddChild(label); _relicViews[definition.Id] = label;
        }
    }

    private void RefreshRelicViews()
    {
        var owned = Run?.State.Relics.Owned;
        if (owned is null) return;
        foreach (var id in owned)
        {
            if (_relicViews.TryGetValue(id, out var view))
            {
                view.Scale = new Vector2(.25f,.25f); view.Modulate = Colors.White;
                CreateTween().TweenProperty(view,"scale",Vector2.One,.22f);
            }
        }
    }

    private void AnimateRelic(string id)
    {
        if (!_relicViews.TryGetValue(id, out var view)) return;
        view.Scale = new Vector2(.25f,.25f); view.Modulate = Colors.White;
        CreateTween().TweenProperty(view,"scale",Vector2.One,.22f);
    }

    private static Color RelicColor(RelicRarity rarity) => rarity switch
    {
        RelicRarity.Boss => new Color("#F2B84B"),
        RelicRarity.Rare => new Color("#D6A8FF"),
        _ => new Color("#E6EEF0"),
    };

    private static string ShortName(string id)=>id switch { "active_bisector"=>"平分", "active_riemann"=>"曲面", "active_similarity"=>"迭代", _=>"定理" };

    private void CreateDamageEdges(Control root)
    {
        _damageEdges =
        [
            DamageEdge(0f, 0f, 0f, 1f, 0f, 0f, 8f, 0f),
            DamageEdge(1f, 0f, 1f, 1f, -8f, 0f, 0f, 0f),
            DamageEdge(0f, 0f, 1f, 0f, 0f, 0f, 0f, 8f),
            DamageEdge(0f, 1f, 1f, 1f, 0f, -8f, 0f, 0f),
        ];
        foreach (var edge in _damageEdges)
        {
            root.AddChild(edge);
        }
    }

    private void ShowDamageDirection(Vector2 sourceDirection)
    {
        var index = Math.Abs(sourceDirection.X) >= Math.Abs(sourceDirection.Y)
            ? sourceDirection.X < 0f ? 0 : 1
            : sourceDirection.Y < 0f ? 2 : 3;
        _damageTween?.Kill();
        foreach (var edge in _damageEdges)
        {
            edge.Modulate = edge.Modulate with { A = 0f };
        }

        var selected = _damageEdges[index];
        selected.Modulate = selected.Modulate with { A = 0.72f };
        _damageTween = CreateTween();
        _damageTween.TweenProperty(selected, "modulate:a", 0f, 0.20f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    private static ColorRect DamageEdge(
        float anchorLeft,
        float anchorTop,
        float anchorRight,
        float anchorBottom,
        float offsetLeft,
        float offsetTop,
        float offsetRight,
        float offsetBottom) => new()
    {
        AnchorLeft = anchorLeft,
        AnchorTop = anchorTop,
        AnchorRight = anchorRight,
        AnchorBottom = anchorBottom,
        OffsetLeft = offsetLeft,
        OffsetTop = offsetTop,
        OffsetRight = offsetRight,
        OffsetBottom = offsetBottom,
        Color = new Color("#FF796B", 0.65f),
        Modulate = new Color(1f, 1f, 1f, 0f),
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    private static Label LabelOf(string text, int size, Color color)
    {
        var label = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    private sealed record SkillSlotView(ColorRect Panel,Label Name,Label Cooldown);
}
