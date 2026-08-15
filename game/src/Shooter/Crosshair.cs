using Godot;

namespace TriangleBrawl.Game.Shooter;

public sealed partial class Crosshair : Node2D
{
    public override void _Process(double delta)
    {
        GlobalPosition = GetGlobalMousePosition();
        QueueRedraw();
    }

    public override void _Draw()
    {
        var color = new Color("#DCEBE5", 0.8f);
        DrawCircle(Vector2.Zero, 9f, new Color(0, 0, 0, 0), false, 1.5f);
        DrawLine(new Vector2(-15, 0), new Vector2(-5, 0), color, 2f);
        DrawLine(new Vector2(5, 0), new Vector2(15, 0), color, 2f);
        DrawLine(new Vector2(0, -15), new Vector2(0, -5), color, 2f);
        DrawLine(new Vector2(0, 5), new Vector2(0, 15), color, 2f);
    }
}
