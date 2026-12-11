using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.UIA3;

internal enum TeamsMuteState { Unknown, Muted, Live }

internal sealed class TeamsMuteMonitor : IDisposable
{
    private const int PollIntervalMs = 300;
    private const int MaxReadingAgeMs = 1000;

    private readonly CancellationTokenSource stop = new();
    private readonly Task worker;
    private volatile Reading latest = new(TeamsMuteState.Unknown, 0);

    public TeamsMuteMonitor() => worker = Task.Run(Poll);

    public TeamsMuteState State
    {
        get
        {
            var reading = latest;
            return Environment.TickCount64 - reading.At <= MaxReadingAgeMs ? reading.State : TeamsMuteState.Unknown;
        }
    }

    public void Dispose()
    {
        stop.Cancel();
        worker.GetAwaiter().GetResult();
        stop.Dispose();
    }

    private void Poll()
    {
        try
        {
            using var automation = new UIA3Automation
            {
                ConnectionTimeout = TimeSpan.FromMilliseconds(300),
                TransactionTimeout = TimeSpan.FromMilliseconds(300)
            };
            AutomationElement? meeting = null;
            do
            {
                var state = TeamsMuteState.Unknown;
                try
                {
                    state = ReadState(automation, ref meeting);
                }
                catch (Exception error) when (IsUnavailable(error))
                {
                    meeting = null;
                }

                latest = new Reading(state, Environment.TickCount64);
            } while (!stop.Token.WaitHandle.WaitOne(PollIntervalMs));
        }
        catch (Exception error) when (IsUnavailable(error))
        {
            // An unavailable accessibility provider must not enable microphone input.
        }
    }

    private static TeamsMuteState ReadState(UIA3Automation automation, ref AutomationElement? meeting)
    {
        // WebView2 can recreate the button when mute changes. Cache only the window.
        var button = meeting?.FindFirstDescendant("microphone-button");
        if (button is null)
        {
            meeting = null;
            foreach (var window in automation.GetDesktop().FindAllChildren())
            {
                var process = AudioProcess.GetName((uint)window.Properties.ProcessId.ValueOrDefault);
                if (!string.Equals(process, "ms-teams", StringComparison.OrdinalIgnoreCase))
                    continue;

                button = window.FindFirstDescendant("microphone-button");
                if (button is not null)
                {
                    meeting = window;
                    break;
                }
            }
        }

        if (button is null || !button.Properties.IsEnabled.ValueOrDefault)
            return TeamsMuteState.Unknown;

        var name = button.Properties.Name.ValueOrDefault;
        if (name?.StartsWith("Unmute mic", StringComparison.OrdinalIgnoreCase) is true)
            return TeamsMuteState.Muted;
        if (name?.StartsWith("Mute mic", StringComparison.OrdinalIgnoreCase) is true)
            return TeamsMuteState.Live;
        return TeamsMuteState.Unknown;
    }

    private static bool IsUnavailable(Exception error) =>
        error is COMException or TimeoutException or UnauthorizedAccessException or InvalidComObjectException;

    private sealed record Reading(TeamsMuteState State, long At);
}
