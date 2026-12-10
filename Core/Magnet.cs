using System.Numerics;

namespace Gamepad.Core;

/// <summary>
/// The pull toward people: while the pointer stick moves the pointer toward someone near it, the move bends toward them, so the pointer lands on
/// a person without fine aiming. It never moves a pointer at rest, never holds back a pointer moving away (helps to land, never to leave), and
/// stays off at full tilt (a fast sweep across the screen goes where it is pushed).
/// </summary>
public static class Magnet
{
    /// <summary>Above this stick tilt (0..1) the pointer is sweeping, not aiming: no pull.</summary>
    public const float SweepTilt = 0.9f;

    /// <summary>
    /// This frame's pointer move, bent toward the nearest person whose body line (feet to head, on the screen) lies within <paramref name="radius"/>
    /// of where the pointer is going. The bend is at most <paramref name="strength"/> times the move's own length (0: off, 1: strong).
    /// </summary>
    /// <param name="pointer">Where the pointer is (pixels).</param>
    /// <param name="move">The stick's move this frame (pixels).</param>
    /// <param name="tilt">How far the pointer stick is pushed (0..1).</param>
    /// <param name="people">Each person's body line on the screen (pixels).</param>
    public static Vector2 Pull(Vector2 pointer, Vector2 move, float tilt, IReadOnlyList<(Vector2 Feet, Vector2 Head)> people, float radius, float strength)
    {
        if (strength <= 0 || radius <= 0 || tilt <= 0 || tilt >= SweepTilt || people.Count == 0) return move;
        float length = move.Length();
        if (length <= 0 || !float.IsFinite(length)) return move;
        var next = pointer + move;
        float best = radius;
        Vector2? nearest = null;
        foreach (var (feet, head) in people)
        {
            var q = Closest(feet, head, next);
            float d = Vector2.Distance(q, next);
            if (d < best) (best, nearest) = (d, q);
        }
        if (nearest is not { } target) return move;
        // Only toward: a pointer leaving the person is never pulled back.
        if (Vector2.Dot(move, target - pointer) <= 0) return move;
        var pull = target - next;
        float cap = length * Math.Clamp(strength, 0, 1);
        float pullLength = pull.Length();
        if (pullLength > cap) pull *= cap / pullLength;
        return move + pull;
    }

    /// <summary>The point of the segment a..b nearest to p.</summary>
    public static Vector2 Closest(Vector2 a, Vector2 b, Vector2 p)
    {
        var ab = b - a;
        float l2 = ab.LengthSquared();
        if (l2 <= 1e-6f) return a;
        float t = Math.Clamp(Vector2.Dot(p - a, ab) / l2, 0, 1);
        return a + ab * t;
    }
}
