using Godot;
using TriangleBrawl.Core.Model;
using TriangleBrawl.Core.Realtime;

namespace TriangleBrawl.Game.Shooter;

public sealed partial class PlayerController : CharacterBody2D
{
    public const float MoveSpeed = 300f;
    public const float DashSpeed = 900f;
    public const float DashDuration = 0.18f;
    public const float DashCooldown = 1.2f;

    public ProjectilePool Pool { get; set; } = null!;
    public RelicRuntime? Relics { get; set; }

    public StructureComponent Structure { get; private set; } = null!;

    public WeaponController Weapon { get; private set; } = null!;

    public float DashRemaining { get; private set; }

    public float DashCooldownRemaining { get; private set; }

    public float FocusCooldownRemaining { get; set; }

    public float FocusBaseCooldown { get; set; } = 6f;

    public bool InputEnabled { get; set; } = true;

    public bool FocusHalfRefund { get; set; }

    public event Action<Vector2>? HitReceived;
    public event Action<Vector2,Vector2>? DashStarted;

    private TriangleBody2D _body = null!;
    private StructureHitbox _bodyHitbox = null!;
    private Vector2 _dashDirection;
    private readonly Dictionary<AngleId, StructureHitbox> _vertexHitboxes = new();
    private CombatVfxLayer Vfx => Pool.Vfx;

    public override void _Ready()
    {
        Structure = new StructureComponent();
        AddChild(Structure);
        Structure.Initialize(StructureState.Create(CombatantId.Player, new TriangleAngles(60, 60, 60)));

        _body = new TriangleBody2D { IsEnemy = false, Structure = Structure, Radius = 62f, Vfx = Vfx };
        AddChild(_body);

        var collision = new CollisionShape2D { Shape = new CircleShape2D { Radius = 27f } };
        AddChild(collision);

        Weapon = new WeaponController { Pool = Pool };
        AddChild(Weapon);
        Weapon.Position = Vector2.Zero;

        _bodyHitbox = AddBodyHitbox();
        foreach (var angle in AngleIds.All)
        {
            _vertexHitboxes[angle] = AddVertexHitbox(angle, 18f);
        }
        Structure.Changed += _ => RefreshCollisionGeometry();
        UpdateHitboxes();
    }

    public override void _PhysicsProcess(double delta)
    {
        var seconds = (float)delta;
        _body.BindBuild(Weapon.Build);
        Weapon.InputEnabled = InputEnabled && !Structure.State.IsCollapsed;
        if (!InputEnabled || Structure.State.IsCollapsed)
        {
            Velocity = Vector2.Zero;
            Structure.IgnoreExternalHits = true;
            return;
        }

        DashCooldownRemaining = Math.Max(0f, DashCooldownRemaining - seconds);
        FocusCooldownRemaining = Math.Max(0f, FocusCooldownRemaining - seconds);
        if (DashRemaining > 0f)
        {
            DashRemaining = Math.Max(0f, DashRemaining - seconds);
            Velocity = _dashDirection * DashSpeed;
        }
        else
        {
            var input = Input.GetVector("move_left", "move_right", "move_up", "move_down");
            Velocity = input * MoveSpeed;
            if (Input.IsActionJustPressed("dash") && DashCooldownRemaining <= 0f && input.LengthSquared() > 0.01f)
            {
                _dashDirection = input.Normalized();
                DashRemaining = DashDuration;
                DashCooldownRemaining = DashCooldown;
                Velocity = _dashDirection * DashSpeed;
                Vfx.Dodge(GlobalPosition, _dashDirection,
                    _body.Vertices.Select(v => v.Rotated(_body.Rotation)).ToArray());
                DashStarted?.Invoke(GlobalPosition,_dashDirection);
            }
        }

        MoveAndSlide();
        Structure.IgnoreExternalHits = DashRemaining > 0f;
        GlobalPosition = new Vector2(
            Mathf.Clamp(GlobalPosition.X, 54f, 1546f),
            Mathf.Clamp(GlobalPosition.Y, 96f, 804f));

        var aim = GetGlobalMousePosition() - GlobalPosition;
        if (aim.LengthSquared() > 0.001f)
        {
            var angle = aim.Angle();
            Rotation = 0f;
            _body.Rotation = angle;
            Weapon.Rotation = angle;
        }

        UpdateHitboxes();
        if (Input.IsActionJustPressed("focus") && FocusCooldownRemaining <= 0f)
        {
            var focusDegrees = Relics?.FocusDegrees(Weapon.Build?[TheoremSchool.Euclid] >= 2 ? 11 : 8) ?? (Weapon.Build?[TheoremSchool.Euclid] >= 2 ? 11 : 8);
            Structure.Focus(focusDegrees);
            Vfx.Focus(GlobalPosition, _body.Vertices.Select(v => v.Rotated(_body.Rotation)).ToArray());
            FocusCooldownRemaining = FocusBaseCooldown;
            if (FocusHalfRefund)
            {
                FocusCooldownRemaining *= 0.5f;
                FocusHalfRefund = false;
            }
        }
    }

    public void ApplyRoomModifiers(RoomModifiers modifiers)
    {
        Weapon.FireRateScale = modifiers.FireRateScale;
        Weapon.ProjectileSpeedScale = modifiers.ProjectileSpeedScale;
        FocusHalfRefund = modifiers.FocusHalfRefund;
        var state = Structure.State;
        if (modifiers.ShieldDegrees > 0)
        {
            Structure.Initialize(state with { StructuralShield = modifiers.ShieldDegrees * 1000 });
            state = Structure.State;
        }
        if (modifiers.InitialOverloadDegrees > 0)
        {
            Structure.ApplyHit(new StructureHit(AngleId.A, StructureHitKind.Overload,
                HitPrecision.Vertex, modifiers.InitialOverloadDegrees * 1000, 0, 0));
        }
        RefreshCollisionGeometry();
    }

    public void ResetStructure()
    {
        Structure.Initialize(StructureState.Create(CombatantId.Player, new TriangleAngles(60, 60, 60)));
        RefreshCollisionGeometry();
        Structure.IgnoreExternalHits = false;
        DashRemaining = 0f;
        DashCooldownRemaining = 0f;
        FocusCooldownRemaining = 0f;
        Weapon.Reset();
        Weapon.InputEnabled = InputEnabled;
    }

    public void ReduceDashCooldown(float seconds) =>
        DashCooldownRemaining = Math.Max(0f,DashCooldownRemaining-Math.Max(0f,seconds));

    private StructureHitbox AddBodyHitbox()
    {
        var hitbox = new StructureHitbox();
        AddChild(hitbox);
        hitbox.ConfigureBody(Structure, CombatFaction.Player, HandleHitFeedback);
        Pool.RegisterHitbox(hitbox);
        return hitbox;
    }

    private StructureHitbox AddVertexHitbox(AngleId angle, float radius)
    {
        var hitbox = new StructureHitbox();
        AddChild(hitbox);
        hitbox.ConfigureVertex(Structure, angle, radius, CombatFaction.Player, HandleHitFeedback);
        Pool.RegisterHitbox(hitbox);
        return hitbox;
    }

    private void UpdateHitboxes()
    {
        var points = _body.Vertices.Select(vertex => vertex.Rotated(_body.Rotation)).ToArray();
        _bodyHitbox.UpdatePolygon(points);
        foreach (var angle in AngleIds.All)
        {
            _vertexHitboxes[angle].Position = points[(int)angle];
        }
    }

    private void HandleHitFeedback(HitFeedback feedback)
    {
        _body.PlayHit(feedback);
        HitReceived?.Invoke(feedback.SourceDirection);
    }

    private void RefreshCollisionGeometry()
    {
        _body.RefreshGeometry();
        UpdateHitboxes();
    }
}
