using Godot;

namespace TriangleBrawl.Game.Shooter;

public sealed partial class ShooterSandbox : Node2D
{
    public PlayerController Player { get; private set; } = null!;

    public RoomDirector Director { get; private set; } = null!;

    public RunDirector Run { get; private set; } = null!;

    public ActiveTheoremRuntime ActiveTheorems { get; private set; } = null!;
    public RelicRuntime Relics { get; private set; } = null!;

    public override void _Ready()
    {
        ConfigureInput();
        var settings = GameSettings.Load();
        AddChild(new ArenaBackdrop());
        var vfx = new CombatVfxLayer
        {
            Name = "CombatVfxLayer",
            ZIndex = 4,
            ReducedEffects = settings.ReducedEffects,
            DensityLevel = settings.EffectDensity,
        };
        AddChild(vfx);
        var deltas = new FloatingDeltaLayer { Name = "FloatingDeltaLayer", ZIndex = 6 };
        AddChild(deltas);
        var pool = new ProjectilePool { Name = "ProjectilePool", ZIndex = 3, Vfx = vfx, FloatingDeltas = deltas };
        AddChild(pool);
        vfx.ActiveProjectileCount = () => pool.ActiveCount;
        Player = new PlayerController { Name = "Player", Pool = pool, Position = new Vector2(340, 460), ZIndex = 2 };
        AddChild(Player);
        var overlay = new RewardOverlay { Name = "RewardOverlay" };
        AddChild(overlay);
        var map = new TowerMapOverlay { Name = "TowerMapOverlay", Settings = settings };
        AddChild(map);
        settings.Changed += () =>
        {
            vfx.ReducedEffects = settings.ReducedEffects;
            vfx.DensityLevel = settings.EffectDensity;
        };
        Director = new RoomDirector { Name = "RoomDirector", Pool = pool, Player = Player };
        AddChild(Director);
        var telegraphs = new TelegraphVfxLayer
        {
            Name = "TelegraphVfxLayer",
            ZIndex = 1,
            Sources = () => GetChildren().OfType<EnemyController>(),
        };
        AddChild(telegraphs);
        Run = new RunDirector { Name = "RunDirector", Room = Director, Overlay = overlay, Map = map };
        AddChild(Run);
        ActiveTheorems = new ActiveTheoremRuntime
        {
            Name = "ActiveTheoremRuntime", Player = Player, Director = Director,
            Build = Run.State.Build, Pool = pool,
        };
        AddChild(ActiveTheorems);
        Director.ActiveTheorems = ActiveTheorems;
        Player.Weapon.ActiveTheorems = ActiveTheorems;
        Relics = new RelicRuntime { Name="RelicRuntime", Build=Run.State.Relics, Player=Player, Director=Director, Pool=pool };
        AddChild(Relics);
        Director.Relics = Relics;
        pool.Relics = Relics;
        Player.Relics = Relics;
        Player.Weapon.Relics = Relics;
        AddChild(new ShooterHud { Name = "ShooterHud", Player = Player, Director = Director, Run = Run,
            ActiveTheorems = ActiveTheorems, Relics = Relics });
        AddChild(new Crosshair { Name = "Crosshair", ZIndex = 5 });
    }

    public override void _Process(double delta)
    {
        var vfx = GetNodeOrNull<CombatVfxLayer>("CombatVfxLayer");
        Position = vfx?.ShakeOffset ?? Vector2.Zero;
    }

    private static void ConfigureInput()
    {
        AddKeyAction("move_left", Key.A);
        AddKeyAction("move_right", Key.D);
        AddKeyAction("move_up", Key.W);
        AddKeyAction("move_down", Key.S);
        AddKeyAction("dash", Key.Space);
        AddKeyAction("focus", Key.F);
        AddKeyAction("reload", Key.R);
        AddKeyAction("active_q", Key.Q);
        AddKeyAction("active_e", Key.E);
        if (!InputMap.HasAction("fire"))
        {
            InputMap.AddAction("fire");
            InputMap.ActionAddEvent("fire", new InputEventMouseButton { ButtonIndex = MouseButton.Left });
        }
    }

    private static void AddKeyAction(StringName action, Key key)
    {
        if (!InputMap.HasAction(action))
        {
            InputMap.AddAction(action);
            InputMap.ActionAddEvent(action, new InputEventKey { Keycode = key });
        }
    }
}
