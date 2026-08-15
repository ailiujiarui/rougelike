using Godot;

namespace TriangleBrawl.Game.Shooter;

public sealed record RunGraphNode(
    string Id,
    int Floor,
    TowerNodeType Type,
    string Name,
    string? EncounterId,
    IReadOnlyList<string> NextIds);

public sealed class RunGraph
{
    public IReadOnlyDictionary<string, RunGraphNode> Nodes { get; }

    public RunGraph(IReadOnlyDictionary<string, RunGraphNode> nodes) => Nodes = nodes;

    public static RunGraph Generate(int seed)
    {
        var nodes = new Dictionary<string, RunGraphNode>(StringComparer.Ordinal);
        Add(nodes, "floor_1", 1, TowerNodeType.Combat, "公理入口", "encounter_1", ["floor_2_a", "floor_2_b"]);
        Add(nodes, "floor_2_a", 2, Pick(seed, 2, 0) ? TowerNodeType.Combat : TowerNodeType.Elite, Pick(seed, 2, 0) ? "压力回廊" : "高压校验", Pick(seed, 2, 0) ? "encounter_2" : "encounter_pressure", ["floor_3_event", "floor_3_shop"]);
        Add(nodes, "floor_2_b", 2, TowerNodeType.Combat, "守恒回廊", "encounter_2", ["floor_3_combat", "floor_3_event"]);
        Add(nodes, "floor_3_combat", 3, TowerNodeType.Combat, "锐角回廊", "encounter_3", ["floor_4_a"]);
        Add(nodes, "floor_3_event", 3, TowerNodeType.Event, "平行线交汇", null, ["floor_4_a", "floor_4_shop"]);
        Add(nodes, "floor_3_shop", 3, TowerNodeType.Shop, "证明集市", null, ["floor_4_a"]);
        Add(nodes, "floor_4_a", 4, Pick(seed, 4, 1) ? TowerNodeType.Combat : TowerNodeType.Elite, "钝角壁垒", Pick(seed, 4, 1) ? "encounter_3" : "encounter_elite", ["floor_5_a", "floor_5_b"]);
        Add(nodes, "floor_4_shop", 4, TowerNodeType.Shop, "边界商店", null, ["floor_5_b"]);
        Add(nodes, "floor_5_a", 5, TowerNodeType.Elite, "钝角巨像", "encounter_elite", ["floor_6_a"]);
        Add(nodes, "floor_5_b", 5, TowerNodeType.Rest, "公理休整", null, ["floor_6_a", "floor_6_shop"]);
        Add(nodes, "floor_6_a", 6, TowerNodeType.Combat, "三点证明", "encounter_pressure", ["floor_7_a", "floor_7_event"]);
        Add(nodes, "floor_6_shop", 6, TowerNodeType.Shop, "裂隙商店", null, ["floor_7_a"]);
        Add(nodes, "floor_7_a", 7, TowerNodeType.Combat, "收敛走廊", "encounter_2", ["floor_8_chest"]);
        Add(nodes, "floor_7_event", 7, TowerNodeType.Event, "不可公度事件", null, ["floor_8_chest"]);
        Add(nodes, "floor_8_chest", 8, TowerNodeType.Chest, "定理宝箱", null, ["floor_9_boss"]);
        Add(nodes, "floor_9_boss", 9, TowerNodeType.Boss, "非欧边界", "encounter_boss", []);
        return new RunGraph(nodes);

        static void Add(Dictionary<string, RunGraphNode> target, string id, int floor, TowerNodeType type, string name, string? encounter, IReadOnlyList<string> next) =>
            target[id] = new RunGraphNode(id, floor, type, name, encounter, next);
    }

    private static bool Pick(int seed, int floor, int branch)
    {
        unchecked
        {
            var value = seed * 397 ^ floor * 7919 ^ branch * 104729;
            value ^= value >> 13;
            return (value & 1) == 0;
        }
    }
}
