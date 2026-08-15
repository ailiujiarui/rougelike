using System.Collections.Immutable;
using TriangleBrawl.Core.Commands;
using TriangleBrawl.Core.Effects;
using TriangleBrawl.Core.Model;
using TriangleBrawl.Core.Random;
using TriangleBrawl.Core.Resolution;

namespace TriangleBrawl.Game.Application;

public enum EnemyKind
{
    DriftTriangle,
    UnstableTriangle,
}

public enum CardKind
{
    Attack,
    Skill,
}

public enum TargetMode
{
    EnemyAnyAngle,
    Self,
    OtherEnemyAngle,
}

public sealed record CardDefinition(
    string Id,
    string Name,
    string Description,
    int Cost,
    CardKind Kind,
    TargetMode TargetMode,
    bool Exhaust = false);

public sealed record CardInstance(int InstanceId, string DefinitionId);

public sealed record EnemyIntent(
    string Name,
    string Description,
    AngleId? Target,
    bool IsOverload,
    int Amount);

public sealed record TargetSelection(AngleId Primary, AngleId? Secondary = null);

public sealed record PreviewOutcome(
    bool IsValid,
    TriangleAngles PlayerAngles,
    TriangleAngles EnemyAngles,
    int PlayerShield,
    int EnemyShield,
    int PlayerOverload,
    int EnemyOverload,
    PressureMask PlayerPressure,
    PressureMask EnemyPressure,
    string Message);

public sealed record BattleSnapshot(
    BattleState Rules,
    ImmutableArray<CardInstance> Hand,
    int Energy,
    int FocusRemaining,
    int TurnNumber,
    EnemyKind EnemyKind,
    EnemyIntent Intent,
    string Message,
    bool AwaitingPlayerDecision);

public static class CardCatalog
{
    private static readonly IReadOnlyDictionary<string, CardDefinition> Definitions =
        new Dictionary<string, CardDefinition>(StringComparer.Ordinal)
        {
            ["acute_injection"] = new(
                "acute_injection",
                "锐角注入",
                "目标角 +6°，其余两角各 -3°。守恒。",
                1,
                CardKind.Attack,
                TargetMode.EnemyAnyAngle),
            ["directed_squeeze"] = new(
                "directed_squeeze",
                "定向挤压",
                "目标角 +6°，选择另一角 -6°。守恒。",
                1,
                CardKind.Attack,
                TargetMode.OtherEnemyAngle),
            ["non_euclidean_shield"] = new(
                "non_euclidean_shield",
                "非欧护盾",
                "获得 8 点结构护盾。",
                1,
                CardKind.Skill,
                TargetMode.Self),
            ["topology_rebuild"] = new(
                "topology_rebuild",
                "拓扑重组",
                "交换自身两个角，并获得 3 点结构护盾。",
                1,
                CardKind.Skill,
                TargetMode.Self),
            ["overload_strike"] = new(
                "overload_strike",
                "过载冲击",
                "目标角 +12°过载。消耗。",
                2,
                CardKind.Attack,
                TargetMode.EnemyAnyAngle,
                true),
        };

    public static CardDefinition Get(string id) => Definitions.TryGetValue(id, out var definition)
        ? definition
        : throw new KeyNotFoundException($"Unknown card definition '{id}'.");

    public static IReadOnlyList<CardInstance> CreateStarterDeck()
    {
        var ids = new[]
        {
            "acute_injection", "acute_injection", "acute_injection", "acute_injection",
            "directed_squeeze", "directed_squeeze",
            "non_euclidean_shield", "non_euclidean_shield",
            "topology_rebuild", "overload_strike",
        };
        return ids.Select((id, index) => new CardInstance(index + 1, id)).ToArray();
    }
}

public sealed class BattleSession
{
    private readonly BattleResolver _resolver = new();
    private readonly List<CardInstance> _drawPile = new();
    private readonly List<CardInstance> _discardPile = new();
    private readonly List<CardInstance> _hand = new();
    private RandomState _random;
    private int _energy;
    private int _focusRemaining;
    private int _turnNumber;
    private int _enemyStep;
    private EnemyKind _enemyKind;
    private BattleState _rules = null!;
    private string _message = string.Empty;
    private EnemyIntent _intent = null!;

    public BattleSession(EnemyKind enemyKind = EnemyKind.DriftTriangle, ulong seed = 20260811)
    {
        Start(enemyKind, seed);
    }

    public BattleSnapshot Snapshot => new(
        _rules,
        _hand.ToImmutableArray(),
        _energy,
        _focusRemaining,
        _turnNumber,
        _enemyKind,
        _intent,
        _message,
        _rules.PendingDecision is not null);

    public void Start(EnemyKind enemyKind, ulong seed)
    {
        _enemyKind = enemyKind;
        _random = RandomState.FromSeed(seed);
        _turnNumber = 1;
        _enemyStep = 0;
        _energy = 3;
        _focusRemaining = 5;
        _drawPile.Clear();
        _discardPile.Clear();
        _hand.Clear();

        var enemyAngles = enemyKind == EnemyKind.DriftTriangle
            ? new TriangleAngles(60, 60, 60)
            : new TriangleAngles(20, 75, 85);
        _rules = BattleState.Create(
            CombatantState.Create(CombatantId.Player, new TriangleAngles(60, 60, 60)),
            CombatantState.Create(CombatantId.Enemy, enemyAngles));
        _drawPile.AddRange(CardCatalog.CreateStarterDeck());
        Shuffle(_drawPile);
        DrawToFive();
        _intent = BuildNextIntent();
        _message = $"第 {_turnNumber} 回合。选择一张牌开始。";
    }

    public CardDefinition GetCardDefinition(CardInstance card) => CardCatalog.Get(card.DefinitionId);

    public PreviewOutcome PreviewCard(CardInstance card, TargetSelection? selection)
    {
        if (!_hand.Any(candidate => candidate.InstanceId == card.InstanceId))
        {
            return Preview("这张牌不在手牌中。");
        }

        var definition = GetCardDefinition(card);
        if (_rules.Phase != TurnPhase.PlayerAction)
        {
            return Preview("当前不是玩家行动阶段。");
        }

        if (_energy < definition.Cost)
        {
            return Preview("PE 不足。");
        }

        if (!TryBuildEffects(definition, selection, _rules, out var effects, out var error))
        {
            return Preview(error);
        }

        var previewState = _rules;
        foreach (var effect in effects)
        {
            var result = _resolver.Resolve(
                previewState,
                new ResolveEffectCommand(CombatantId.Player, GetTarget(definition), effect),
                ResolutionMode.Preview);
            if (!result.IsValid)
            {
                return Preview(result.ValidationErrors.FirstOrDefault() ?? "这张牌当前无法使用。");
            }

            previewState = result.ResultState;
        }

        return new PreviewOutcome(
            true,
            previewState.Player.Angles,
            previewState.Enemy.Angles,
            previewState.Player.StructuralShield,
            previewState.Enemy.StructuralShield,
            previewState.Player.Overload,
            previewState.Enemy.Overload,
            previewState.Player.Pressure,
            previewState.Enemy.Pressure,
            "确认出牌");
    }

    public bool PlayCard(CardInstance card, TargetSelection? selection)
    {
        var definition = GetCardDefinition(card);
        if (!TryBuildEffects(definition, selection, _rules, out var effects, out var error))
        {
            _message = error;
            return false;
        }

        var previewState = _rules;
        foreach (var effect in effects)
        {
            var preview = _resolver.Resolve(
                previewState,
                new ResolveEffectCommand(CombatantId.Player, GetTarget(definition), effect),
                ResolutionMode.Preview);
            if (!preview.IsValid)
            {
                _message = preview.ValidationErrors.FirstOrDefault() ?? "这张牌当前无法使用。";
                return false;
            }

            previewState = preview.ResultState;
        }

        foreach (var effect in effects)
        {
            var result = _resolver.Resolve(
                _rules,
                new ResolveEffectCommand(CombatantId.Player, GetTarget(definition), effect));
            if (!result.IsValid)
            {
                _message = result.ValidationErrors.FirstOrDefault() ?? "出牌失败。";
                return false;
            }

            _rules = result.ResultState;
        }

        _energy -= definition.Cost;
        _hand.RemoveAll(candidate => candidate.InstanceId == card.InstanceId);
        if (!definition.Exhaust)
        {
            _discardPile.Add(card);
        }

        _message = $"已施放「{definition.Name}」。";
        return true;
    }

    public bool UseFocus(AngleId from, AngleId to, int amount)
    {
        if (_rules.Phase != TurnPhase.PlayerAction)
        {
            _message = "当前不能使用专注。";
            return false;
        }

        var player = _rules.Player;
        if (from == to || amount <= 0 || amount > _focusRemaining || player.Angles[from] - amount < 1)
        {
            _message = "专注需要选择不同角，且不能让角度降至 0°。";
            return false;
        }

        var effect = AngleEffect.Conserved(
            "focus",
            false,
            new AngleDelta(from, -amount),
            new AngleDelta(to, amount));
        var result = _resolver.Resolve(
            _rules,
            new ResolveEffectCommand(CombatantId.Player, CombatantId.Player, effect));
        if (!result.IsValid)
        {
            _message = result.ValidationErrors.FirstOrDefault() ?? "专注失败。";
            return false;
        }

        _rules = result.ResultState;
        _focusRemaining -= amount;
        _message = $"专注转移 {amount}°。";
        return true;
    }

    public bool EndTurn()
    {
        if (_rules.Phase != TurnPhase.PlayerAction)
        {
            _message = "当前不能结束玩家回合。";
            return false;
        }

        var result = _resolver.Resolve(_rules, new EndOwnedTurnCommand(CombatantId.Player));
        if (!result.IsValid)
        {
            _message = result.ValidationErrors.FirstOrDefault() ?? "无法结束回合。";
            return false;
        }

        _rules = result.ResultState;
        if (_rules.PendingDecision is not null)
        {
            _message = "过载需要泄压。";
            return true;
        }

        ExecuteEnemyTurn();
        return true;
    }

    public bool SubmitPlayerDischarge(DischargeAllocation allocation)
    {
        if (_rules.PendingDecision is not DischargeRequest request || request.Owner != CombatantId.Player)
        {
            _message = "当前没有玩家泄压请求。";
            return false;
        }

        var result = _resolver.Resolve(
            _rules,
            new SubmitDischargeCommand(CombatantId.Player, allocation));
        if (!result.IsValid)
        {
            _message = result.ValidationErrors.FirstOrDefault() ?? "泄压分配无效。";
            return false;
        }

        _rules = result.ResultState;
        _message = "泄压完成。";
        ExecuteEnemyTurn();
        return true;
    }

    public bool ReleasePlayerPressure(AngleId angle)
    {
        if (_rules.PendingDecision is not ReleasePressureRequest request || request.Owner != CombatantId.Player)
        {
            _message = "当前没有可解除的承压角。";
            return false;
        }

        var result = _resolver.Resolve(_rules, new ReleasePressureCommand(CombatantId.Player, angle));
        if (!result.IsValid)
        {
            _message = result.ValidationErrors.FirstOrDefault() ?? "不能解除这个承压角。";
            return false;
        }

        _rules = result.ResultState;
        _message = _rules.PendingDecision is null ? "承压解除，继续泄压。" : "请选择泄压分配。";
        return true;
    }

    private void ExecuteEnemyTurn()
    {
        if (_rules.Result != BattleResult.Ongoing || _rules.Phase != TurnPhase.EnemyAction)
        {
            return;
        }

        var effect = BuildEnemyEffect();
        var target = _intent.Name == "不稳定护盾" ? CombatantId.Enemy : CombatantId.Player;
        var result = _resolver.Resolve(
            _rules,
            new ResolveEffectCommand(CombatantId.Enemy, target, effect));
        if (!result.IsValid)
        {
            _message = result.ValidationErrors.FirstOrDefault() ?? "敌人行动失败。";
            return;
        }

        _rules = result.ResultState;
        if (_rules.Result != BattleResult.Ongoing)
        {
            _message = _rules.Result == BattleResult.PlayerWon ? "敌人崩坏。" : "你的三角形崩坏了。";
            return;
        }

        var enemyEnd = _resolver.Resolve(_rules, new EndOwnedTurnCommand(CombatantId.Enemy));
        _rules = enemyEnd.ResultState;
        if (_rules.Result != BattleResult.Ongoing)
        {
            _message = _rules.Result == BattleResult.PlayerWon ? "敌人在泄压时崩坏。" : "你的三角形崩坏了。";
            return;
        }

        if (_rules.PendingDecision is DischargeRequest request && request.Owner == CombatantId.Enemy)
        {
            var allocation = ChooseEnemyDischarge(request);
            var discharge = _resolver.Resolve(
                _rules,
                new SubmitDischargeCommand(CombatantId.Enemy, allocation));
            _rules = discharge.ResultState;
        }

        if (_rules.Result != BattleResult.Ongoing)
        {
            _message = _rules.Result == BattleResult.PlayerWon ? "敌人在泄压时崩坏。" : "你的三角形崩坏了。";
            return;
        }

        _turnNumber++;
        _energy = 3;
        _focusRemaining = 5;
        DrawToFive();
        _intent = BuildNextIntent();
        _message = $"第 {_turnNumber} 回合。敌人意图：{_intent.Name}。";
    }

    private BattleEffect BuildEnemyEffect()
    {
        if (_intent.Name == "不稳定护盾")
        {
            return BuildEnemyEffectForShield();
        }

        var target = _intent.Target ?? LargestAngle(_rules.Player.Angles);
        if (_enemyKind == EnemyKind.DriftTriangle)
        {
            var donors = AngleIds.All.Where(angle => angle != target).ToArray();
            return AngleEffect.Conserved(
                "enemy_drift_attack",
                true,
                new AngleDelta(target, _intent.Amount),
                new AngleDelta(donors[0], -_intent.Amount / 2),
                new AngleDelta(donors[1], -(_intent.Amount - _intent.Amount / 2)));
        }

        return AngleEffect.Overload("enemy_overload_attack", true, new AngleDelta(target, _intent.Amount));
    }

    private EnemyIntent BuildNextIntent()
    {
        if (_enemyKind == EnemyKind.DriftTriangle)
        {
            var target = LargestAngle(_rules.Player.Angles);
            return new EnemyIntent("漂移注入", $"玩家 {target} 角 +6°，另外两角各 -3°。", target, false, 6);
        }

        if (_enemyStep++ % 2 == 0)
        {
            var target = LargestAngle(_rules.Player.Angles);
            return new EnemyIntent("不稳定过载", $"玩家 {target} 角 +10°过载。", target, true, 10);
        }

        return new EnemyIntent("不稳定护盾", "敌人获得 6 点结构护盾。", null, false, 6);
    }

    private BattleEffect BuildEnemyEffectForShield()
    {
        return new GrantShieldEffect("enemy_shield", _intent.Amount);
    }

    private bool TryBuildEffects(
        CardDefinition definition,
        TargetSelection? selection,
        BattleState state,
        out IReadOnlyList<BattleEffect> effects,
        out string error)
    {
        effects = Array.Empty<BattleEffect>();
        error = string.Empty;
        if (definition.TargetMode != TargetMode.Self && selection is null)
        {
            error = "请选择一个目标角。";
            return false;
        }

        var target = selection?.Primary ?? AngleId.A;
        switch (definition.Id)
        {
            case "acute_injection":
                var donors = AngleIds.All.Where(angle => angle != target).ToArray();
                effects = new BattleEffect[]
                {
                    AngleEffect.Conserved("acute_injection", true,
                        new AngleDelta(target, 6),
                        new AngleDelta(donors[0], -3),
                        new AngleDelta(donors[1], -3)),
                };
                return true;
            case "directed_squeeze":
                if (selection?.Secondary is null || selection.Secondary == target)
                {
                    error = "定向挤压需要选择另一个承压角。";
                    return false;
                }

                effects = new BattleEffect[]
                {
                    AngleEffect.Conserved("directed_squeeze", true,
                        new AngleDelta(target, 6),
                        new AngleDelta(selection.Secondary.Value, -6)),
                };
                return true;
            case "non_euclidean_shield":
                effects = new BattleEffect[] { new GrantShieldEffect("non_euclidean_shield", 8) };
                return true;
            case "topology_rebuild":
                if (selection?.Secondary is null || selection.Secondary == target)
                {
                    error = "拓扑重组需要选择自身的两个不同角。";
                    return false;
                }

                var first = state.Player.Angles[target];
                var second = state.Player.Angles[selection.Secondary.Value];
                var swapEffects = new List<BattleEffect>();
                if (first != second)
                {
                    swapEffects.Add(AngleEffect.Conserved(
                        "topology_rebuild",
                        false,
                        new AngleDelta(target, second - first),
                        new AngleDelta(selection.Secondary.Value, first - second)));
                }

                swapEffects.Add(new GrantShieldEffect("topology_rebuild_shield", 3));
                effects = swapEffects;
                return true;
            case "overload_strike":
                effects = new BattleEffect[]
                {
                    AngleEffect.Overload("overload_strike", true, new AngleDelta(target, 12)),
                };
                return true;
            default:
                error = "未知卡牌。";
                return false;
        }
    }

    private CombatantId GetTarget(CardDefinition definition) =>
        definition.TargetMode == TargetMode.Self ? CombatantId.Player : CombatantId.Enemy;

    private PreviewOutcome Preview(string message) => new(
        false,
        _rules.Player.Angles,
        _rules.Enemy.Angles,
        _rules.Player.StructuralShield,
        _rules.Enemy.StructuralShield,
        _rules.Player.Overload,
        _rules.Enemy.Overload,
        _rules.Player.Pressure,
        _rules.Enemy.Pressure,
        message);

    private DischargeAllocation ChooseEnemyDischarge(DischargeRequest request)
    {
        var remaining = request.RequiredAmount;
        var values = new int[3];
        foreach (var angle in AngleIds.All.OrderByDescending(angle => request.AvailableByAngle[angle]))
        {
            var amount = Math.Min(remaining, request.AvailableByAngle[angle]);
            values[(int)angle] = amount;
            remaining -= amount;
        }

        return new DischargeAllocation(values[0], values[1], values[2]);
    }

    private static AngleId LargestAngle(TriangleAngles angles) =>
        AngleIds.All.OrderByDescending(angle => angles[angle]).ThenBy(angle => angle).First();

    private void DrawToFive()
    {
        while (_hand.Count < 5)
        {
            if (_drawPile.Count == 0)
            {
                if (_discardPile.Count == 0)
                {
                    break;
                }

                _drawPile.AddRange(_discardPile);
                _discardPile.Clear();
                Shuffle(_drawPile);
            }

            var card = _drawPile[^1];
            _drawPile.RemoveAt(_drawPile.Count - 1);
            _hand.Add(card);
        }
    }

    private void Shuffle(IList<CardInstance> cards)
    {
        for (var index = cards.Count - 1; index > 0; index--)
        {
            var random = DeterministicRandom.NextInt(_random, 0, index + 1);
            _random = random.State;
            (cards[index], cards[random.Value]) = (cards[random.Value], cards[index]);
        }
    }
}
