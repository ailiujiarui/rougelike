using Godot;

namespace TriangleBrawl.Game.Shooter;

public readonly record struct EnemyTelegraphVfx(
    ulong SourceId,
    Vector2 Origin,
    Vector2 Direction,
    float Progress,
    float Duration,
    float Radius,
    EnemyArchetype Archetype,
    Color Color,
    int AttackCount);

public sealed partial class TelegraphVfxLayer : Node2D
{
    private const float FadeSeconds = .08f;
    private readonly Dictionary<ulong, FadingTelegraph> _fading = new();

    public Func<IEnumerable<EnemyController>>? Sources { get; set; }

    public int ActiveTelegraphCount { get; private set; }

    public IReadOnlyList<EnemyTelegraphVfx> VisibleTelegraphs { get; private set; } = Array.Empty<EnemyTelegraphVfx>();

    public override void _Process(double delta)
    {
        var sources = (Sources?.Invoke() ?? Array.Empty<EnemyController>()).Where(IsInstanceValid).ToArray();
        var current = sources
            .Select(source => source.TryGetTelegraphVfx(out var telegraph) ? telegraph : (EnemyTelegraphVfx?)null)
            .Where(state => state.HasValue && IsOriginVisible(state.Value.Origin))
            .Select(state => state!.Value)
            .ToArray();

        var currentIds = current.Select(state => state.SourceId).ToHashSet();
        foreach (var previous in VisibleTelegraphs.Where(state => !currentIds.Contains(state.SourceId)))
        {
            // Collapsed or disabled sources are removed immediately; only a normal shot transition fades.
            var source = sources.FirstOrDefault(candidate => candidate.GetInstanceId() == previous.SourceId);
            if (source is not null && !source.Structure.State.IsCollapsed && source.CombatEnabled)
                _fading[previous.SourceId] = new FadingTelegraph(previous);
        }

        foreach (var id in currentIds) _fading.Remove(id);
        foreach (var pair in _fading.ToArray())
        {
            pair.Value.Age += (float)delta;
            if (pair.Value.Age >= FadeSeconds) _fading.Remove(pair.Key);
        }

        VisibleTelegraphs = current;
        ActiveTelegraphCount = current.Length;
        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (var state in VisibleTelegraphs) DrawTelegraph(state, 1f);
        foreach (var fading in _fading.Values)
            DrawTelegraph(fading.State, 1f - Mathf.Clamp(fading.Age / FadeSeconds, 0f, 1f));
    }

    private void DrawTelegraph(EnemyTelegraphVfx state, float fade)
    {
        var origin = ToLocal(state.Origin);
        var progress = state.Progress;
        var finalWindow = Math.Min(1f, .12f / Math.Max(.01f, state.Duration));
        var danger = Mathf.Clamp((progress - (1f - finalWindow)) / finalWindow, 0f, 1f);
        var lengthScale = Mathf.SmoothStep(0f, 1f, progress);
        var lineWidth = Mathf.Lerp(2f, 3.5f, danger);
        var color = state.Color with { A = state.Color.A * fade };

        switch (state.Archetype)
        {
            case EnemyArchetype.Unstable:
                for (var index = -2; index <= 2; index++)
                {
                    var direction = state.Direction.Rotated(index * .14f);
                    DrawLine(origin, origin + direction * 470f * lengthScale,
                        color with { A = color.A * (index == 0 ? .75f : .35f) }, index == 0 ? lineWidth : 2f);
                }
                DrawArc(origin, 28f, 0f, Mathf.Tau, 28, color, 3f, true);
                DrawArc(origin, 38f, 0f, Mathf.Tau, 28, color with { A = color.A * .45f }, 2f, true);
                break;
            case EnemyArchetype.Hunter:
                DrawLine(origin, origin + state.Direction * 880f * lengthScale,
                    color with { A = color.A * .75f }, lineWidth);
                if ((state.AttackCount + 1) % 3 == 0)
                {
                    var tip = origin + state.Direction * 180f;
                    DrawPolyline([
                        tip + new Vector2(0f,-8f), tip + new Vector2(12f,0f),
                        tip + new Vector2(0f,8f), tip + new Vector2(-12f,0f), tip + new Vector2(0f,-8f),
                    ], color, 2f, true);
                }
                break;
            case EnemyArchetype.Colossus:
                int[] order = [0, -1, 1, -2, 2];
                var elapsed = progress * state.Duration;
                var visibleCount = Math.Min(order.Length, 1 + (int)(elapsed / .06f));
                for (var index = 0; index < visibleCount; index++)
                {
                    var direction = state.Direction.Rotated(order[index] * .18f);
                    var newest = index == visibleCount - 1;
                    DrawLine(origin, origin + direction * 720f * lengthScale,
                        color with { A = color.A * (newest ? .82f : .35f) }, newest ? Math.Max(3f, lineWidth) : 2f);
                }
                DrawArc(origin, state.Radius + 18f, 0f, Mathf.Tau, 36,
                    color with { A = color.A * .4f }, 4f, true);
                break;
            case EnemyArchetype.Splitter:
                for (var index = 0; index < 6; index++)
                {
                    var direction = Vector2.Right.Rotated(index * Mathf.Tau / 6f);
                    DrawLine(origin, origin + direction * 820f * lengthScale,
                        color with { A = color.A * .42f }, 2f);
                }
                break;
            default:
                DrawLine(origin, origin + state.Direction * 760f * lengthScale,
                    color with { A = color.A * .7f }, lineWidth);
                DrawCircle(origin, 10f, color with { A = color.A * .35f });
                break;
        }

        if (danger > 0f)
        {
            var endpoint = origin + state.Direction * 34f;
            DrawArc(endpoint, 5f + danger * 8f, 0f, Mathf.Tau, 20,
                color with { A = color.A * danger }, 2f, true);
        }
    }

    private bool IsOriginVisible(Vector2 origin) =>
        GetViewportRect().Grow(32f).HasPoint(ToLocal(origin));

    private sealed class FadingTelegraph(EnemyTelegraphVfx state)
    {
        public EnemyTelegraphVfx State { get; } = state;
        public float Age { get; set; }
    }
}
