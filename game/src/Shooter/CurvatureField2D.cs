using Godot;

namespace TriangleBrawl.Game.Shooter;

public sealed partial class CurvatureField2D : Node2D
{
    public const float Radius = 110f;
    private float _remaining = 2.4f;
    public ulong FieldId => GetInstanceId();

    public override void _Process(double delta)
    {
        _remaining -= (float)delta;
        QueueRedraw();
        if (_remaining <= 0f) QueueFree();
    }

    public override void _Draw()
    {
        var alpha = Math.Min(1f,_remaining/.25f);
        DrawArc(Vector2.Zero,Radius,0,Mathf.Tau,56,new Color("#F2B84B",.34f*alpha),2f,true);
        for(var index=0;index<6;index++)
        {
            var angle=index*Mathf.Tau/6f+(2.4f-_remaining)*.45f;
            var start=Vector2.Right.Rotated(angle)*Radius*.82f;
            DrawLine(start,start.Normalized()*Radius*.45f,new Color("#F8D787",.28f*alpha),2f);
        }
    }
}
