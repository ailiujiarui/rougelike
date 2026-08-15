namespace TriangleBrawl.Core.Model;

public sealed record BattleState
{
    public required CombatantState Player { get; init; }

    public required CombatantState Enemy { get; init; }

    public TurnPhase Phase { get; init; } = TurnPhase.PlayerAction;

    public BattleResult Result { get; init; }

    public DecisionRequest? PendingDecision { get; init; }

    public long NextEventSequence { get; init; } = 1;

    public CombatantState GetCombatant(CombatantId id)
    {
        if (id == Player.Id)
        {
            return Player;
        }

        if (id == Enemy.Id)
        {
            return Enemy;
        }

        throw new ArgumentOutOfRangeException(nameof(id), id, "Unknown combatant.");
    }

    public BattleState WithCombatant(CombatantState combatant)
    {
        if (combatant.Id == Player.Id)
        {
            return this with { Player = combatant };
        }

        if (combatant.Id == Enemy.Id)
        {
            return this with { Enemy = combatant };
        }

        throw new ArgumentOutOfRangeException(nameof(combatant), combatant.Id, "Unknown combatant.");
    }

    public static BattleState Create(CombatantState player, CombatantState enemy)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(enemy);
        if (player.Id == enemy.Id)
        {
            throw new ArgumentException("Player and enemy must have distinct combatant IDs.", nameof(enemy));
        }

        return new BattleState
        {
            Player = player,
            Enemy = enemy,
        };
    }
}
