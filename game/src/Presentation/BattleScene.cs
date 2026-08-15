using Godot;
using TriangleBrawl.Core.Model;
using TriangleBrawl.Game.Application;

namespace TriangleBrawl.Game.Presentation;

public sealed partial class BattleScene : Control
{
    private static readonly Color Ink = new("#E7E3D8");
    private static readonly Color Muted = new("#AAA79C");
    private static readonly Color Void = new("#1B202B");
    private static readonly Color Surface = new("#292F3D");
    private static readonly Color SurfaceRaised = new("#343B4B");
    private static readonly Color Cyan = new("#69D2D0");
    private static readonly Color Amber = new("#E7B95B");
    private static readonly Color Coral = new("#F07A65");
    private static readonly Color Violet = new("#C18BE2");

    private readonly Dictionary<(bool Enemy, AngleId Angle), Button> _angleButtons = new();
    private BattleSession _session = null!;
    private TriangleView _playerTriangle = null!;
    private TriangleView _enemyTriangle = null!;
    private Label _turnLabel = null!;
    private Label _phaseLabel = null!;
    private Label _intentLabel = null!;
    private Label _previewLabel = null!;
    private Label _messageLabel = null!;
    private Label _playerStats = null!;
    private Label _enemyStats = null!;
    private VBoxContainer _handContainer = null!;
    private VBoxContainer _decisionContainer = null!;
    private Button _endTurnButton = null!;
    private Button _focusButton = null!;
    private SpinBox _focusAmount = null!;
    private OptionButton _enemyPicker = null!;
    private CardInstance? _selectedCard;
    private AngleId? _primaryAngle;
    private AngleId? _secondaryAngle;
    private bool _focusMode;
    private SpinBox? _dischargeA;
    private SpinBox? _dischargeB;
    private SpinBox? _dischargeC;

    public override void _Ready()
    {
        _session = new BattleSession();
        BuildInterface();
        Refresh();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && key.Keycode == Key.Escape)
        {
            ClearSelection();
            Refresh();
        }
    }

    private void BuildInterface()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var background = new ColorRect
        {
            Color = Void,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(background);

        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "margin_left", "margin_top", "margin_right", "margin_bottom" })
        {
            margin.AddThemeConstantOverride(side, 24);
        }
        AddChild(margin);

        var main = new VBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Theme = BuildTheme(),
        };
        main.AddThemeConstantOverride("separation", 14);
        margin.AddChild(main);

        main.AddChild(BuildTopBar());
        main.AddChild(BuildArena());
        main.AddChild(BuildHandBar());
    }

    private Control BuildTopBar()
    {
        var bar = new HBoxContainer { CustomMinimumSize = new Vector2(0, 52) };
        bar.AddChild(TextLabel("△ 大乱斗", 26, Ink));
        _turnLabel = TextLabel("第 1 回合", 18, Muted);
        bar.AddChild(_turnLabel);
        _phaseLabel = TextLabel("玩家行动", 18, Cyan);
        bar.AddChild(_phaseLabel);
        bar.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        bar.AddChild(TextLabel("敌人", 14, Muted));
        _enemyPicker = new OptionButton { CustomMinimumSize = new Vector2(190, 44) };
        _enemyPicker.AddItem("漂移三角体");
        _enemyPicker.AddItem("不稳定三角体");
        _enemyPicker.ItemSelected += index =>
        {
            _session.Start(index == 0 ? EnemyKind.DriftTriangle : EnemyKind.UnstableTriangle, 20260811UL + (ulong)index);
            ClearSelection();
            Refresh();
        };
        bar.AddChild(_enemyPicker);
        var restart = ActionButton("重开", Muted);
        restart.TooltipText = "使用当前敌人重新开始";
        restart.Pressed += () =>
        {
            _session.Start(_session.Snapshot.EnemyKind, 20260811);
            ClearSelection();
            Refresh();
        };
        bar.AddChild(restart);
        return bar;
    }

    private Control BuildArena()
    {
        var arena = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        arena.AddChild(BuildCombatantPanel(false));
        arena.AddChild(BuildCenterPanel());
        arena.AddChild(BuildCombatantPanel(true));
        return arena;
    }

    private Control BuildCombatantPanel(bool enemy)
    {
        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(340, 0),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        panel.AddThemeStyleboxOverride("panel", SurfaceStyle(enemy ? new Color("#2F2531") : Surface));
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 8);
        panel.AddChild(content);
        content.AddChild(TextLabel(enemy ? "敌方三角形" : "玩家三角形", 15, enemy ? Coral : Cyan));
        var triangle = new TriangleView
        {
            CustomMinimumSize = new Vector2(300, 230),
            SizeFlagsVertical = SizeFlags.ExpandFill,
            IsEnemy = enemy,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        if (enemy)
        {
            _enemyTriangle = triangle;
        }
        else
        {
            _playerTriangle = triangle;
        }
        content.AddChild(triangle);
        var stats = TextLabel(string.Empty, 16, Ink);
        stats.HorizontalAlignment = HorizontalAlignment.Center;
        if (enemy)
        {
            _enemyStats = stats;
        }
        else
        {
            _playerStats = stats;
        }
        content.AddChild(stats);

        var angles = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        angles.AddThemeConstantOverride("separation", 8);
        foreach (var angle in AngleIds.All)
        {
            var angleButton = ActionButton($"{angle}\n--°", enemy ? Coral : Cyan);
            angleButton.CustomMinimumSize = new Vector2(86, 58);
            angleButton.Pressed += () => OnAngleClicked(enemy, angle);
            _angleButtons[(enemy, angle)] = angleButton;
            angles.AddChild(angleButton);
        }
        content.AddChild(angles);
        return panel;
    }

    private Control BuildCenterPanel()
    {
        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(380, 0),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        panel.AddThemeStyleboxOverride("panel", SurfaceStyle(new Color("#242B38")));
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 12);
        panel.AddChild(content);

        _intentLabel = TextLabel(string.Empty, 18, Amber);
        _intentLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        content.AddChild(_intentLabel);
        _previewLabel = TextLabel("选择一张牌查看结算预演。", 16, Ink);
        _previewLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _previewLabel.SizeFlagsVertical = SizeFlags.ExpandFill;
        content.AddChild(_previewLabel);
        _messageLabel = TextLabel(string.Empty, 14, Muted);
        _messageLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        content.AddChild(_messageLabel);

        _decisionContainer = new VBoxContainer();
        _decisionContainer.AddThemeConstantOverride("separation", 8);
        content.AddChild(_decisionContainer);

        var focusRow = new HBoxContainer();
        _focusButton = ActionButton("专注", Violet);
        _focusButton.Pressed += ToggleFocusMode;
        focusRow.AddChild(_focusButton);
        _focusAmount = new SpinBox
        {
            MinValue = 1,
            MaxValue = 5,
            Step = 1,
            Value = 5,
            CustomMinimumSize = new Vector2(90, 44),
        };
        focusRow.AddChild(_focusAmount);
        focusRow.AddChild(TextLabel("° 转移", 14, Muted));
        content.AddChild(focusRow);

        var confirm = ActionButton("确认出牌", Cyan);
        confirm.Pressed += ConfirmSelectedCard;
        content.AddChild(confirm);
        _endTurnButton = ActionButton("结束回合", Amber);
        _endTurnButton.Pressed += () =>
        {
            if (_session.EndTurn())
            {
                ClearSelection();
                Refresh();
            }
        };
        content.AddChild(_endTurnButton);
        return panel;
    }

    private Control BuildHandBar()
    {
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(0, 190) };
        panel.AddThemeStyleboxOverride("panel", SurfaceStyle(Surface));
        _handContainer = new VBoxContainer();
        _handContainer.AddThemeConstantOverride("separation", 8);
        panel.AddChild(_handContainer);
        _handContainer.AddChild(TextLabel("手牌", 14, Muted));
        return panel;
    }

    private void Refresh()
    {
        var snapshot = _session.Snapshot;
        _turnLabel.Text = $"第 {snapshot.TurnNumber} 回合 · {snapshot.Energy} PE";
        _phaseLabel.Text = PhaseText(snapshot.Rules.Phase, snapshot.Rules.Result);
        _phaseLabel.AddThemeColorOverride("font_color", snapshot.Rules.Result == BattleResult.Ongoing ? Cyan : Amber);
        _intentLabel.Text = snapshot.Rules.Result == BattleResult.Ongoing
            ? $"敌人意图 · {snapshot.Intent.Name}\n{snapshot.Intent.Description}"
            : (snapshot.Rules.Result == BattleResult.PlayerWon ? "战斗胜利" : "战斗失败");
        _messageLabel.Text = snapshot.Message;
        _playerTriangle.Angles = snapshot.Rules.Player.Angles;
        _playerTriangle.Pressure = snapshot.Rules.Player.Pressure;
        _enemyTriangle.Angles = snapshot.Rules.Enemy.Angles;
        _enemyTriangle.Pressure = snapshot.Rules.Enemy.Pressure;
        _playerStats.Text = FormatStats(snapshot.Rules.Player);
        _enemyStats.Text = FormatStats(snapshot.Rules.Enemy);
        UpdateAngleButtons(snapshot);
        RebuildHand(snapshot);
        RebuildDecisionPanel(snapshot);
        UpdatePreview();
        _endTurnButton.Disabled = snapshot.Rules.Result != BattleResult.Ongoing || snapshot.Rules.PendingDecision is not null;
        _focusButton.Disabled = snapshot.Rules.Phase != TurnPhase.PlayerAction || snapshot.FocusRemaining <= 0;
        _focusButton.Text = _focusMode ? "选择转移角" : $"专注 {snapshot.FocusRemaining}°";
        _focusAmount.MaxValue = Math.Max(1, snapshot.FocusRemaining);
        _focusAmount.Value = Math.Min(_focusAmount.Value, _focusAmount.MaxValue);
    }

    private void RebuildHand(BattleSnapshot snapshot)
    {
        foreach (var child in _handContainer.GetChildren().Skip(1))
        {
            child.QueueFree();
        }

        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 10);
        foreach (var card in snapshot.Hand)
        {
            var definition = _session.GetCardDefinition(card);
            var button = ActionButton(
                $"{definition.Name}\n{definition.Cost} PE\n\n{definition.Description}",
                definition.Kind == CardKind.Attack ? Coral : Violet);
            button.CustomMinimumSize = new Vector2(172, 145);
            button.Alignment = HorizontalAlignment.Left;
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            button.Disabled = snapshot.Rules.Phase != TurnPhase.PlayerAction || snapshot.Energy < definition.Cost;
            if (_selectedCard?.InstanceId == card.InstanceId)
            {
                button.AddThemeStyleboxOverride("normal", SurfaceStyle(new Color("#3D4C52")));
            }
            button.Pressed += () => OnCardClicked(card);
            row.AddChild(button);
        }
        _handContainer.AddChild(row);
    }

    private void RebuildDecisionPanel(BattleSnapshot snapshot)
    {
        foreach (var child in _decisionContainer.GetChildren())
        {
            child.QueueFree();
        }

        if (snapshot.Rules.PendingDecision is ReleasePressureRequest release)
        {
            _decisionContainer.AddChild(TextLabel("合法泄压空间不足：先解除一个承压角。", 14, Coral));
            foreach (var angle in AngleIds.All)
            {
                if (!release.ReleasableAngles.Contains(angle))
                {
                    continue;
                }

                var button = ActionButton($"解除 {angle} 承压", Amber);
                button.Pressed += () =>
                {
                    _session.ReleasePlayerPressure(angle);
                    Refresh();
                };
                _decisionContainer.AddChild(button);
            }
        }
        else if (snapshot.Rules.PendingDecision is DischargeRequest request)
        {
            _decisionContainer.AddChild(TextLabel($"泄出 {request.RequiredAmount}°（承压角不能选择）", 14, Coral));
            var row = new HBoxContainer();
            _dischargeA = BuildDischargeSpin(row, "A", request.AvailableByAngle.A);
            _dischargeB = BuildDischargeSpin(row, "B", request.AvailableByAngle.B);
            _dischargeC = BuildDischargeSpin(row, "C", request.AvailableByAngle.C);
            _decisionContainer.AddChild(row);
            var confirm = ActionButton("确认泄压", Amber);
            confirm.Pressed += () =>
            {
                if (_session.SubmitPlayerDischarge(new DischargeAllocation(
                    (int)_dischargeA.Value,
                    (int)_dischargeB.Value,
                    (int)_dischargeC.Value)))
                {
                    Refresh();
                }
            };
            _decisionContainer.AddChild(confirm);
        }
    }

    private SpinBox BuildDischargeSpin(Container row, string label, int maximum)
    {
        row.AddChild(TextLabel(label, 14, Muted));
        var spin = new SpinBox
        {
            MinValue = 0,
            MaxValue = maximum,
            Step = 1,
            Value = 0,
            CustomMinimumSize = new Vector2(82, 44),
        };
        row.AddChild(spin);
        return spin;
    }

    private void OnCardClicked(CardInstance card)
    {
        var definition = _session.GetCardDefinition(card);
        ClearSelection();
        _selectedCard = card;
        if (definition.Id == "non_euclidean_shield")
        {
            _session.PlayCard(card, null);
            ClearSelection();
        }
        Refresh();
    }

    private void OnAngleClicked(bool enemy, AngleId angle)
    {
        if (_focusMode)
        {
            if (enemy)
            {
                return;
            }
            if (_primaryAngle is null)
            {
                _primaryAngle = angle;
                Refresh();
                return;
            }
            if (_primaryAngle == angle)
            {
                return;
            }
            if (_session.UseFocus(_primaryAngle.Value, angle, (int)_focusAmount.Value))
            {
                ClearSelection();
                Refresh();
            }
            return;
        }

        if (_selectedCard is null)
        {
            return;
        }

        var definition = _session.GetCardDefinition(_selectedCard);
        var topology = definition.Id == "topology_rebuild";
        if ((topology && enemy) || (!topology && !enemy))
        {
            return;
        }
        var needsSecondary = definition.Id is "directed_squeeze" or "topology_rebuild";
        if (_primaryAngle is null)
        {
            _primaryAngle = angle;
        }
        else if (needsSecondary && _secondaryAngle is null && _primaryAngle != angle)
        {
            _secondaryAngle = angle;
        }
        Refresh();
    }

    private void ConfirmSelectedCard()
    {
        if (_selectedCard is null)
        {
            return;
        }

        var definition = _session.GetCardDefinition(_selectedCard);
        if (definition.Id != "non_euclidean_shield" && _primaryAngle is null)
        {
            return;
        }

        var selection = definition.Id == "non_euclidean_shield"
            ? null
            : new TargetSelection(_primaryAngle ?? AngleId.A, _secondaryAngle);
        if (_session.PlayCard(_selectedCard, selection))
        {
            ClearSelection();
            Refresh();
        }
    }

    private void ToggleFocusMode()
    {
        var enable = !_focusMode;
        ClearSelection();
        _focusMode = enable;
        Refresh();
    }

    private void ClearSelection()
    {
        _selectedCard = null;
        _primaryAngle = null;
        _secondaryAngle = null;
        _focusMode = false;
    }

    private void UpdatePreview()
    {
        if (_focusMode)
        {
            _previewLabel.Text = _primaryAngle is null
                ? "专注：选择一个转出角。"
                : $"专注：从 {_primaryAngle} 转出 {(int)_focusAmount.Value}°，再选转入角。";
            return;
        }
        if (_selectedCard is null)
        {
            _previewLabel.Text = "选择一张牌查看结算预演。\n角度达到 180° 或降至 0°时立即崩坏。";
            return;
        }

        var definition = _session.GetCardDefinition(_selectedCard);
        var selection = definition.Id == "non_euclidean_shield"
            ? null
            : (_primaryAngle is null ? null : new TargetSelection(_primaryAngle.Value, _secondaryAngle));
        var preview = _session.PreviewCard(_selectedCard, selection);
        _previewLabel.Text =
            $"{definition.Name}\n{preview.Message}\n\n" +
            $"玩家 → [{preview.PlayerAngles.A}°, {preview.PlayerAngles.B}°, {preview.PlayerAngles.C}°]  " +
            $"护盾 {preview.PlayerShield}  过载 {preview.PlayerOverload}\n" +
            $"敌人 → [{preview.EnemyAngles.A}°, {preview.EnemyAngles.B}°, {preview.EnemyAngles.C}°]  " +
            $"护盾 {preview.EnemyShield}  过载 {preview.EnemyOverload}";
        _previewLabel.AddThemeColorOverride("font_color", preview.IsValid ? Ink : Amber);
    }

    private void UpdateAngleButtons(BattleSnapshot snapshot)
    {
        foreach (var ((enemy, angle), button) in _angleButtons)
        {
            var combatant = enemy ? snapshot.Rules.Enemy : snapshot.Rules.Player;
            button.Text = $"{angle}\n{combatant.Angles[angle]}°";
            button.Disabled = snapshot.Rules.Result != BattleResult.Ongoing;
            var selected = _primaryAngle == angle || _secondaryAngle == angle;
            button.AddThemeStyleboxOverride("normal", selected ? SurfaceStyle(new Color("#4B4A39")) : SurfaceStyle(SurfaceRaised));
            button.AddThemeColorOverride("font_color", combatant.IsCollapsed ? Coral : (enemy ? Coral : Cyan));
        }
    }

    private static string FormatStats(CombatantState combatant) =>
        $"A {combatant.Angles.A}°   B {combatant.Angles.B}°   C {combatant.Angles.C}°\n" +
        $"护盾 {combatant.StructuralShield}   过载 {combatant.Overload}   承压 {FormatPressure(combatant.Pressure)}";

    private static string FormatPressure(PressureMask pressure) => pressure == PressureMask.None
        ? "—"
        : string.Join(" ", AngleIds.All.Where(angle => pressure.Contains(angle)).Select(angle => angle.ToString()));

    private static string PhaseText(TurnPhase phase, BattleResult result) => result switch
    {
        BattleResult.PlayerWon => "战斗胜利",
        BattleResult.EnemyWon => "战斗失败",
        _ => phase switch
        {
            TurnPhase.PlayerAction => "玩家行动",
            TurnPhase.PlayerDischarge => "玩家泄压",
            TurnPhase.EnemyAction => "敌人行动",
            TurnPhase.EnemyDischarge => "敌人泄压",
            _ => "准备中",
        },
    };

    private static Label TextLabel(string text, int size, Color color)
    {
        var label = new Label
        {
            Text = text,
            CustomMinimumSize = new Vector2(0, Math.Max(28, size + 12)),
        };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    private static Button ActionButton(string text, Color accent)
    {
        var button = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(100, 44),
            FocusMode = FocusModeEnum.All,
            TooltipText = text.Split('\n')[0],
        };
        button.AddThemeFontSizeOverride("font_size", 15);
        button.AddThemeColorOverride("font_color", Ink);
        button.AddThemeColorOverride("font_hover_color", Ink);
        button.AddThemeStyleboxOverride("normal", SurfaceStyle(SurfaceRaised));
        button.AddThemeStyleboxOverride("hover", SurfaceStyle(accent.Darkened(0.62f)));
        button.AddThemeStyleboxOverride("pressed", SurfaceStyle(accent.Darkened(0.45f)));
        button.AddThemeStyleboxOverride("disabled", SurfaceStyle(new Color("#20252F")));
        button.ButtonDown += () => AnimateButtonScale(button, new Vector2(0.96f, 0.96f));
        button.ButtonUp += () => AnimateButtonScale(button, Vector2.One);
        return button;
    }

    private static void AnimateButtonScale(Button button, Vector2 target)
    {
        var tween = button.CreateTween();
        tween.SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(button, "scale", target, 0.08);
    }

    private static StyleBoxFlat SurfaceStyle(Color color) => new()
    {
        BgColor = color,
        CornerRadiusTopLeft = 8,
        CornerRadiusTopRight = 8,
        CornerRadiusBottomLeft = 8,
        CornerRadiusBottomRight = 8,
        ShadowColor = new Color(0, 0, 0, 0.28f),
        ShadowSize = 5,
        ContentMarginLeft = 14,
        ContentMarginTop = 12,
        ContentMarginRight = 14,
        ContentMarginBottom = 12,
    };

    private static Theme BuildTheme() => new() { DefaultFontSize = 16 };
}
