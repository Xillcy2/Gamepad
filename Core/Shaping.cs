using System.Numerics;

namespace Gamepad.Core;

/// <summary>Turning raw stick readings into usable motion: a round dead zone, the outer edge, and a response curve.</summary>
public static class Stick
{
    /// <summary>
    /// A round ("scaled radial") dead zone: inside <paramref name="inner"/> nothing; from there to <paramref name="outer"/> the length rises from 0
    /// to 1, keeping the direction, so there is no jump at the edge of the dead zone and diagonals keep their angle.
    /// </summary>
    public static Vector2 Shape(Vector2 raw, float inner, float outer = 0.95f)
    {
        float m = raw.Length();
        if (!float.IsFinite(m) || m <= inner || m <= 0) return Vector2.Zero;
        float t = Math.Clamp((m - inner) / Math.Max(outer - inner, 1e-3f), 0, 1);
        return raw / m * t;
    }

    /// <summary>The same direction with the length raised to <paramref name="exponent"/>: slow near the centre, full speed at full tilt.</summary>
    public static Vector2 Curve(Vector2 shaped, float exponent)
    {
        float m = shaped.Length();
        if (m <= 0 || !float.IsFinite(m)) return Vector2.Zero;
        return shaped / m * MathF.Pow(Math.Min(m, 1), Math.Max(exponent, 0.1f));
    }

    /// <summary>One axis with a dead zone (for a single-axis use such as scrolling), scaled so it starts at 0.</summary>
    public static float Axis(float raw, float inner)
    {
        float m = MathF.Abs(raw);
        if (!float.IsFinite(m) || m <= inner) return 0;
        return MathF.Sign(raw) * Math.Clamp((m - inner) / Math.Max(0.95f - inner, 1e-3f), 0, 1);
    }

    /// <summary>The direction a stick points among the four, or null below <paramref name="threshold"/> (the D-pad's job done with a stick).</summary>
    public static PadButton? Direction(Vector2 shaped, float threshold)
    {
        if (shaped.Length() < threshold) return null;
        return MathF.Abs(shaped.X) > MathF.Abs(shaped.Y)
            ? shaped.X > 0 ? PadButton.DRight : PadButton.DLeft
            : shaped.Y > 0 ? PadButton.DDown : PadButton.DUp;
    }
}

/// <summary>
/// A trigger as a button: pressed above <see cref="Press"/>, let go below <see cref="Release"/> (the gap stops a trigger held near one value from
/// flickering). Some DirectInput pads read a trigger as half-pressed until it is first moved, so a trigger counts only after it has been seen at
/// rest once ("armed").
/// </summary>
public sealed class TriggerGate
{
    public float Press { get; set; } = 0.5f;
    public float Release { get; set; } = 0.3f;
    public const float RestBelow = 0.15f;

    bool armed, down;

    public bool Down => down;
    public bool Armed => armed;

    public bool Update(float value)
    {
        if (!float.IsFinite(value)) value = 0;
        if (!armed)
        {
            if (value < RestBelow) armed = true;
            else return down = false;
        }
        down = down ? value > Release : value >= Press;
        return down;
    }

    public void Reset() => armed = down = false;
}
