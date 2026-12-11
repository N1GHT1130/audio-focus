using System.Diagnostics;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

const float TriggerThreshold = 0.01f;
const int PollIntervalMs = 50;

if (args is ["--help"] or ["-h"])
{
    PrintUsage();
    return 0;
}

if (CommandLineOptions.Parse(args) is not { } options)
{
    PrintUsage();
    return 2;
}
var (triggerApp, musicApp, volumePercent, microphoneEnabled, microphoneThreshold) = options;

// Hold the named handle for this run so two instances cannot restore each other's volumes.
using var instance = new Mutex(false, @"Local\AudioFocus", out var firstInstance);
if (!firstInstance)
{
    Console.Error.WriteLine("AudioFocus is already running.");
    return 1;
}

var volumeLimit = volumePercent / 100f;
var exitRequested = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    exitRequested.Cancel();
};

try
{
    using var devices = new MMDeviceEnumerator();
    using var output = devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
    using var microphone = microphoneEnabled ? devices.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Multimedia) : null;
    using var teamsMute = microphone is not null && triggerApp.Equals("ms-teams", StringComparison.OrdinalIgnoreCase)
        ? new TeamsMuteMonitor() : null;
    var microphoneMonitor = microphone is null ? null : new MicrophoneMonitor(microphone, triggerApp, teamsMute);
    var microphoneWaiting = $"Microphone: waiting for {triggerApp} to use the default input.";

    var manager = output.AudioSessionManager;
    Console.WriteLine($"Output: {output.FriendlyName}");
    Console.WriteLine(microphone is null ? "Microphone: off" : microphoneWaiting);
    Console.WriteLine($"Waiting for {triggerApp} above {TriggerThreshold:P0} with {musicApp} playing. Volume cap: {volumePercent}%.");
    Console.WriteLine("Press Enter or Ctrl+C to stop and restore volume.");

    var enterPressed = Task.Run(Console.ReadLine);
    var clock = Stopwatch.StartNew();
    var envelope = new DuckingEnvelope();
    var controlled = new Dictionary<string, ControlledSession>();
    var restoreFailed = false;
    try
    {
        while (!enterPressed.IsCompleted && !exitRequested.IsCancellationRequested)
        {
            var musicSessions = new List<AudioSessionControl?>();
            try
            {
                manager.RefreshSessions();
                var appHeard = ReadSessions(manager.Sessions, triggerApp, musicApp, musicSessions, TriggerThreshold);
                var micHeard = false;
                if (microphoneMonitor is not null)
                {
                    var previousStatus = microphoneMonitor.Status;
                    micHeard = microphoneMonitor.DetectSound(microphoneThreshold / 100f);
                    if (previousStatus != microphoneMonitor.Status)
                    {
                        Console.WriteLine(microphoneMonitor.Status switch
                        {
                            MicrophoneStatus.Monitoring => $"Microphone: monitoring while {triggerApp} uses the default input. Threshold: {microphoneThreshold}%.",
                            MicrophoneStatus.TeamsMuted => "Microphone: Teams is muted; microphone trigger paused.",
                            MicrophoneStatus.TeamsStateUnavailable => "Microphone: Teams mute state unavailable; microphone trigger paused.",
                            _ => microphoneWaiting
                        });
                    }
                }

                var wasDucking = envelope.IsDucking;
                envelope.Update(clock.ElapsedMilliseconds, appHeard || micHeard);

                if (!wasDucking && envelope.IsDucking)
                {
                    var source = appHeard ? triggerApp : "microphone";
                    if (appHeard && micHeard)
                        source += " + microphone";
                    Console.WriteLine($"Trigger: {source}. Lowering {musicApp}.");
                }
                else if (wasDucking && !envelope.IsDucking && controlled.Count > 0)
                {
                    Console.WriteLine($"Quiet for 2 seconds. Restoring {musicApp}.");
                }

                if (envelope.IsDucking && envelope.Amount > 0)
                    TrackMusicSessions(musicSessions, controlled, volumeLimit);

                if (envelope.Amount == 0)
                {
                    restoreFailed |= !RestoreVolumes(controlled, musicApp);
                }
                else
                {
                    foreach (var entry in controlled.Values)
                    {
                        var nextVolume = entry.OriginalVolume + (volumeLimit - entry.OriginalVolume) * envelope.Amount;
                        if (entry.SetVolume(nextVolume) && envelope.Amount == 1)
                            Console.WriteLine($"{musicApp} volume: {entry.OriginalVolume:P0} -> {entry.AppliedVolume:P0}");
                    }
                }
            }
            finally
            {
                foreach (var session in musicSessions)
                    session?.Dispose();
            }

            Thread.Sleep(PollIntervalMs);
        }
    }
    finally
    {
        restoreFailed |= !RestoreVolumes(controlled, musicApp);
    }

    return restoreFailed ? 1 : 0;
}
catch (Exception error) when (error is CoreAudioException or COMException or InvalidOperationException)
{
    Console.Error.WriteLine($"Windows audio error: {error.Message}");
    return 1;
}

static bool ReadSessions(SessionCollection sessions, string triggerApp, string musicApp,
    List<AudioSessionControl?> musicSessions, float threshold)
{
    var triggerHeard = false;
    for (var i = 0; i < sessions.Count; i++)
    {
        var session = sessions[i];
        try
        {
            if (session.State != AudioSessionState.AudioSessionStateActive)
                continue;

            var app = AudioProcess.GetName(session.GetProcessID);
            if (string.Equals(app, musicApp, StringComparison.OrdinalIgnoreCase))
            {
                musicSessions.Add(session);
                session = null;
            }
            else if (!triggerHeard && string.Equals(app, triggerApp, StringComparison.OrdinalIgnoreCase) &&
                !IsTeamsOutputReference(triggerApp, session))
            {
                triggerHeard = session.AudioMeterInformation.MasterPeakValue > threshold;
            }
        }
        finally
        {
            session?.Dispose();
        }
    }

    return triggerHeard;
}

static bool IsTeamsOutputReference(string app, AudioSessionControl session) =>
    // This Teams session meters the device mix even when the meeting is silent.
    string.Equals(app, "ms-teams", StringComparison.OrdinalIgnoreCase) &&
    session.GetSessionIdentifier.EndsWith("%b{6366FC13-EB5A-47AD-816E-1375EEBDB691}", StringComparison.OrdinalIgnoreCase);

static void TrackMusicSessions(List<AudioSessionControl?> sessions, Dictionary<string, ControlledSession> controlled, float volumeLimit)
{
    for (var i = 0; i < sessions.Count; i++)
    {
        var session = sessions[i]!;
        var id = session.GetSessionInstanceIdentifier;
        if (controlled.ContainsKey(id))
            continue;

        var volume = session.SimpleAudioVolume.Volume;
        if (volume <= volumeLimit)
            continue;

        controlled.Add(id, new ControlledSession(session, volume));
        sessions[i] = null; // Keep the session until it has been restored, even if playback pauses.
    }
}

static bool RestoreVolumes(Dictionary<string, ControlledSession> controlled, string musicApp)
{
    var succeeded = true;
    foreach (var entry in controlled.Values)
    {
        using var session = entry.Session;
        try
        {
            entry.SetVolume(entry.OriginalVolume);
            Console.WriteLine($"{musicApp} restored to {session.SimpleAudioVolume.Volume:P0}");
        }
        catch (Exception error) when (error is CoreAudioException or COMException)
        {
            succeeded = false;
            Console.Error.WriteLine($"Could not restore {musicApp}: {error.Message}");
        }
    }

    controlled.Clear();
    return succeeded;
}

static void PrintUsage() =>
    Console.WriteLine("Usage: dotnet run -- [trigger-process] [music-process] [volume-percent] [--mic] [--mic-threshold PERCENT]\nDefaults: msedge chrome 20, microphone off, microphone threshold 1%\n--mic: read the default microphone level while the trigger process uses it. In desktop Teams, the microphone must also be unmuted.");

internal sealed class ControlledSession(AudioSessionControl session, float originalVolume)
{
    public AudioSessionControl Session { get; } = session;
    public float OriginalVolume { get; } = originalVolume;
    public float AppliedVolume { get; private set; } = originalVolume;

    public bool SetVolume(float volume)
    {
        if (volume == AppliedVolume)
            return false;

        Session.SimpleAudioVolume.Volume = volume;
        AppliedVolume = volume;
        return true;
    }
}
