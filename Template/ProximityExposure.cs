using System;
using System.Collections.Generic;

namespace LegendaryLovers;

internal sealed class ProximityExposure
{
    internal const float LimitSeconds = 10f;
    internal const float Radius = 10f;

    private Dictionary<ulong, double> previous = new();
    private Dictionary<ulong, double> current = new();

    internal static double Advance(double seconds, bool inside, float elapsed) =>
        inside ? Math.Min(LimitSeconds, seconds + elapsed) : 0f;

    internal void BeginFrame() => current.Clear();

    // Only include players who are alive and inside the field this frame.
    internal bool Expose(ulong playerId, float elapsed)
    {
        previous.TryGetValue(playerId, out double seconds);
        double updated = Advance(seconds, true, elapsed);
        current[playerId] = updated;
        return updated >= LimitSeconds - 0.000001;
    }

    internal void EndFrame() => (previous, current) = (current, previous);

    internal void Reset()
    {
        previous.Clear();
        current.Clear();
    }
}
