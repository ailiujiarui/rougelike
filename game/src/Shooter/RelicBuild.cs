namespace TriangleBrawl.Game.Shooter;

public enum RelicRarity { Common, Rare, Boss }

public sealed record RelicDefinition(string Id, string Name, string Description, RelicRarity Rarity);

public sealed class RelicBuild
{
    private readonly HashSet<string> _owned = new(StringComparer.Ordinal);
    public IReadOnlySet<string> Owned => _owned;
    public event Action? Changed;

    public static IReadOnlyDictionary<string, RelicDefinition> Definitions { get; } = new Dictionary<string, RelicDefinition>(StringComparer.Ordinal)
    {
        ["relic_protractor"] = new("relic_protractor", "校准量角器", "每次专注的最大调整量 +3°。", RelicRarity.Common),
        ["relic_bent_ruler"] = new("relic_bent_ruler", "弯曲的尺", "身体命中倍率从 70% 提高到 85%。", RelicRarity.Common),
        ["relic_noneuclid_shard"] = new("relic_noneuclid_shard", "非欧碎片", "每房首次自身进入过载时，Q/E 冷却各减少 2 秒。", RelicRarity.Rare),
        ["relic_fractal_prism"] = new("relic_fractal_prism", "分形棱镜", "分裂与相似副本效果 +10%，副本弹速额外 -8%。", RelicRarity.Rare),
        ["relic_mobius"] = new("relic_mobius", "莫比乌斯环", "每房首次闪避结束时发射一枚 50% 守恒回返弹。", RelicRarity.Rare),
        ["relic_parallel_intersector"] = new("relic_parallel_intersector", "平行线交汇器", "每房一次，将致命正向溢出转嫁给最近敌人的最大角。", RelicRarity.Boss),
    };

    public bool Has(string id) => _owned.Contains(id);
    public bool Add(string id)
    {
        if (!Definitions.ContainsKey(id) || !_owned.Add(id)) return false;
        Changed?.Invoke();
        return true;
    }
    public void Reset() { _owned.Clear(); Changed?.Invoke(); }
}
