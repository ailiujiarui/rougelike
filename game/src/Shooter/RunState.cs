using Godot;

namespace TriangleBrawl.Game.Shooter;

public enum TowerNodeType
{
    Combat,
    Event,
    Elite,
    Rest,
    Boss,
    Shop,
    Chest,
}

public enum RunResult
{
    InProgress,
    Victory,
    Defeat,
}

public sealed record EnemySpawnDefinition(EnemyDefinition Enemy, Vector2 Position, float Delay = 0f);

public sealed record EncounterDefinition(
    string Id,
    string Name,
    IReadOnlyList<EnemySpawnDefinition> Enemies,
    bool IsElite = false,
    bool IsBoss = false);

public sealed record TowerNodeDefinition(
    string Id,
    int Floor,
    TowerNodeType Type,
    string Name,
    string? EncounterId,
    IReadOnlyList<string> NextIds);

public readonly record struct RoomModifiers(
    int ShieldDegrees,
    int InitialOverloadDegrees,
    float FireRateScale,
    float ProjectileSpeedScale,
    bool FocusHalfRefund);

public sealed class RunState
{
    private readonly HashSet<string> _visited = new(StringComparer.Ordinal);
    private readonly HashSet<string> _available = new(StringComparer.Ordinal) { "floor_1" };

    public RunGraph Graph { get; }

    public RunState(int? seed = null)
    {
        Seed = seed ?? 314159;
        Graph = RunGraph.Generate(Seed);
    }

    public int Seed { get; }

    public TheoremBuild Build { get; } = new();
    public RelicBuild Relics { get; } = new();
    public int ProofCoins { get; private set; }

    public string? CurrentNodeId { get; private set; }

    public int Floor => CurrentNodeId is null ? 0 : Graph.Nodes[CurrentNodeId].Floor;

    public int TruthMarks { get; set; }

    public int PendingShield { get; set; }

    public int PendingInitialOverload { get; set; }

    public float PendingFireRateScale { get; set; } = 1f;

    public float PendingProjectileSpeedScale { get; set; } = 1f;

    public bool PendingFocusHalfRefund { get; set; }

    public RunResult Result { get; set; } = RunResult.InProgress;

    public IReadOnlySet<string> Visited => _visited;

    public IReadOnlySet<string> Available => _available;

    public bool SelectNode(string id)
    {
        if (Result != RunResult.InProgress || !_available.Contains(id))
        {
            return false;
        }

        _available.Clear();
        CurrentNodeId = id;
        return true;
    }

    public void CompleteCurrentNode()
    {
        if (CurrentNodeId is null)
        {
            throw new InvalidOperationException("A tower node must be selected before it can be completed.");
        }

        var node = Graph.Nodes[CurrentNodeId];
        _visited.Add(CurrentNodeId);
        foreach (var nextId in node.NextIds)
        {
            _available.Add(nextId);
        }

        CurrentNodeId = null;
    }

    public void GrantProofCoins(int amount) => ProofCoins = Math.Max(0, ProofCoins + Math.Max(0, amount));
    public bool SpendProofCoins(int amount)
    {
        if (amount < 0 || ProofCoins < amount) return false;
        ProofCoins -= amount;
        return true;
    }

    public RoomModifiers ConsumeRoomModifiers()
    {
        var modifiers = new RoomModifiers(
            PendingShield,
            PendingInitialOverload,
            PendingFireRateScale,
            PendingProjectileSpeedScale,
            PendingFocusHalfRefund);
        PendingShield = 0;
        PendingInitialOverload = 0;
        PendingFireRateScale = 1f;
        PendingProjectileSpeedScale = 1f;
        PendingFocusHalfRefund = false;
        return modifiers;
    }
}

public static class TowerCatalog
{
    public static IReadOnlyDictionary<string, TowerNodeDefinition> Nodes { get; } =
        new Dictionary<string, TowerNodeDefinition>(StringComparer.Ordinal)
        {
            ["floor_1"] = new("floor_1", 1, TowerNodeType.Combat, "公理入口", "encounter_1", ["floor_2"]),
            ["floor_2"] = new("floor_2", 2, TowerNodeType.Combat, "压力回廊", "encounter_2", ["floor_3_combat", "floor_3_event"]),
            ["floor_3_combat"] = new("floor_3_combat", 3, TowerNodeType.Combat, "锐角回廊", "encounter_3", ["floor_4"]),
            ["floor_3_event"] = new("floor_3_event", 3, TowerNodeType.Event, "平行线交汇", null, ["floor_4"]),
            ["floor_4"] = new("floor_4", 4, TowerNodeType.Elite, "钝角壁垒", "encounter_elite", ["floor_5"]),
            ["floor_5"] = new("floor_5", 5, TowerNodeType.Rest, "公理休整", null, ["floor_6"]),
            ["floor_6"] = new("floor_6", 6, TowerNodeType.Boss, "非欧边界", "encounter_boss", Array.Empty<string>()),
        };

    public static IReadOnlyDictionary<string, EncounterDefinition> Encounters { get; } =
        new Dictionary<string, EncounterDefinition>(StringComparer.Ordinal)
        {
            ["encounter_1"] = new("encounter_1", "基础验证", [
                new EnemySpawnDefinition(EnemyCatalog.Guard, new Vector2(1200, 440))]),
            ["encounter_2"] = new("encounter_2", "双重压力", [
                new EnemySpawnDefinition(EnemyCatalog.Guard, new Vector2(1210, 280)),
                new EnemySpawnDefinition(EnemyCatalog.Unstable, new Vector2(1110, 620), 0.22f)]),
            ["encounter_3"] = new("encounter_3", "锐角回廊", [
                new EnemySpawnDefinition(EnemyCatalog.Hunter, new Vector2(1210, 250)),
                new EnemySpawnDefinition(EnemyCatalog.Guard, new Vector2(1120, 620), 0.2f)]),
            ["encounter_elite"] = new("encounter_elite", "钝角巨像", [
                new EnemySpawnDefinition(EnemyCatalog.Colossus, new Vector2(1180, 440))], IsElite: true),
            ["encounter_boss"] = new("encounter_boss", "非欧裂变体", [
                new EnemySpawnDefinition(EnemyCatalog.Splitter, new Vector2(1180, 440))], IsBoss: true),
        };
}

public static class RelicRewardGenerator
{
    public static IReadOnlyList<RelicDefinition> Get(int seed, int floor, RelicBuild build) =>
        RelicBuild.Definitions.Values.Where(relic => !build.Has(relic.Id))
            .OrderBy(relic => Score(seed, floor, relic.Id)).Take(3).ToArray();

    private static int Score(int seed, int floor, string id)
    {
        unchecked { var hash = seed * 397 ^ floor * 7919; foreach (var c in id) hash = hash * 31 + c; return hash & int.MaxValue; }
    }
}

public static class EncounterCatalog
{
    public static EncounterDefinition Get(string id) => id switch
    {
        "encounter_pressure" => new("encounter_pressure", "三点证明", [
            new EnemySpawnDefinition(EnemyCatalog.Guard, new Vector2(1160, 280)),
            new EnemySpawnDefinition(EnemyCatalog.Hunter, new Vector2(1230, 620), .25f),
            new EnemySpawnDefinition(EnemyCatalog.Unstable, new Vector2(1060, 450), .52f)]),
        _ => TowerCatalog.Encounters[id],
    };
}
