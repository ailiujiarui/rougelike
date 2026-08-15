using Godot;
using TriangleBrawl.Core.Model;
using TriangleBrawl.Core.Realtime;

namespace TriangleBrawl.Game.Shooter;

public sealed partial class ActiveTheoremRuntime : Node
{
    private readonly Dictionary<ActiveSlot, float> _cooldowns = new();
    private readonly TargetingService _targeting = new();
    private int _similarityShots;
    private bool _euclidRecovered;
    private bool _riftArmed;
    private readonly Dictionary<int,FractalHitGroup> _fractalTargets = new();
    private int _lastPlayerOverload;
    private float _roomClock;

    private sealed class FractalHitGroup
    {
        public float ExpiresAt { get; init; }
        public HashSet<ulong> Targets { get; } = new();
    }

    public PlayerController Player { get; set; } = null!;
    public RoomDirector Director { get; set; } = null!;
    public TheoremBuild Build { get; set; } = null!;
    public ProjectilePool Pool { get; set; } = null!;

    public event Action<ActiveSlot>? Activated;

    public int SimilarityShots => _similarityShots;
    public float Cooldown(ActiveSlot slot) => _cooldowns.GetValueOrDefault(slot);
    public string? Equipped(ActiveSlot slot) => Build[slot];

public override void _PhysicsProcess(double delta)
    {
        var seconds = (float)delta;
        _roomClock += seconds;
        foreach (var group in _fractalTargets.Where(pair => pair.Value.ExpiresAt < _roomClock).Select(pair => pair.Key).ToArray())
            _fractalTargets.Remove(group);
        foreach (var slot in _cooldowns.Keys.ToArray()) _cooldowns[slot] = Math.Max(0f, _cooldowns[slot] - seconds);
        var overload=Player.Structure.State.Overload;
        if(overload>0 && _lastPlayerOverload<=0)
        {
            if(Build[TheoremSchool.NonEuclid]>=3) _riftArmed=true;
            Director.Relics?.TryRefundOverload();
        }
        _lastPlayerOverload=overload;
        if (!Player.InputEnabled || Player.Structure.State.IsCollapsed) return;
        if (Input.IsActionJustPressed("active_q")) TryActivate(ActiveSlot.Q);
        if (Input.IsActionJustPressed("active_e")) TryActivate(ActiveSlot.E);
    }

    public bool TryActivate(ActiveSlot slot)
    {
        var id = Build[slot];
        if (id is null || Cooldown(slot) > 0f || !TheoremBuild.Definitions.TryGetValue(id, out var definition)) return false;
        var activated = id switch
        {
            "active_bisector" => ActivateBisector(),
            "active_riemann" => ActivateRiemann(),
            "active_similarity" => ActivateSimilarity(),
            _ => false,
        };
        if (!activated) return false;
        _cooldowns[slot] = definition.CooldownSeconds;
        Activated?.Invoke(slot);
        return true;
    }

    public bool TryConsumeSimilarityShot(out int echoCount, out float echoScale)
    {
        echoCount=0;
        echoScale=.55f;
        if (_similarityShots <= 0) return false;
        _similarityShots--;
        if(_similarityShots==0 && Build.ConsumeMaximumFractalScale())
        {
            echoCount=2;
            echoScale=.4f;
        }
        else echoCount=1;
        return true;
    }

    public void ResetRoom()
    {
        _cooldowns.Clear();
        _similarityShots = 0;
        _euclidRecovered=false; _riftArmed=false; _lastPlayerOverload=0; _roomClock=0f; _fractalTargets.Clear();
        foreach (var field in GetParent().GetChildren().OfType<CurvatureField2D>()) field.QueueFree();
    }

    public override void _Ready()
    {
        Pool.ResolvedHit+=OnResolvedHit;
        Player.DashStarted+=OnDashStarted;
    }

    public void ReportProjectileHit(ProjectileHitReport report)
    {
        if(Build[TheoremSchool.Fractal]<3 || !report.IsSplit || report.Structure is null || report.ShotGroupId<=0) return;
        if(!_fractalTargets.TryGetValue(report.ShotGroupId,out var group))
            _fractalTargets[report.ShotGroupId]=group=new FractalHitGroup { ExpiresAt=_roomClock+.45f };
        if(group.ExpiresAt < _roomClock) return;
        group.Targets.Add(report.Structure.GetInstanceId());
        if(group.Targets.Count>=2)
        {
            Player.Weapon.ReduceFireCooldown(.2f);
            _fractalTargets.Remove(report.ShotGroupId);
        }
    }

    private bool ActivateBisector()
    {
        var target = _targeting.Find(Player.GetGlobalMousePosition(), Director.Enemies);
        if (!target.HasValue) return false;
        var structure = target.Value.Enemy.Structure;
        var largest = AngleIds.All.OrderByDescending(angle => structure.State.Angles[angle]).ThenBy(angle => angle).First();
        var smallest = AngleIds.All.OrderBy(angle => structure.State.Angles[angle]).ThenBy(angle => angle).First();
        var transfer = Math.Max(0, (structure.State.Angles[largest] - 60000) / 4);
        if (transfer <= 0) return false;
        var deltas = new int[3];
        deltas[(int)largest] = -transfer;
        deltas[(int)smallest] = transfer;
        structure.ApplyAngleDeltas(deltas[0],deltas[1],deltas[2],"angle_bisector",absorbPositiveWithShield:false);
        TryEuclidRecovery(structure);
        var vertices = Pool.GetWorldVertices(structure);
        Pool.Vfx.BisectorTransfer(vertices, largest, smallest, transfer);
        return true;
    }

    private bool ActivateRiemann()
    {
        var position = Player.GetGlobalMousePosition();
        var field = new CurvatureField2D { GlobalPosition = position, ZIndex = 1 };
        GetParent().AddChild(field);
        Pool.RegisterCurvatureField(field);
        Pool.Vfx.CurvatureEntry(position, (position - Player.GlobalPosition).Normalized());
        return true;
    }

    private bool ActivateSimilarity()
    {
        _similarityShots = 3;
        Pool.Vfx.SimilarityReady(Player.GlobalPosition);
        return true;
    }

    private void OnResolvedHit(ResolvedHitVfx hit)
    {
        TryEuclidRecovery(hit.Structure);
    }

    private void TryEuclidRecovery(StructureComponent structure)
    {
        if(_euclidRecovered || Build[TheoremSchool.Euclid]<3 || structure.State.Id!=CombatantId.Enemy) return;
        if(AngleIds.All.Any(angle=>structure.State.Angles[angle]>=150000))
        {
            _euclidRecovered=true; Player.Weapon.AddAmmo(2); Player.ReduceDashCooldown(.6f);
            Pool.Vfx.Phase(Player.GlobalPosition,new Color("#B9FFF8"),62f);
        }
    }

    private void OnDashStarted(Vector2 origin,Vector2 direction)
    {
        if(!_riftArmed || Build[TheoremSchool.NonEuclid]<3) return;
        _riftArmed=false;
        Pool.Vfx.MobiusBand(origin, origin + direction * PlayerController.DashSpeed * PlayerController.DashDuration);
        var rift=new RiftTrail2D { Start=origin, End=origin+direction*PlayerController.DashSpeed*PlayerController.DashDuration,
            Enemies=()=>Director.Enemies, ZIndex=1 };
        GetParent().AddChild(rift);
    }
}
