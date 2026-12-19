using System.Globalization;

namespace Tellurian.Trains.Dispatch.Client.Components;

// How much a drawing is enlarged from the size where all of it is seen.
public readonly record struct Zoom
{
    private const int MostSteps = 6;
    private const double Step = 1.4;

    private int Steps { get; init; }

    public bool IsAllSeen => Steps == 0;

    public bool IsGreatest => Steps == MostSteps;

    public double Times => Math.Pow(Step, Steps);

    // As CSS takes it, whatever the browser's language.
    public string Factor => Times.ToString("0.##", CultureInfo.InvariantCulture);

    public Zoom In() => this with { Steps = Math.Min(Steps + 1, MostSteps) };

    public Zoom Out() => this with { Steps = Math.Max(Steps - 1, 0) };
}
