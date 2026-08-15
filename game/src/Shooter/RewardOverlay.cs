using Godot;

namespace TriangleBrawl.Game.Shooter;

public sealed record OverlayChoice(string Id, string Name, string Description, Color Accent);

public sealed partial class RewardOverlay : CanvasLayer
{
    private Control _root = null!;
    private Label _title = null!;
    private HBoxContainer _choices = null!;
    private readonly Dictionary<string, Button> _buttons = new(StringComparer.Ordinal);
    public event Action<string>? ChoiceSelected;

    public override void _Ready()
    {
        Layer = 10;
        _root = new ColorRect { Color = new Color("#080D12", 0.9f) };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); AddChild(_root);
        var column = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, AnchorLeft = .5f, AnchorTop = .5f,
            AnchorRight = .5f, AnchorBottom = .5f, OffsetLeft = -520, OffsetTop = -220, OffsetRight = 520, OffsetBottom = 230 };
        column.AddThemeConstantOverride("separation", 26); _root.AddChild(column);
        _title = LabelOf("", 30, new Color("#F1F5ED")); _title.HorizontalAlignment = HorizontalAlignment.Center; column.AddChild(_title);
        _choices = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }; _choices.AddThemeConstantOverride("separation", 22); column.AddChild(_choices);
        HideOverlay();
    }

    public void ShowRewards(IReadOnlyList<TheoremCardDefinition> rewards)
    {
        var colors = new Dictionary<TheoremSchool, Color> { [TheoremSchool.Euclid] = new("#55DCD5"), [TheoremSchool.NonEuclid] = new("#F2B84B"), [TheoremSchool.Fractal] = new("#C9A7FF") };
        ShowChoices("选择一条数学定理", rewards.Select(card => new OverlayChoice(card.Id,
            $"{Rarity(card)} · {School(card.School)}\n{card.Name}", card.Description, colors[card.School])).ToArray());
    }

    public void ShowActiveReplacement(string newActiveId, TheoremBuild build)
    {
        var incoming=TheoremBuild.Definitions[newActiveId];
        var choices=new List<OverlayChoice>();
        AddSlot(ActiveSlot.Q,"replace_active_q");
        AddSlot(ActiveSlot.E,"replace_active_e");
        choices.Add(new OverlayChoice("discard_active","放弃新技能",$"保留当前 Q / E，不取得「{incoming.Name}」",new Color("#8B98A4")));
        ShowChoices($"装备主动定理 · {incoming.Name}",choices);

        void AddSlot(ActiveSlot slot,string id)
        {
            var equipped=build[slot];
            if(equipped is null) return;
            var current=TheoremBuild.Definitions[equipped];
            choices.Add(new OverlayChoice(id,$"替换 {slot} · {current.Name}",
                $"装备「{incoming.Name}」到 {slot} 槽",SchoolColor(incoming.School)));
        }
    }

    public void ShowChoices(string title, IReadOnlyList<OverlayChoice> choices)
    {
        Clear(); _title.Text = title;
        for (var i = 0; i < choices.Count; i++) AddChoice(choices[i], i * 0.1f);
        _root.Show();
    }

    public void ConfirmChoice(string id, bool accepted)
    {
        if (!_buttons.TryGetValue(id, out var selected)) return;
        foreach (var pair in _buttons)
        {
            if (ReferenceEquals(pair.Value, selected)) continue;
            pair.Value.Modulate = pair.Value.Modulate with { A = accepted ? .35f : 1f };
        }
        selected.Scale = new Vector2(.96f,.96f);
    }

    public void ShowEnd(bool victory, RunState state) => ShowChoices(victory ? "公理已重新稳定" : "本命结构已经崩坏",
    [new OverlayChoice("restart", victory ? "再次攀登" : "重新开始", $"抵达第 {Math.Max(1, state.Floor)} 层\n真理印记 {state.TruthMarks}\n{state.Build.HudSummary()}", new Color("#67E8E0"))]);

    public void HideOverlay() => _root?.Hide();

    private void AddChoice(OverlayChoice choice, float delay)
    {
        var button = new Button { Text = $"{choice.Name}\n\n{choice.Description}", CustomMinimumSize = new Vector2(286, 220),
            AutowrapMode = TextServer.AutowrapMode.WordSmart, PivotOffset = new Vector2(143, 110) };
        button.AddThemeFontSizeOverride("font_size", 19); button.AddThemeColorOverride("font_color", new Color("#E9EEE8"));
        button.AddThemeStyleboxOverride("normal", Style(new Color("#17212A"), new Color(1,1,1,.08f)));
        button.AddThemeStyleboxOverride("hover", Style(new Color("#20303A"), choice.Accent with { A=.5f }));
        button.ButtonDown += () => button.CreateTween().TweenProperty(button, "scale", new Vector2(.96f,.96f), .08f);
        button.ButtonUp += () => button.CreateTween().TweenProperty(button, "scale", Vector2.One, .1f);
        button.Pressed += () => ChoiceSelected?.Invoke(choice.Id); button.Modulate = new Color(1,1,1,0); button.Position += new Vector2(0,12); _choices.AddChild(button); _buttons[choice.Id] = button;
        var tween = CreateTween(); tween.TweenInterval(delay); tween.TweenProperty(button,"modulate:a",1f,.28f); tween.Parallel().TweenProperty(button,"position:y",button.Position.Y-12,.28f);
    }

    private void Clear() { foreach (var child in _choices.GetChildren()) child.QueueFree(); _buttons.Clear(); }
    private static string School(TheoremSchool s) => s switch { TheoremSchool.Euclid => "欧氏守恒", TheoremSchool.NonEuclid => "非欧过载", _ => "分形递归" };
    private static string Rarity(TheoremCardDefinition card) => card.Rarity switch
    {
        TheoremRarity.Synergy => "组合",
        TheoremRarity.Rare => card.Type == TheoremCardType.Active ? "主动" : "稀有",
        _ => card.Type == TheoremCardType.Passive ? "模块" : "公理",
    };
    private static Color SchoolColor(TheoremSchool school) => school switch
    {
        TheoremSchool.Euclid => new Color("#55DCD5"),
        TheoremSchool.NonEuclid => new Color("#F2B84B"),
        _ => new Color("#C9A7FF"),
    };
    private static StyleBoxFlat Style(Color bg, Color border) => new() { BgColor=bg, BorderColor=border, BorderWidthLeft=1, BorderWidthTop=1, BorderWidthRight=1, BorderWidthBottom=1, CornerRadiusTopLeft=6, CornerRadiusTopRight=6, CornerRadiusBottomLeft=6, CornerRadiusBottomRight=6, ContentMarginLeft=20, ContentMarginRight=20, ContentMarginTop=18, ContentMarginBottom=18 };
    private static Label LabelOf(string text, int size, Color color) { var l=new Label {Text=text}; l.AddThemeFontSizeOverride("font_size",size); l.AddThemeColorOverride("font_color",color); return l; }
}
