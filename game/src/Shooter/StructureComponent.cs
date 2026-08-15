using Godot;
using TriangleBrawl.Core.Realtime;
using TriangleBrawl.Core.Model;

namespace TriangleBrawl.Game.Shooter;

public sealed partial class StructureComponent : Node
{
    private readonly StructureResolver _resolver = new();
    private readonly StructureSimulation _simulation = new();
    private StructureState? _state;

    public event Action<StructureResult>? Changed;

    public StructureState State => _state ?? throw new InvalidOperationException("StructureComponent is not initialized.");

    public bool IgnoreExternalHits { get; set; }

    public float IncomingEffectScale { get; set; } = 1f;

    public bool CollapseProtected { get; set; }

    public void Initialize(StructureState state)
    {
        state.EnsureValid();
        _state = state;
    }

    public StructureResult ApplyHit(StructureHit hit)
    {
        if (IgnoreExternalHits)
        {
            return new StructureResult(State, Array.Empty<StructureEvent>());
        }

        if (IncomingEffectScale < 0.999f)
        {
            hit = hit with
            {
                TargetDelta = (int)MathF.Round(hit.TargetDelta * IncomingEffectScale),
                OtherDelta = (int)MathF.Round(hit.OtherDelta * IncomingEffectScale),
            };
        }
        var before = State;
        var result = _resolver.ApplyHit(State, hit);
        if (CollapseProtected && result.State.IsCollapsed)
        {
            _state = before;
            return new StructureResult(before, Array.Empty<StructureEvent>());
        }
        _state = result.State;
        if (result.Events.Count > 0)
        {
            Changed?.Invoke(result);
        }

        return result;
    }

    public StructureResult ApplyAngleDeltas(
        int deltaA,
        int deltaB,
        int deltaC,
        string reason,
        bool absorbPositiveWithShield = true)
    {
        if (IgnoreExternalHits)
        {
            return new StructureResult(State, Array.Empty<StructureEvent>());
        }

        if (IncomingEffectScale < 0.999f)
        {
            deltaA = (int)MathF.Round(deltaA * IncomingEffectScale);
            deltaB = (int)MathF.Round(deltaB * IncomingEffectScale);
            deltaC = (int)MathF.Round(deltaC * IncomingEffectScale);
        }

        var before = State;
        var result = _resolver.ApplyAngleDeltas(
            State, deltaA, deltaB, deltaC, reason, absorbPositiveWithShield);
        if (CollapseProtected && result.State.IsCollapsed)
        {
            _state = before;
            return new StructureResult(before, Array.Empty<StructureEvent>());
        }

        _state = result.State;
        if (result.Events.Count > 0) Changed?.Invoke(result);
        return result;
    }

    public StructureResult Focus(int maxDegrees = 8)
    {
        var result = _resolver.ApplyFocus(State, maxDegrees);
        _state = result.State;
        if (result.Events.Count > 0)
        {
            Changed?.Invoke(result);
        }

        return result;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_state is null || _state.IsCollapsed)
        {
            return;
        }

        var result = _simulation.Advance(_state);
        _state = result.State;
        if (result.Events.Count > 0)
        {
            Changed?.Invoke(result);
        }
    }
}
