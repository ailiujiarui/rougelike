using TriangleBrawl.Core.Model;
using TriangleBrawl.Core.Realtime;

namespace TriangleBrawl.Game.Shooter;

public enum TheoremSchool { None, Euclid, NonEuclid, Fractal }
public enum TheoremRarity { Common, Rare, Synergy }
public enum TheoremCardType { SchoolUpgrade, Passive, Active, Synergy }
public enum ActiveSlot { Q, E }

public sealed record TheoremCardDefinition(
    string Id,
    TheoremSchool School,
    string Name,
    string Description,
    TheoremCardType Type = TheoremCardType.SchoolUpgrade,
    TheoremRarity Rarity = TheoremRarity.Common,
    TheoremSchool SecondarySchool = TheoremSchool.None,
    float CooldownSeconds = 0f);

public readonly record struct TheoremShotModifiers(
    bool IsOverload,
    bool PrecisionInjection,
    bool SplitOnHit,
    int SplitCount,
    float SpeedScale);

public readonly record struct TheoremVisualFeedback(int FractalScale, bool PrecisionReady);

public sealed class TheoremBuild
{
    public const int MaxLevel = 3;
    private readonly Dictionary<TheoremSchool, int> _levels = new();
    private readonly HashSet<string> _ownedModules = new(StringComparer.Ordinal);
    private readonly Dictionary<ActiveSlot, string> _activeSlots = new();
    private int _shotCount;
    private int _euclidVertexStreak;
    private bool _precisionReady;
    private AngleId? _lastFractalVertex;
    private int _fractalScale;

    public event Action<TheoremVisualFeedback>? VisualFeedbackChanged;
    public event Action? BuildChanged;

    public static IReadOnlyDictionary<string, TheoremCardDefinition> Definitions { get; } =
        CreateDefinitions().ToDictionary(card => card.Id, StringComparer.Ordinal);

    public int this[TheoremSchool school] => _levels.GetValueOrDefault(school);
    public int ActiveSchoolCount => _levels.Count(pair => pair.Value > 0);
    public int FractalScale => _fractalScale;
    public IReadOnlySet<string> OwnedModules => _ownedModules;
    public string? this[ActiveSlot slot] => _activeSlots.GetValueOrDefault(slot);

    public IReadOnlyList<TheoremCardDefinition> GetRewards(int round = 0) =>
        GetRewards(seed: 314159, floor: Math.Max(1, round + 1), elite: false);

    public IReadOnlyList<TheoremCardDefinition> GetRewards(int seed, int floor, bool elite)
    {
        var candidates = Definitions.Values.Where(IsRewardEligible).ToList();
        if (candidates.Count <= 3) return candidates.OrderBy(card => card.Id, StringComparer.Ordinal).ToArray();

        var selected = new List<TheoremCardDefinition>(3);
        var primary = new[] { TheoremSchool.Euclid, TheoremSchool.NonEuclid, TheoremSchool.Fractal }
            .OrderByDescending(school => this[school]).ThenBy(school => school)
            .FirstOrDefault(school => this[school] < MaxLevel);
        AddFirst(selected, candidates.Where(card => card.Type == TheoremCardType.SchoolUpgrade && card.School == primary), seed, floor, 11);
        AddFirst(selected, candidates.Where(card => card.Type == TheoremCardType.Active), seed, floor, 23);
        AddFirst(selected, candidates.Where(card => card.Type == TheoremCardType.Synergy), seed, floor, 37);

        var ordered = candidates.Where(card => selected.All(existing => existing.Id != card.Id))
            .OrderBy(card => Score(card, seed, floor, elite)).ThenBy(card => card.Id, StringComparer.Ordinal);
        selected.AddRange(ordered.Take(3 - selected.Count));
        return selected;
    }

    public bool TryUpgradeSchool(TheoremSchool school)
    {
        if (school == TheoremSchool.None || this[school] >= MaxLevel) return false;
        _levels[school] = this[school] + 1;
        BuildChanged?.Invoke();
        return true;
    }

    public bool ApplyCard(string id)
    {
        id = LegacyId(id);
        if (!Definitions.TryGetValue(id, out var card) || !IsRewardEligible(card)) return false;
        if (card.Type == TheoremCardType.SchoolUpgrade) return TryUpgradeSchool(card.School);
        _ownedModules.Add(id);
        if (card.Type == TheoremCardType.Active && !_activeSlots.Values.Contains(id, StringComparer.Ordinal))
        {
            if (!_activeSlots.ContainsKey(ActiveSlot.Q)) _activeSlots[ActiveSlot.Q] = id;
            else if (!_activeSlots.ContainsKey(ActiveSlot.E)) _activeSlots[ActiveSlot.E] = id;
        }
        BuildChanged?.Invoke();
        return true;
    }

    public bool EquipActive(ActiveSlot slot, string id)
    {
        if (!_ownedModules.Contains(id) || !Definitions.TryGetValue(id, out var definition)
            || definition.Type != TheoremCardType.Active) return false;
        var other = slot == ActiveSlot.Q ? ActiveSlot.E : ActiveSlot.Q;
        if (_activeSlots.GetValueOrDefault(other) == id) _activeSlots.Remove(other);
        _activeSlots[slot] = id;
        BuildChanged?.Invoke();
        return true;
    }

    public bool Has(string id) => _ownedModules.Contains(id);

    public TheoremShotModifiers PrepareShot()
    {
        _shotCount++;
        var nonEuclidInterval = this[TheoremSchool.NonEuclid] switch { >= 3 => 6, 2 => 7, 1 => 8, _ => 0 };
        var overload = nonEuclidInterval > 0 && _shotCount % nonEuclidInterval == 0;
        var split = this[TheoremSchool.Fractal] > 0 && _shotCount % 4 == 0;
        var splitCount = split && this[TheoremSchool.Fractal] >= 2 && _fractalScale >= 3 ? 3 : 2;
        if (splitCount == 3) { _fractalScale = 0; EmitVisualFeedback(); }
        var precision = _precisionReady;
        _precisionReady = false;
        var speedScale = this[TheoremSchool.Fractal] >= 3 ? .88f : 1f;
        if (overload && this[TheoremSchool.NonEuclid] >= 2) speedScale *= 1.18f;
        return new TheoremShotModifiers(overload, precision, split, splitCount, speedScale);
    }

    public void ReportHit(HitPrecision precision, AngleId vertex, bool isSplit)
    {
        if (!isSplit && this[TheoremSchool.Euclid] > 0)
        {
            _euclidVertexStreak = precision == HitPrecision.Vertex ? _euclidVertexStreak + 1 : 0;
            if (_euclidVertexStreak >= 3) { _euclidVertexStreak = 0; _precisionReady = true; EmitVisualFeedback(); }
        }
        if (this[TheoremSchool.Fractal] >= 2 && precision == HitPrecision.Vertex && _lastFractalVertex != vertex)
        {
            _fractalScale = Math.Min(3, _fractalScale + 1); _lastFractalVertex = vertex; EmitVisualFeedback();
        }
    }

    public string HudSummary()
    {
        var schools = new[] { Label(TheoremSchool.Euclid,"欧氏"), Label(TheoremSchool.NonEuclid,"非欧"), Label(TheoremSchool.Fractal,"分形") }
            .Where(label => label.Length > 0);
        return string.Join("  ", schools);
    }

    public void Reset()
    {
        _levels.Clear(); _ownedModules.Clear(); _activeSlots.Clear(); _shotCount = 0; ResetRoomCounters(); BuildChanged?.Invoke();
    }

    public void ResetRoomCounters()
    {
        _euclidVertexStreak = 0; _precisionReady = false; _lastFractalVertex = null; _fractalScale = 0; EmitVisualFeedback();
    }

    public bool ConsumeMaximumFractalScale()
    {
        if (_fractalScale < 3) return false;
        _fractalScale = 0;
        EmitVisualFeedback();
        return true;
    }

    private bool IsRewardEligible(TheoremCardDefinition card)
    {
        if (card.Type == TheoremCardType.SchoolUpgrade)
        {
            var expectedLevel = card.Id.EndsWith("_2", StringComparison.Ordinal) ? 1
                : card.Id.EndsWith("_3", StringComparison.Ordinal) ? 2 : 0;
            return this[card.School] == expectedLevel && this[card.School] < MaxLevel;
        }
        if (_ownedModules.Contains(card.Id)) return false;
        if (card.Type == TheoremCardType.Synergy)
            return this[card.School] > 0 && this[card.SecondarySchool] > 0;
        return card.School == TheoremSchool.None || this[card.School] > 0;
    }

    private static void AddFirst(List<TheoremCardDefinition> selected, IEnumerable<TheoremCardDefinition> source,
        int seed, int floor, int salt)
    {
        var card = source.OrderBy(candidate => Score(candidate, seed, floor, false) + salt).FirstOrDefault();
        if (card is not null && selected.All(existing => existing.Id != card.Id)) selected.Add(card);
    }

    private static int Score(TheoremCardDefinition card, int seed, int floor, bool elite)
    {
        unchecked
        {
            var hash = seed * 397 ^ floor * 7919 ^ StableHash(card.Id);
            if (elite && card.Rarity != TheoremRarity.Common) hash -= int.MaxValue / 4;
            return hash & int.MaxValue;
        }
    }

    private static int StableHash(string value)
    {
        unchecked
        {
            var hash = 17;
            foreach (var character in value) hash = hash * 31 + character;
            return hash;
        }
    }

    private static string LegacyId(string id) => id switch
    {
        "euclid_axiom" => "euclid_1",
        "euclid_parallel" => "euclid_2",
        "euclid_sum" => "euclid_3",
        "noneuclid_core" => "noneuclid_1",
        "noneuclid_riemann" => "noneuclid_2",
        "noneuclid_curvature" => "noneuclid_3",
        "fractal_seed" => "fractal_1",
        "fractal_similarity" => "fractal_2",
        "fractal_cantor" => "fractal_3",
        _ => id,
    };

    private void EmitVisualFeedback() => VisualFeedbackChanged?.Invoke(new TheoremVisualFeedback(_fractalScale, _precisionReady));
    private string Label(TheoremSchool school, string name) => this[school] > 0 ? $"{name} Lv.{this[school]}" : string.Empty;

    private static IEnumerable<TheoremCardDefinition> CreateDefinitions()
    {
        yield return new("euclid_1",TheoremSchool.Euclid,"公理针","连续精确命中蓄积守恒注入");
        yield return new("euclid_2",TheoremSchool.Euclid,"平行公设","精准注入获得穿透轨迹");
        yield return new("euclid_3",TheoremSchool.Euclid,"内角和定理","危险角触发装填与闪避回收",Rarity:TheoremRarity.Rare);
        yield return new("noneuclid_1",TheoremSchool.NonEuclid,"过载核心","周期生成不守恒过载弹");
        yield return new("noneuclid_2",TheoremSchool.NonEuclid,"黎曼缺口","缩短过载间隔并转移压力");
        yield return new("noneuclid_3",TheoremSchool.NonEuclid,"裂隙针","自身过载武装下一次闪避",Rarity:TheoremRarity.Rare);
        yield return new("fractal_1",TheoremSchool.Fractal,"分形之种","每第 4 发命中分裂为双弹");
        yield return new("fractal_2",TheoremSchool.Fractal,"相似变换","切换顶点积累尺度");
        yield return new("fractal_3",TheoremSchool.Fractal,"递归回响","多目标命中回收射击节奏",Rarity:TheoremRarity.Rare);
        yield return new("active_bisector",TheoremSchool.Euclid,"角平分线","转移目标最大角的部分度数",TheoremCardType.Active,TheoremRarity.Rare,CooldownSeconds:10f);
        yield return new("active_riemann",TheoremSchool.NonEuclid,"黎曼曲面","生成汇聚弹道的曲率场",TheoremCardType.Active,TheoremRarity.Rare,CooldownSeconds:12f);
        yield return new("active_similarity",TheoremSchool.Fractal,"相似迭代","接下来三发生成相似副本",TheoremCardType.Active,TheoremRarity.Rare,CooldownSeconds:11f);
        yield return new("euclid_error",TheoremSchool.Euclid,"精确误差","强化顶点收益并承担锐角风险",TheoremCardType.Passive);
        yield return new("noneuclid_measure",TheoremSchool.NonEuclid,"不可公度量","强化异形压力的持续性",TheoremCardType.Passive);
        yield return new("fractal_scale",TheoremSchool.Fractal,"尺度跃迁","扩大递归覆盖并降低弹速",TheoremCardType.Passive);
        yield return new("synergy_hyperbolic",TheoremSchool.Euclid,"双曲平行","穿透后的守恒弹改为过载",TheoremCardType.Synergy,TheoremRarity.Synergy,TheoremSchool.NonEuclid);
        yield return new("synergy_midline",TheoremSchool.Euclid,"中位线定理","分形身体命中均分到相邻顶点",TheoremCardType.Synergy,TheoremRarity.Synergy,TheoremSchool.Fractal);
        yield return new("synergy_recursive_curvature",TheoremSchool.NonEuclid,"递归曲率","过载分裂沿曲率弯向相邻顶点",TheoremCardType.Synergy,TheoremRarity.Synergy,TheoremSchool.Fractal);
    }
}
