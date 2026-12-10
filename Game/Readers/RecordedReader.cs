using Gamepad.Core;

namespace Gamepad.Readers;

/// <summary>
/// Plays a recorded pad file (Core/Recording.cs) instead of a real pad, from the moment the first world frame runs, so a test run repeats exactly.
/// Its <c>!</c> steps (a key, a log line) are handed to the frame loop when their time comes. Found as Gamepad.playback.txt in the game's working
/// folder (a test harness's scratch folder) or in the mod folder, or chosen on the settings page (then Gamepad.recording.txt in the mod folder).
/// </summary>
sealed class RecordedReader(Recording recording, string file) : IPadReader
{
    double? start;
    int nextStep;
    readonly Queue<Recording.Step> due = new();

    public string Name => "recorded";
    public string Status => start is null ? $"recording {Path.GetFileName(file)}: waiting for the world"
        : $"recording {Path.GetFileName(file)}: {Frame.Now - start.Value:0.0} of {recording.Length:0.0} s";
    public bool CanRumble => false;
    public bool CanLight => false;
    public Recording Recording => recording;
    public bool Finished => start is { } s && Frame.Now - s > recording.Length;

    /// <summary>Starts the clock (the frame loop calls it once a world with an interface is up).</summary>
    public void Start()
    {
        if (start is not null) return;
        start = Frame.Now;
        Health.Log($"playing {file}: {recording.Lines.Count} pad lines, {recording.Steps.Count} steps, {recording.Length:0.0} s");
    }

    public bool Started => start is not null;

    public PadFrame Poll()
    {
        if (start is not { } s) return PadFrame.None;
        double t = Frame.Now - s;
        while (nextStep < recording.Steps.Count && recording.Steps[nextStep].Time <= t) due.Enqueue(recording.Steps[nextStep++]);
        return recording.At(t);
    }

    public bool TryStep(out Recording.Step step) => due.TryDequeue(out step!);

    public void Rumble(float low, float high, int milliseconds) { }
    public void Light(byte r, byte g, byte b) { }
    public void Dispose() { }
}
