using TriangleBrawl.Core.Model;

namespace TriangleBrawl.Core.Tests;

internal static class BattleTestFactory
{
    public static BattleState Create(
        TriangleAngles? playerAngles = null,
        TriangleAngles? enemyAngles = null,
        TurnPhase phase = TurnPhase.PlayerAction)
    {
        var player = CombatantState.Create(
            CombatantId.Player,
            playerAngles ?? new TriangleAngles(60, 60, 60));
        var enemy = CombatantState.Create(
            CombatantId.Enemy,
            enemyAngles ?? new TriangleAngles(60, 60, 60));

        return BattleState.Create(player, enemy) with { Phase = phase };
    }
}

