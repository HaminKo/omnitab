using System;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Windows.Automation;

namespace GuiTest;

/// <summary>A check that failed; it stops the test.</summary>
internal sealed class CheckFailed(string message) : Exception(message);

/// <summary>
/// The test's checks. Each passed one prints a line saying what works; the first that fails
/// stops the test with what was expected and what was found.
/// </summary>
internal static class Checks
{
    /// <summary>How many checks passed so far.</summary>
    public static int Passed { get; private set; }

    /// <summary>Passes or stops the test. DoesNotReturnIf: after Check(x != null, ...) x isn't null.</summary>
    public static void Check([DoesNotReturnIf(false)] bool passed, string what, string found)
    {
        if (!passed)
        {
            throw new CheckFailed($"{what}: {found}");
        }

        Pass(what);
    }

    /// <summary>
    /// Waits until the condition holds, for at most this many seconds: OmniTab does what it's
    /// told on its own thread, a little later. found: what there is instead, for the message
    /// if it never holds.
    /// </summary>
    public static void WaitUntil(string what, Func<bool> condition, Func<string> found, double seconds = 3)
    {
        Stopwatch watch = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                if (condition())
                {
                    Pass(what);
                    return;
                }
            }
            catch (ElementNotAvailableException)
            {
                // A tile went away while being read (the switcher closing or laid out
                // again): look again.
            }

            if (watch.Elapsed.TotalSeconds > seconds)
            {
                throw new CheckFailed($"{what}: not within {seconds} s; {found()}");
            }

            Thread.Sleep(50);
        }
    }

    private static void Pass(string what)
    {
        Passed++;
        Console.WriteLine($"ok    {what}");
    }
}
