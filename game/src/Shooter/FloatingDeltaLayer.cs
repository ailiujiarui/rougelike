using Godot;
using TriangleBrawl.Core.Model;

namespace TriangleBrawl.Game.Shooter;

public sealed partial class FloatingDeltaLayer : Node2D
{
    private const float MergeWindow = 0.12f;
    private readonly Dictionary<(ulong Structure, AngleId Vertex), Entry> _entries = new();

    public int ActiveLabelCount => _entries.Count;

    public int? AggregatedValue(StructureComponent structure, AngleId vertex) =>
        _entries.TryGetValue((structure.GetInstanceId(), vertex), out var entry) ? entry.Value : null;

    public void Report(ResolvedHitVfx hit)
    {
        ReportVertex(hit, hit.Vertex);
        if (hit.School == TheoremSchool.NonEuclid)
        {
            foreach (var angle in AngleIds.All.Where(angle => angle != hit.Vertex && hit.Delta(angle) > 0))
            {
                ReportVertex(hit, angle);
            }
        }
    }

    private void ReportVertex(ResolvedHitVfx hit, AngleId vertex)
    {
        var value = hit.Delta(vertex);
        var shieldOnly = value == 0 && hit.ShieldAbsorbed > 0;
        if (value == 0 && !shieldOnly)
        {
            return;
        }

        var key = (hit.Structure.GetInstanceId(), vertex);
        var now = Time.GetTicksMsec() / 1000f;
        if (_entries.TryGetValue(key, out var existing))
        {
            var sameSign = !shieldOnly && !existing.ShieldOnly && Math.Sign(value) == Math.Sign(existing.Value);
            if (sameSign && now - existing.LastUpdate <= MergeWindow)
            {
                existing.Value += value;
                existing.LastUpdate = now;
                existing.Age = 0f;
                existing.Label.Scale = new Vector2(1.08f, 1.08f);
                UpdateText(existing);
                PositionEntry(existing, hit, vertex);
                return;
            }

            Remove(key, existing);
        }

        var label = new Label
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(76f, 28f),
            HorizontalAlignment = HorizontalAlignment.Center,
            ZIndex = 9,
            PivotOffset = new Vector2(38f, 14f),
        };
        label.AddThemeFontSizeOverride("font_size", 17);
        label.AddThemeColorOverride("font_color", shieldOnly ? new Color("#8FD9C7")
            : hit.Kind == TriangleBrawl.Core.Realtime.StructureHitKind.Overload ? new Color("#F2B84B") : Colors.White);
        label.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, .82f));
        label.AddThemeConstantOverride("outline_size", 3);
        AddChild(label);
        var entry = new Entry(label, value, shieldOnly, now);
        _entries[key] = entry;
        UpdateText(entry);
        PositionEntry(entry, hit, vertex);
    }

    public override void _Process(double delta)
    {
        var seconds = (float)delta;
        foreach (var pair in _entries.ToArray())
        {
            var entry = pair.Value;
            entry.Age += seconds;
            entry.Label.Position += entry.Normal * (28f * seconds);
            entry.Label.Scale = entry.Label.Scale.Lerp(Vector2.One, Math.Min(1f, seconds * 18f));
            entry.Label.Modulate = entry.Label.Modulate with { A = entry.Age < .24f ? 1f : 1f - Mathf.Clamp((entry.Age - .24f) / .22f, 0f, 1f) };
            if (entry.Age >= .46f)
            {
                Remove(pair.Key, entry);
            }
        }
    }

    private static void UpdateText(Entry entry)
    {
        entry.Label.Text = entry.ShieldOnly ? "◇ 抵消" : $"{(entry.Value >= 0 ? "+" : string.Empty)}{entry.Value / 1000f:0.#}°";
    }

    private static void PositionEntry(Entry entry, ResolvedHitVfx hit, AngleId vertexId)
    {
        var vertex = hit.WorldVertices[(int)vertexId];
        var center = (hit.WorldVertices[0] + hit.WorldVertices[1] + hit.WorldVertices[2]) / 3f;
        entry.Normal = (vertex - center).Normalized();
        var tangent = new Vector2(-entry.Normal.Y, entry.Normal.X);
        var tangentOffset = vertexId switch { AngleId.A => -10f, AngleId.B => 10f, _ => 0f };
        entry.Label.GlobalPosition = vertex + entry.Normal * 68f + tangent * tangentOffset
            - entry.Label.CustomMinimumSize * .5f;
    }

    private void Remove((ulong Structure, AngleId Vertex) key, Entry entry)
    {
        _entries.Remove(key);
        entry.Label.QueueFree();
    }

    private sealed class Entry(Label label, int value, bool shieldOnly, float lastUpdate)
    {
        public Label Label { get; } = label;
        public int Value { get; set; } = value;
        public bool ShieldOnly { get; } = shieldOnly;
        public float LastUpdate { get; set; } = lastUpdate;
        public float Age { get; set; }
        public Vector2 Normal { get; set; }
    }
}
