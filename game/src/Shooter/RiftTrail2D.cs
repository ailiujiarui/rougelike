using Godot;
using TriangleBrawl.Core.Model;
using TriangleBrawl.Core.Realtime;

namespace TriangleBrawl.Game.Shooter;

public sealed partial class RiftTrail2D : Node2D
{
    private readonly HashSet<ulong> _affected=new();
    private float _remaining=.5f;
    public Vector2 Start { get; set; }
    public Vector2 End { get; set; }
    public Func<IEnumerable<EnemyController>> Enemies { get; set; }=()=>Array.Empty<EnemyController>();

    public override void _PhysicsProcess(double delta)
    {
        _remaining-=(float)delta;
        foreach(var enemy in Enemies().Where(IsInstanceValid).Where(enemy=>!enemy.Structure.State.IsCollapsed))
        {
            if(_affected.Contains(enemy.GetInstanceId()) || DistanceToSegment(enemy.GlobalPosition,Start,End)>18f) continue;
            _affected.Add(enemy.GetInstanceId());
            var target=AngleIds.All.OrderByDescending(angle=>enemy.Structure.State.Angles[angle]).ThenBy(angle=>angle).First();
            enemy.Structure.ApplyHit(new StructureHit(target,StructureHitKind.Overload,HitPrecision.Vertex,3000,0,30));
        }
        QueueRedraw(); if(_remaining<=0f) QueueFree();
    }

    public override void _Draw()
    {
        var alpha=Math.Min(1f,_remaining/.12f);
        DrawLine(ToLocal(Start),ToLocal(End),new Color("#F2B84B",.55f*alpha),6f,true);
        DrawDashedLine(ToLocal(Start),ToLocal(End),new Color("#D6A8FF",.8f*alpha),2f,12f);
    }

    private static float DistanceToSegment(Vector2 point,Vector2 start,Vector2 end)
    {
        var segment=end-start; if(segment.LengthSquared()<.001f) return point.DistanceTo(start);
        var t=Mathf.Clamp((point-start).Dot(segment)/segment.LengthSquared(),0f,1f);
        return point.DistanceTo(start+segment*t);
    }
}
