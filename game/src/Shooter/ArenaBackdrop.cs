using Godot;

namespace TriangleBrawl.Game.Shooter;

public sealed partial class ArenaBackdrop : Node2D
{
    private static readonly Color Background = new("#0D1218");
    private static readonly Color Grid = new("#18242D");
    private static readonly Color Boundary = new("#2B4A55");

    public override void _Draw()
    {
        DrawRect(new Rect2(-16, -16, 1632, 932), Background);
        for (var x = 40; x < 1600; x += 80)
        {
            DrawLine(new Vector2(x, 72), new Vector2(x, 840), Grid, 1f);
        }

        for (var y = 72; y < 840; y += 80)
        {
            DrawLine(new Vector2(40, y), new Vector2(1560, y), Grid, 1f);
        }

        DrawRect(new Rect2(40, 72, 1520, 768), Boundary, false, 2f);
        DrawLine(new Vector2(800, 96), new Vector2(800, 816), new Color("#20323A"), 1f);
    }
}
