using Godot;
using TriangleBrawl.Core.Model;

namespace TriangleBrawl.Game.Shooter;

public readonly record struct TheoremTarget(EnemyController Enemy, AngleId? Vertex, Vector2 Position);

public sealed class TargetingService
{
    public TheoremTarget? Find(Vector2 cursor, IEnumerable<EnemyController> enemies)
    {
        var candidates = enemies.Where(enemy => GodotObject.IsInstanceValid(enemy)
                && !enemy.Structure.State.IsCollapsed && enemy.CombatEnabled && enemy.IsVisibleInTree())
            .ToArray();
        var vertex = candidates.SelectMany(enemy => enemy.GetChildren().OfType<StructureHitbox>()
                .Where(hitbox => hitbox.Vertex.HasValue)
                .Select(hitbox => new TheoremTarget(enemy, hitbox.Vertex, hitbox.GlobalPosition)))
            .Where(target => target.Position.DistanceTo(cursor) <= 48f)
            .OrderBy(target => target.Position.DistanceSquaredTo(cursor))
            .ThenBy(target => target.Enemy.GetInstanceId()).ThenBy(target => target.Vertex)
            .Cast<TheoremTarget?>().FirstOrDefault();
        if (vertex.HasValue) return vertex;
        return candidates.Where(enemy => enemy.GlobalPosition.DistanceTo(cursor) <= 180f)
            .OrderBy(enemy => enemy.GlobalPosition.DistanceSquaredTo(cursor)).ThenBy(enemy => enemy.GetInstanceId())
            .Select(enemy => (TheoremTarget?)new TheoremTarget(enemy, null, enemy.GlobalPosition)).FirstOrDefault();
    }
}
