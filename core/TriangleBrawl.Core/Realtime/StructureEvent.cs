using TriangleBrawl.Core.Model;

namespace TriangleBrawl.Core.Realtime;

public abstract record StructureEvent(CombatantId Combatant);

public sealed record StructureAnglesChanged(
    CombatantId Combatant,
    FixedTriangleAngles Before,
    FixedTriangleAngles After,
    string Cause) : StructureEvent(Combatant);

public sealed record StructureShieldChanged(
    CombatantId Combatant,
    int Before,
    int After) : StructureEvent(Combatant);

public sealed record StructureLockChanged(
    CombatantId Combatant,
    AngleId Angle,
    int Before,
    int After) : StructureEvent(Combatant);

public sealed record VentTargetChanged(
    CombatantId Combatant,
    AngleId? Before,
    AngleId? After) : StructureEvent(Combatant);

public sealed record StructureCollapsed(
    CombatantId Combatant,
    CollapseReason Reason) : StructureEvent(Combatant);

public sealed record StructureResult(
    StructureState State,
    IReadOnlyList<StructureEvent> Events);
