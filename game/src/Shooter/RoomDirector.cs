using Godot;

namespace TriangleBrawl.Game.Shooter;

public enum RoomPhase { Idle, Intro, Combat, EnemyCollapse, PlayerCollapse, Complete }

public sealed partial class RoomDirector : Node
{
    private readonly List<EnemyController> _enemies = new();
    private float _timer;

    public ProjectilePool Pool { get; set; } = null!;
    public PlayerController Player { get; set; } = null!;
    public TheoremBuild Build { get; set; } = null!;
    public ActiveTheoremRuntime? ActiveTheorems { get; set; }
    public RelicRuntime? Relics { get; set; }
    public EncounterDefinition? Encounter { get; private set; }
    public RoomPhase Phase { get; private set; } = RoomPhase.Idle;
    public int Floor { get; set; }
    public IReadOnlyList<EnemyController> Enemies => _enemies;
    public int AliveEnemyCount => AllEnemies().Count(e => !e.Structure.State.IsCollapsed);
    public EnemyController? Enemy => _enemies.FirstOrDefault(e => IsInstanceValid(e) && !e.Structure.State.IsCollapsed)
        ?? _enemies.FirstOrDefault(IsInstanceValid);
    public event Action? RoomCleared;
    public event Action? PlayerDefeated;

    public override void _Ready() => Player.Weapon.Build = Build;

    public void StartEncounter(EncounterDefinition encounter, RoomModifiers modifiers)
    {
        ClearEnemies();
        Encounter = encounter;
        Build.ResetRoomCounters();
        ActiveTheorems?.ResetRoom();
        Relics?.ResetRoom();
        Player.ResetStructure();
        Player.ApplyRoomModifiers(modifiers);
        Player.InputEnabled = false;
        Player.GlobalPosition = new Vector2(340, 460);
        for (var index = 0; index < encounter.Enemies.Count; index++)
        {
            var spawn = encounter.Enemies[index];
            SpawnEnemy(spawn.Enemy, spawn.Position, spawn.Delay);
        }
        Phase = RoomPhase.Intro;
        _timer = 0.7f;
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        var seconds = (float)delta;
        if (Phase == RoomPhase.Intro && (_timer -= seconds) <= 0f)
        {
            Phase = RoomPhase.Combat;
            Player.InputEnabled = true;
            SetEnemiesEnabled(true);
        }
        else if (Phase == RoomPhase.Combat && Player.Structure.State.IsCollapsed)
        {
            FinishCombat(RoomPhase.PlayerCollapse);
        }
        else if (Phase == RoomPhase.Combat && _enemies.Count > 0 && AliveEnemyCount == 0)
        {
            FinishCombat(RoomPhase.EnemyCollapse);
        }
        else if (Phase is RoomPhase.PlayerCollapse or RoomPhase.EnemyCollapse && (_timer -= seconds) <= 0f)
        {
            var victory = Phase == RoomPhase.EnemyCollapse;
            Phase = RoomPhase.Complete;
            SetProcess(false);
            if (victory) RoomCleared?.Invoke(); else PlayerDefeated?.Invoke();
        }
    }

    private void FinishCombat(RoomPhase phase)
    {
        Phase = phase;
        Player.InputEnabled = false;
        SetEnemiesEnabled(false);
        Pool.ClearAll();
        _timer = 0.68f;
    }

    private void SpawnEnemy(EnemyDefinition definition, Vector2 position, float delay)
    {
        var enemy = new EnemyController
        {
            Name = $"Enemy_{definition.Archetype}_{_enemies.Count + 1}", Pool = Pool, Player = Player,
            Definition = definition, SpawnDelay = delay, CombatEnabled = false, Position = position, ZIndex = 2,
        };
        _enemies.Add(enemy);
        GetParent().AddChild(enemy);
    }

    private void ClearEnemies()
    {
        foreach (var enemy in AllEnemies()) { enemy.CombatEnabled = false; enemy.QueueFree(); }
        _enemies.Clear();
        Pool.ClearAll();
    }

    private void SetEnemiesEnabled(bool enabled)
    {
        foreach (var enemy in AllEnemies()) enemy.CombatEnabled = enabled;
    }

    private IEnumerable<EnemyController> AllEnemies() => GetParent().GetChildren()
        .OfType<EnemyController>().Where(IsInstanceValid);
}
