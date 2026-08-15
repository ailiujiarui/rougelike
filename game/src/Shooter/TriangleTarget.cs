using Godot;
using TriangleBrawl.Core.Model;
using TriangleBrawl.Core.Realtime;

namespace TriangleBrawl.Game.Shooter;

public sealed partial class TriangleTarget : Node2D
{
    private TriangleBody2D _body = null!;
    private StructureHitbox _bodyHitbox = null!;
    private readonly Dictionary<AngleId, StructureHitbox> _vertexHitboxes = new();
    private StructureComponent _structure = null!;

    public ProjectilePool? Pool { get; set; }

    public StructureComponent Structure => _structure;

    public override void _Ready()
    {
        _structure = new StructureComponent();
        AddChild(_structure);
        _structure.Initialize(StructureState.Create(CombatantId.Enemy, new TriangleAngles(60, 60, 60)));
        _structure.Changed += _ => UpdateGeometry();

        _body = new TriangleBody2D { Name = "TriangleBody2D", IsEnemy = true, Structure = _structure };
        AddChild(_body);
        _body.MoveToFront();

        _bodyHitbox = new StructureHitbox();
        AddChild(_bodyHitbox);
        _bodyHitbox.ConfigureBody(_structure, CombatFaction.Enemy, feedback => _body.PlayHit(feedback));
        Pool?.RegisterHitbox(_bodyHitbox);

        foreach (var angle in AngleIds.All)
        {
            var hitbox = new StructureHitbox();
            AddChild(hitbox);
            hitbox.ConfigureVertex(_structure, angle, 24f, CombatFaction.Enemy,
                feedback => _body.PlayHit(feedback));
            Pool?.RegisterHitbox(hitbox);
            _vertexHitboxes[angle] = hitbox;
        }

        UpdateGeometry();
    }

    public void Reset()
    {
        _structure.Initialize(StructureState.Create(CombatantId.Enemy, new TriangleAngles(60, 60, 60)));
        UpdateGeometry();
    }

    public override void _Process(double delta)
    {
        UpdateGeometry();
    }

    private void UpdateGeometry()
    {
        if (_body is null)
        {
            return;
        }

        _body.RefreshGeometry();
        if (_body.Vertices.Length != 3)
        {
            return;
        }

        _bodyHitbox.UpdatePolygon(_body.Vertices);
        foreach (var angle in AngleIds.All)
        {
            _vertexHitboxes[angle].Position = _body.Vertices[(int)angle];
        }
    }
}
