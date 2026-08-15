using Godot;

namespace TriangleBrawl.Game.Shooter;

public sealed partial class TowerMapOverlay : CanvasLayer
{
    private Control _root = null!;
    private Control _nodes = null!;
    private Label _summary = null!;
    public event Action<string>? NodeSelected;
    public GameSettings Settings { get; set; } = null!;

    public override void _Ready()
    {
        Layer = 8;
        _root = new ColorRect { Color = new Color("#071016", 0.96f) };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        var title = new Label { Text = "公理之塔", Position = new Vector2(62, 42) };
        title.AddThemeFontSizeOverride("font_size", 30); _root.AddChild(title);
        _nodes = new Control(); _nodes.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); _root.AddChild(_nodes);
        _summary = new Label { Position = new Vector2(1030, 112), CustomMinimumSize = new Vector2(300, 360) };
        _summary.AddThemeFontSizeOverride("font_size", 17); _summary.AddThemeColorOverride("font_color", new Color("#BFD0CF"));
        _root.AddChild(_summary);
        var effectsLabel = new Label { Text = "特效强度", Position = new Vector2(1030, 474) };
        effectsLabel.AddThemeFontSizeOverride("font_size", 15);
        effectsLabel.AddThemeColorOverride("font_color", new Color("#BFD0CF"));
        _root.AddChild(effectsLabel);
        var density = new HBoxContainer { Position = new Vector2(1030, 502) };
        density.AddThemeConstantOverride("separation", 6);
        _root.AddChild(density);
        foreach (var option in new[]
                 {
                     ("低", EffectDensityLevel.Low),
                     ("中", EffectDensityLevel.Medium),
                     ("高", EffectDensityLevel.High),
                 })
        {
            var button = new Button
            {
                Text = option.Item1,
                ToggleMode = true,
                ButtonPressed = Settings.EffectDensity == option.Item2,
                CustomMinimumSize = new Vector2(68, 44),
                PivotOffset = new Vector2(34, 22),
            };
            AddPressFeedback(button);
            button.Pressed += () =>
            {
                Settings.SetEffectDensity(option.Item2);
                foreach (var peer in density.GetChildren().OfType<Button>())
                    peer.SetPressedNoSignal(ReferenceEquals(peer, button));
            };
            density.AddChild(button);
        }
        var reduced = new CheckButton { Text = "减弱屏幕震动", Position = new Vector2(1030, 558),
            CustomMinimumSize = new Vector2(220, 48), ButtonPressed = Settings.ReducedEffects,
            PivotOffset = new Vector2(110, 24) };
        reduced.AddThemeFontSizeOverride("font_size", 16);
        AddPressFeedback(reduced);
        reduced.Toggled += Settings.SetReducedEffects;
        _root.AddChild(reduced);
        HideMap();
    }

    public void ShowMap(RunState state)
    {
        foreach (var child in _nodes.GetChildren()) child.QueueFree();
        var positions = state.Graph.Nodes.Values.GroupBy(node => node.Floor).ToDictionary(
            group => group.Key,
            group => group.Select((node,index) => (node,index)).ToDictionary(pair => pair.node.Id,
                pair => new Vector2(370 + pair.index * 240, 720 - pair.node.Floor * 76)));
        foreach (var node in state.Graph.Nodes.Values)
        {
            foreach (var nextId in node.NextIds)
            {
                if (!state.Graph.Nodes.ContainsKey(nextId)) continue;
                var line = new Line2D
                {
                    Width = 2f,
                    DefaultColor = new Color("#31505B", .8f),
                    ZIndex = -1,
                    Points = [
                        positions[node.Floor][node.Id] + new Vector2(95, 29),
                        positions[state.Graph.Nodes[nextId].Floor][nextId] + new Vector2(95, 29),
                    ],
                };
                _nodes.AddChild(line);
            }
        }
        foreach (var node in state.Graph.Nodes.Values)
        {
            var button = new Button { Text = NodeGlyph(node.Type) + "  " + node.Name, Position = positions[node.Floor][node.Id],
                CustomMinimumSize = new Vector2(190, 58), Disabled = !state.Available.Contains(node.Id), PivotOffset = new Vector2(95, 29) };
            button.AddThemeFontSizeOverride("font_size", 16);
            AddPressFeedback(button);
            var id = node.Id; button.Pressed += () => NodeSelected?.Invoke(id); _nodes.AddChild(button);
        }
        _summary.Text = $"构筑状态\n\n{(state.Build.ActiveSchoolCount == 0 ? "尚未激活流派" : state.Build.HudSummary())}\n\n证明币  {state.ProofCoins}\n遗物  {state.Relics.Owned.Count}\n种子  {state.Seed}\n\n下一房修饰\n{Modifiers(state)}";
        _root.Show();
    }

    public void HideMap() => _root?.Hide();
    private static void AddPressFeedback(BaseButton button)
    {
        button.ButtonDown += () => button.CreateTween().TweenProperty(button, "scale", new Vector2(.96f, .96f), .08f);
        button.ButtonUp += () => button.CreateTween().TweenProperty(button, "scale", Vector2.One, .1f);
    }
    private static string NodeGlyph(TowerNodeType type) => type switch { TowerNodeType.Event => "◇", TowerNodeType.Elite => "◆", TowerNodeType.Rest => "△", TowerNodeType.Shop => "＄", TowerNodeType.Chest => "□", TowerNodeType.Boss => "⬡", _ => "●" };
    private static string Modifiers(RunState s) => s.PendingShield > 0 ? $"结构护盾 +{s.PendingShield}°" : s.PendingInitialOverload > 0 ? $"初始过载 +{s.PendingInitialOverload}°" : s.PendingFireRateScale < 1f ? "射速 -8%" : s.PendingProjectileSpeedScale < 1f ? "弹速 -10%" : "无";
}
