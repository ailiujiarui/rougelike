namespace TriangleBrawl.Core.Model;

public enum TurnPhase
{
    BattleStart = 0,
    PlayerAction,
    PlayerDischarge,
    EnemyAction,
    EnemyDischarge,
    BattleWon,
    BattleLost,
}

public enum BattleResult
{
    Ongoing = 0,
    PlayerWon,
    EnemyWon,
}

