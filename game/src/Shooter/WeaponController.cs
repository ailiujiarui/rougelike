using Godot;
using TriangleBrawl.Core.Realtime;

namespace TriangleBrawl.Game.Shooter;

public sealed partial class WeaponController : Node2D
{
    public const int MagazineSize = 18;
    public const float FireRate = 6f;
    public const float ReloadSeconds = 1.15f;

    public ProjectilePool? Pool { get; set; }

    public TheoremBuild? Build { get; set; }
    public ActiveTheoremRuntime? ActiveTheorems { get; set; }
    public RelicRuntime? Relics { get; set; }

    public int Ammo { get; private set; } = MagazineSize;

    public int BasicTargetDelta { get; set; } = 4000;

    public int OverloadEvery { get; set; }

    public float FireRateScale { get; set; } = 1f;

    public float ProjectileSpeedScale { get; set; } = 1f;

    public bool IsReloading { get; private set; }

    public bool InputEnabled { get; set; } = true;

    private float _fireCooldown;
    private float _reloadRemaining;
    private int _shotCount;
    private int _shotGroupId;

    public void AddAmmo(int amount) => Ammo = Math.Min(MagazineSize, Ammo + Math.Max(0, amount));
    public void ReduceFireCooldown(float seconds) => _fireCooldown = Math.Max(0f, _fireCooldown - Math.Max(0f, seconds));

    public override void _PhysicsProcess(double delta)
    {
        if (!InputEnabled)
        {
            return;
        }

        var seconds = (float)delta;
        if (IsReloading)
        {
            _reloadRemaining -= seconds;
            if (_reloadRemaining <= 0f)
            {
                IsReloading = false;
                Ammo = MagazineSize;
            }

            return;
        }

        _fireCooldown = Math.Max(0f, _fireCooldown - seconds);
        if (Input.IsActionJustPressed("reload") || (Ammo == 0 && Input.IsActionPressed("fire")))
        {
            BeginReload();
        }

        if (Input.IsActionPressed("fire") && _fireCooldown <= 0f && Ammo > 0)
        {
            Fire();
        }
    }

    public void Reset()
    {
        Ammo = MagazineSize;
        IsReloading = false;
        _reloadRemaining = 0f;
        _fireCooldown = 0f;
        _shotCount = 0;
        _shotGroupId = 0;
    }

    private void Fire()
    {
        var direction = Vector2.Right.Rotated(GlobalRotation);
        _shotCount++;
        _shotGroupId++;
        var theorem = Build?.PrepareShot() ?? default;
        var overload = theorem.IsOverload || (OverloadEvery > 0 && _shotCount % OverloadEvery == 0);
        var targetDelta = overload ? 7000 : BasicTargetDelta;
        var otherDelta = overload ? 0 : -(int)MathF.Round(BasicTargetDelta * (Relics?.BodyHitScale ?? .70f) / 2f);
        var school = theorem.SplitOnHit
            ? TheoremSchool.Fractal
            : overload && Build?[TheoremSchool.NonEuclid] > 0
                ? TheoremSchool.NonEuclid
                : theorem.PrecisionInjection ? TheoremSchool.Euclid : TheoremSchool.None;
        var similarityEchoCount=0;
        var similarityEchoScale=.55f;
        ActiveTheorems?.TryConsumeSimilarityShot(out similarityEchoCount,out similarityEchoScale);
        if (similarityEchoCount > 0) ActiveTheorems?.Pool.Vfx.SimilarityReady(GlobalPosition);
        Pool?.Fire(GlobalPosition + direction * 48f, direction, new ProjectileSpec(
            CombatFaction.Player,
            overload ? StructureHitKind.Overload : StructureHitKind.Conserved,
            targetDelta,
            otherDelta,
            overload ? 90 : 0,
            (theorem.SpeedScale <= 0f ? 1f : theorem.SpeedScale) * ProjectileSpeedScale,
            theorem.SplitOnHit && similarityEchoCount < 2,
            theorem.SplitCount <= 0 ? 2 : theorem.SplitCount,
            SchoolTag: school,
            HitReporter: report => { Build?.ReportHit(report.Precision, report.Vertex, report.IsSplit); ActiveTheorems?.ReportProjectileHit(report); },
            VertexTargetBonus: theorem.PrecisionInjection ? 3000 : 0,
            RemainingPenetrations: theorem.PrecisionInjection && Build is not null
                && Build[TheoremSchool.Euclid] >= 2 ? 1 : 0,
            PressureTransferRatio: overload && Build is not null
                && Build[TheoremSchool.NonEuclid] >= 2 ? 0.25f : 0f,
            SimilarityEchoCount: similarityEchoCount,
            SimilarityEchoScale: similarityEchoScale,
            ShotGroupId: _shotGroupId,
            HyperbolicParallel: Build?.Has("synergy_hyperbolic") == true,
            MidlineBody: Build?.Has("synergy_midline") == true,
            RecursiveCurvature: Build?.Has("synergy_recursive_curvature") == true));
        Ammo--;
        _fireCooldown = 1f / (FireRate * FireRateScale);
    }

    private void BeginReload()
    {
        if (IsReloading || Ammo == MagazineSize)
        {
            return;
        }

        IsReloading = true;
        _reloadRemaining = ReloadSeconds;
    }
}
