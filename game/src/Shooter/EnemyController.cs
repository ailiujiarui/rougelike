using Godot;
using TriangleBrawl.Core.Model;
using TriangleBrawl.Core.Realtime;

namespace TriangleBrawl.Game.Shooter;

public sealed partial class EnemyController : CharacterBody2D
{
    private enum AttackPhase { Cooldown, Telegraph, Burst }

    private readonly Dictionary<AngleId, StructureHitbox> _vertexHitboxes = new();
    private readonly Dictionary<AngleId, Label> _vertexLabels = new();
    private TriangleBody2D _body = null!;
    private StructureHitbox _bodyHitbox = null!;
    private Label _nameLabel = null!;
    private AttackPhase _phase;
    private float _timer;
    private int _shotsRemaining;
    private int _attackCount;
    private Vector2 _aimDirection = Vector2.Left;
    private float _orbitSign = 1f;
    private float _orbitTimer = 2.5f;
    private bool _splitTriggered;
    private float _vulnerableRemaining;
    private readonly List<EnemyController> _supportNodes = new();

    public ProjectilePool Pool { get; set; } = null!;

    public PlayerController Player { get; set; } = null!;

    public EnemyDefinition Definition { get; set; } = EnemyCatalog.Guard;

    public float SpawnDelay { get; set; }

    public bool CombatEnabled { get; set; } = true;

    public StructureComponent Structure { get; private set; } = null!;

    public float TelegraphProgress => _phase == AttackPhase.Telegraph
        ? Mathf.Clamp((Definition.TelegraphSeconds - Math.Max(0f, _timer)) / Math.Max(.01f, Definition.TelegraphSeconds), 0f, 1f)
        : 0f;

    public bool TryGetTelegraphVfx(out EnemyTelegraphVfx telegraph)
    {
        if (_phase != AttackPhase.Telegraph || !CombatEnabled || !IsVisibleInTree()
            || Structure.State.IsCollapsed || Player.Structure.State.IsCollapsed)
        {
            telegraph = default;
            return false;
        }

        telegraph = new EnemyTelegraphVfx(
            GetInstanceId(), GlobalPosition, _aimDirection.Normalized(), TelegraphProgress, Definition.TelegraphSeconds,
            Definition.Radius, Definition.Archetype, Definition.LineColor, _attackCount);
        return true;
    }

    public override void _Ready()
    {
        CollisionLayer = 1 << 2;
        CollisionMask = 0;
        Structure = new StructureComponent();
        AddChild(Structure);
        Structure.Initialize(StructureState.Create(CombatantId.Enemy, Definition.InitialAngles) with
        { StructuralShield = Definition.InitialShield });
        _body = new TriangleBody2D
        {
            IsEnemy = true,
            Structure = Structure,
            Radius = Definition.Radius,
            LineOverride = Definition.LineColor,
            FillOverride = Definition.FillColor,
            Vfx = Pool.Vfx,
        };
        AddChild(_body);
        _bodyHitbox = AddBodyHitbox();
        foreach (var angle in AngleIds.All)
        {
            _vertexHitboxes[angle] = AddVertexHitbox(angle, 20f);
            var label = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
            label.AddThemeFontSizeOverride("font_size", 15);
            label.AddThemeColorOverride("font_color", Definition.LineColor.Lightened(0.35f));
            AddChild(label);
            _vertexLabels[angle] = label;
        }

        _nameLabel = new Label
        {
            Text = Definition.DisplayName,
            Position = new Vector2(-80f, -Definition.Radius - 44f),
            CustomMinimumSize = new Vector2(160f, 24f),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _nameLabel.AddThemeFontSizeOverride("font_size", 14);
        _nameLabel.AddThemeColorOverride("font_color", Definition.LineColor.Lightened(0.2f));
        AddChild(_nameLabel);
        Structure.Changed += _ => { RefreshCollisionGeometry(); CheckBossSplit(); };
        _timer = 0.8f + SpawnDelay;
        UpdateHitboxes();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Structure.State.IsCollapsed)
        {
            Velocity = Vector2.Zero;
            _nameLabel.Hide();
            foreach (var label in _vertexLabels.Values)
            {
                label.Hide();
            }
            QueueRedraw();
            return;
        }

        if (!CombatEnabled || Player.Structure.State.IsCollapsed)
        {
            Velocity = Vector2.Zero;
            QueueRedraw();
            return;
        }

        var seconds = (float)delta;
        UpdateBossPhase(seconds);
        UpdateMovement(seconds);
        UpdateAttack(seconds);
        UpdateHitboxes();
        QueueRedraw();
    }

    private void UpdateMovement(float seconds)
    {
        _orbitTimer -= seconds;
        if (_orbitTimer <= 0f)
        {
            _orbitSign *= -1f;
            _orbitTimer = Definition.Archetype == EnemyArchetype.Hunter ? 1.8f : 2.8f;
        }

        var toPlayer = Player.GlobalPosition - GlobalPosition;
        var distance = Math.Max(1f, toPlayer.Length());
        var direction = toPlayer / distance;
        var radial = distance > Definition.MaximumDistance
            ? direction
            : distance < Definition.MinimumDistance ? -direction : Vector2.Zero;
        var tangent = new Vector2(-direction.Y, direction.X) * _orbitSign;
        var movement = Definition.Archetype switch
        {
            EnemyArchetype.Unstable when _phase == AttackPhase.Telegraph => Vector2.Zero,
            EnemyArchetype.Unstable => radial + tangent * 0.28f,
            EnemyArchetype.Hunter => radial * 0.55f + tangent,
            EnemyArchetype.Colossus => radial,
            EnemyArchetype.Support => tangent * .35f,
            _ => radial * 0.8f + tangent * 0.65f,
        };
        Velocity = movement.LengthSquared() > 0.001f
            ? movement.Normalized() * Definition.MoveSpeed
            : Vector2.Zero;
        MoveAndSlide();
        GlobalPosition = new Vector2(
            Mathf.Clamp(GlobalPosition.X, 110f, 1490f),
            Mathf.Clamp(GlobalPosition.Y, 140f, 760f));
    }

    private void UpdateAttack(float seconds)
    {
        _timer -= seconds;
        switch (_phase)
        {
            case AttackPhase.Cooldown when _timer <= 0f:
                _phase = AttackPhase.Telegraph;
                _timer = Definition.TelegraphSeconds;
                var predictedPlayer = Definition.Archetype == EnemyArchetype.Hunter
                    ? Player.GlobalPosition + Player.Velocity * 0.28f
                    : Player.GlobalPosition;
                _aimDirection = (predictedPlayer - GlobalPosition).Normalized();
                break;
            case AttackPhase.Telegraph when _timer <= 0f:
                _phase = AttackPhase.Burst;
                _shotsRemaining = Definition.BurstCount;
                _timer = 0f;
                _attackCount++;
                break;
            case AttackPhase.Telegraph:
                break;
            case AttackPhase.Burst when _timer <= 0f:
                FireEnemyShot();
                _shotsRemaining--;
                if (_shotsRemaining <= 0)
                {
                    if (Definition.Archetype == EnemyArchetype.Unstable)
                    {
                        ApplySelfOverload();
                    }

                    _phase = AttackPhase.Cooldown;
                    _timer = Definition.RecoverySeconds;
                }
                else
                {
                    _timer = Definition.BurstInterval;
                }
                break;
        }
    }

    private void FireEnemyShot()
    {
        var shotIndex = Definition.BurstCount - _shotsRemaining;
        var overload = (Definition.Archetype == EnemyArchetype.Unstable && shotIndex == 2)
            || (Definition.Archetype == EnemyArchetype.Splitter && shotIndex == Definition.BurstCount - 1);
        var extraction = Definition.Archetype == EnemyArchetype.Hunter
            && _attackCount % 3 == 0
            && shotIndex == Definition.BurstCount - 1;
        var spread = Definition.Archetype switch
        {
            EnemyArchetype.Unstable => (shotIndex - 2) * .14f,
            EnemyArchetype.Colossus => (shotIndex - 2) * .18f,
            EnemyArchetype.Splitter => shotIndex * Mathf.Tau / Definition.BurstCount,
            _ => 0f,
        };
        var direction = _aimDirection.Rotated(spread);
        var spec = new ProjectileSpec(
            CombatFaction.Enemy,
            overload ? StructureHitKind.Overload : StructureHitKind.Conserved,
            extraction ? -4000 : overload ? 5000 : 3000,
            extraction ? 2000 : overload ? 0 : -1500,
            overload ? 48 : 0,
            Definition.Archetype == EnemyArchetype.Hunter ? 1.45f : 1f,
            Visual: extraction ? ProjectileVisual.Extraction
                : overload ? ProjectileVisual.Overload : ProjectileVisual.Standard);
        Pool.Fire(GlobalPosition + direction * (Definition.Radius + 14f), direction, spec);
    }

    private void CheckBossSplit()
    {
        if (Definition.Archetype != EnemyArchetype.Splitter || _splitTriggered || Structure.State.IsCollapsed) return;
        if (!AngleIds.All.Any(a => Structure.State.Angles[a] >= 125000 || Structure.State.Angles[a] <= 25000)) return;
        _splitTriggered = true;
        Structure.IncomingEffectScale = .3f;
        Structure.CollapseProtected = true;
        _nameLabel.Text = "非欧裂变体 · 裂变";
        Pool.Vfx.Phase(GlobalPosition, Definition.LineColor, 150f);
        SpawnSupport(new Vector2(-150, -130)); SpawnSupport(new Vector2(-150, 130));
    }

    private void SpawnSupport(Vector2 offset)
    {
        var node = new EnemyController { Name=$"Support_{_supportNodes.Count+1}", Pool=Pool, Player=Player,
            Definition=EnemyCatalog.Support, SpawnDelay=.15f*_supportNodes.Count, CombatEnabled=true,
            GlobalPosition=GlobalPosition+offset, ZIndex=2 };
        _supportNodes.Add(node); GetParent().AddChild(node); Pool.Vfx.AddBossLink(this, node);
    }

    private void UpdateBossPhase(float seconds)
    {
        if (Definition.Archetype != EnemyArchetype.Splitter || !_splitTriggered) return;
        if (_vulnerableRemaining > 0f)
        {
            _vulnerableRemaining -= seconds;
            if (_vulnerableRemaining <= 0f) { Structure.IncomingEffectScale=1f; _nameLabel.Text=Definition.DisplayName; Pool.Vfx.Phase(GlobalPosition, Definition.LineColor.Darkened(.2f), 85f); }
            return;
        }
        if (_supportNodes.Count > 0 && _supportNodes.All(n => !IsInstanceValid(n) || n.Structure.State.IsCollapsed))
        {
            _supportNodes.Clear(); Structure.CollapseProtected=false; Structure.IncomingEffectScale=1.25f; _vulnerableRemaining=3f;
            _nameLabel.Text="非欧裂变体 · 易伤";
            Pool.Vfx.Phase(GlobalPosition, Colors.White, 135f);
        }
    }

    private void ApplySelfOverload()
    {
        var target = AngleIds.All
            .Where(angle => Structure.State.Angles[angle] < 177000)
            .OrderByDescending(angle => Structure.State.Angles[angle])
            .ThenBy(angle => angle)
            .FirstOrDefault();
        if (Structure.State.Angles[target] >= 177000)
        {
            return;
        }

        Structure.ApplyHit(new StructureHit(
            target,
            StructureHitKind.Overload,
            HitPrecision.Vertex,
            2000,
            0,
            24));
        _body.PlayHit(new HitFeedback(target, HitPrecision.Vertex, 2000, true, Vector2.Zero));
    }

    private StructureHitbox AddBodyHitbox()
    {
        var hitbox = new StructureHitbox();
        AddChild(hitbox);
        hitbox.ConfigureBody(Structure, CombatFaction.Enemy, feedback => _body.PlayHit(feedback));
        Pool.RegisterHitbox(hitbox);
        return hitbox;
    }

    private StructureHitbox AddVertexHitbox(AngleId angle, float radius)
    {
        var hitbox = new StructureHitbox();
        AddChild(hitbox);
        hitbox.ConfigureVertex(Structure, angle, radius, CombatFaction.Enemy,
            feedback => _body.PlayHit(feedback));
        Pool.RegisterHitbox(hitbox);
        return hitbox;
    }

    private void UpdateHitboxes()
    {
        _bodyHitbox.UpdatePolygon(_body.Vertices);
        foreach (var angle in AngleIds.All)
        {
            _vertexHitboxes[angle].Position = _body.Vertices[(int)angle];
            _vertexLabels[angle].Position = _body.Vertices[(int)angle] + new Vector2(10f, -24f);
            _vertexLabels[angle].Text = $"{angle} {Structure.State.Angles[angle] / 1000}°";
        }
    }

    private void RefreshCollisionGeometry()
    {
        _body.RefreshGeometry();
        UpdateHitboxes();
    }
}
