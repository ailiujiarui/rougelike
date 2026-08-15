using TriangleBrawl.Core.Effects;
using TriangleBrawl.Core.Model;

namespace TriangleBrawl.Core.Commands;

public abstract record BattleCommand;

public sealed record ResolveEffectCommand(
    CombatantId Source,
    CombatantId Target,
    BattleEffect Effect) : BattleCommand;

public sealed record EndOwnedTurnCommand(CombatantId Owner) : BattleCommand;

public sealed record SubmitDischargeCommand(
    CombatantId Owner,
    DischargeAllocation Allocation) : BattleCommand;

public sealed record ReleasePressureCommand(
    CombatantId Owner,
    AngleId Angle) : BattleCommand;

