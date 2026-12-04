using System.Runtime.InteropServices;
using Terminal.Gui.App;

namespace Valleysoft.Dredge.Explorer.Tui;

// Terminal.Gui paces its main loop at 25 iterations a second and polls input
// every 20 ms, and Windows rounds each of those sleeps up to its 15.6 ms timer
// tick. Together that delays a keypress by up to ~70 ms before any drawing
// starts. While the explorer runs, the loop turns faster and Windows timers
// get 1 ms resolution; idle iterations draw nothing, so this costs little CPU.
internal sealed partial class ResponsiveLoop : IDisposable
{
    private const ushort IterationsPerSecond = 200;
    private const uint TimerResolutionMs = 1;

    private readonly ushort previous;
    private readonly bool timerRaised;

    public ResponsiveLoop()
    {
        previous = Application.MaximumIterationsPerSecond;
        Application.MaximumIterationsPerSecond = IterationsPerSecond;
        if (OperatingSystem.IsWindows())
        {
            try
            {
                timerRaised = TimeBeginPeriod(TimerResolutionMs) == 0;
            }
            catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
            {
            }
        }
    }

    public void Dispose()
    {
        Application.MaximumIterationsPerSecond = previous;
        if (timerRaised)
        {
            _ = TimeEndPeriod(TimerResolutionMs);
        }
    }

    [LibraryImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
    private static partial uint TimeBeginPeriod(uint period);

    [LibraryImport("winmm.dll", EntryPoint = "timeEndPeriod")]
    private static partial uint TimeEndPeriod(uint period);
}
