using System.Collections.Generic;
using System.Diagnostics;

namespace OmniTab;

/// <summary>
/// How long each part of a job took, the parts one after another, for a log line such as
/// "restore 0, SetForegroundWindow 1, wait 11" (in ms). For the slow first Alt+Tab after
/// plugging in a monitor (To do 13): which call takes the time.
/// </summary>
internal sealed class PartTimes
{
    private readonly long _start = Stopwatch.GetTimestamp();
    private readonly List<string> _parts = [];
    private long _last;

    public PartTimes()
    {
        _last = _start;
    }

    /// <summary>All the parts' time so far, in ms.</summary>
    public long Milliseconds => (long)Stopwatch.GetElapsedTime(_start).TotalMilliseconds;

    /// <summary>Ends a part: the time since the part before ended, or since this was made.</summary>
    public void End(string part)
    {
        long now = Stopwatch.GetTimestamp();
        _parts.Add($"{part} {Stopwatch.GetElapsedTime(_last, now).TotalMilliseconds:0}");
        _last = now;
    }

    /// <summary>The parts with their times in ms, in the order they ended.</summary>
    public override string ToString()
    {
        return string.Join(", ", _parts);
    }
}
