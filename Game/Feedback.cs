using Gamepad.Readers;
using Meitou.Simulation;
using Meitou.Simulation.Combat;

namespace Gamepad;

/// <summary>
/// Rumble and the light bar (SDL3 reader): a rumble when one of your people is hit, scaled by the damage (and, if chosen, a light one when they
/// land a hit); the light bar in the chosen colour, flashing red on a hit. Hits come from the game's combat hit feed (AddCombatHitFeed: once a
/// frame on the game thread, the hits of the ticks since the last frame); your people are read from the interface's current snapshot.
/// </summary>
static class Feedback
{
    static float hurt, landed;
    static double flashUntil;
    static (byte, byte, byte)? lastLight;
    static WorldSnapshot? playersOf;
    static readonly HashSet<CharacterId> players = [];

    /// <summary>The hit feed: remembers the strongest hit on and by your people this frame (the list is the game's and reused: nothing is kept).</summary>
    public static void OnHits(IReadOnlyList<CombatHit> hits)
    {
        var o = Options.Current;
        if (!o.Enabled || o.Rumble == RumbleWhen.Off && !o.LightFlash) return;
        if (Gamepad.Frame.Reader is not { } r || !r.CanRumble && !r.CanLight) return;
        var snapshot = Screen.Session?.CurrentSnapshot;
        if (snapshot is null) return;
        if (!ReferenceEquals(snapshot, playersOf))
        {
            playersOf = snapshot;
            players.Clear();
            foreach (var c in snapshot.Characters)
                if (c.IsPlayer) players.Add(c.Id);
        }
        foreach (var hit in hits)
        {
            float damage = (hit.Damage.Cut + hit.Damage.Blunt + hit.Damage.Pierce) * (hit.Damage.Scale > 0 ? hit.Damage.Scale : 1);
            if (players.Contains(hit.Victim)) hurt = Math.Max(hurt, Math.Clamp(damage / 40f, 0.25f, 1f));
            else if (players.Contains(hit.Attacker)) landed = Math.Max(landed, Math.Clamp(damage / 80f, 0.1f, 0.4f));
        }
    }

    /// <summary>Once a frame from the frame loop: plays what the feed found, keeps the light bar's colour.</summary>
    public static void Play(IPadReader reader, Options o)
    {
        try
        {
            if (reader.CanRumble && o.Rumble != RumbleWhen.Off)
            {
                float k = o.RumbleStrength;
                if (hurt > 0) reader.Rumble(hurt * k, hurt * k * 0.8f, (int)(120 + 180 * hurt));
                else if (landed > 0 && o.Rumble == RumbleWhen.Both) reader.Rumble(0, landed * k, 60);
            }
            if (reader.CanLight)
            {
                if (hurt > 0 && o.LightFlash) flashUntil = Gamepad.Frame.Now + 0.25;
                var colour = Gamepad.Frame.Now < flashUntil ? ((byte)255, (byte)20, (byte)10) : o.LightColour;
                if (colour != lastLight)
                {
                    lastLight = colour;
                    reader.Light(colour.Item1, colour.Item2, colour.Item3);
                }
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException) { Health.Error("rumble and light bar", e); }
        hurt = landed = 0;
    }
}
