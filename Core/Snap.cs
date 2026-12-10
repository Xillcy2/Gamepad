using System.Numerics;

namespace Gamepad.Core;

/// <summary>A clickable widget's box on the screen (any unit, the same as the pointer's).</summary>
public readonly record struct Box(float X, float Y, float Width, float Height)
{
    public Vector2 Centre => new(X + Width / 2, Y + Height / 2);
    public bool Contains(Vector2 p) => p.X >= X && p.Y >= Y && p.X < X + Width && p.Y < Y + Height;
}

/// <summary>
/// The D-pad's jump between buttons: from the pointer, the nearest widget in the pressed direction, where a widget off to the side counts as
/// farther (2.5 times its sideways distance) so the jump keeps to a row or a column; nothing behind or beside the pointer is chosen.
/// </summary>
public static class Snap
{
    public const float SideWeight = 2.5f;

    public static Vector2 Unit(PadButton direction) => direction switch
    {
        PadButton.DUp => new(0, -1),
        PadButton.DDown => new(0, 1),
        PadButton.DLeft => new(-1, 0),
        _ => new(1, 0),
    };

    /// <summary>The index of the widget to jump to, or -1 when there is none that way.</summary>
    public static int Choose(Vector2 from, Vector2 direction, IReadOnlyList<Box> boxes)
    {
        int best = -1;
        float bestScore = float.MaxValue;
        for (int i = 0; i < boxes.Count; i++)
        {
            var box = boxes[i];
            if (box.Contains(from) || box.Width <= 0 || box.Height <= 0) continue;
            var v = box.Centre - from;
            float along = Vector2.Dot(v, direction);
            // The nearest point of the box along the direction must be ahead: a wide button beside the pointer is not "to the right".
            float reach = MathF.Abs(direction.X) > 0 ? box.Width / 2 : box.Height / 2;
            if (along - reach * 0.5f <= 0.5f) continue;
            float side = MathF.Abs(v.X * direction.Y - v.Y * direction.X);
            if (side > along * 4 + 40) continue;   // far off to the side: not that way
            float score = along + side * SideWeight;
            if (score < bestScore) (best, bestScore) = (i, score);
        }
        return best;
    }
}
