using System.Diagnostics;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

internal enum MicrophoneStatus { Waiting, TeamsMuted, TeamsStateUnavailable, Monitoring }

internal sealed class MicrophoneMonitor(MMDevice microphone, string triggerApp, TeamsMuteMonitor? teamsMute)
{
    private readonly AudioSessionManager manager = microphone.AudioSessionManager;

    public MicrophoneStatus Status { get; private set; }

    public bool DetectSound(float threshold)
    {
        Status = !TriggerAppIsCapturing() ? MicrophoneStatus.Waiting : teamsMute?.State switch
        {
            TeamsMuteState.Muted => MicrophoneStatus.TeamsMuted,
            TeamsMuteState.Unknown => MicrophoneStatus.TeamsStateUnavailable,
            _ => MicrophoneStatus.Monitoring
        };
        return Status == MicrophoneStatus.Monitoring && !microphone.AudioEndpointVolume.Mute &&
            microphone.AudioMeterInformation.MasterPeakValue > threshold;
    }

    private bool TriggerAppIsCapturing()
    {
        manager.RefreshSessions();
        var sessions = manager.Sessions;
        for (var i = 0; i < sessions.Count; i++)
        {
            using var session = sessions[i];
            if (session.State == AudioSessionState.AudioSessionStateActive &&
                string.Equals(AudioProcess.GetName(session.GetProcessID), triggerApp, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}

internal static class AudioProcess
{
    public static string? GetName(uint processId)
    {
        if (processId == 0)
            return null;

        try
        {
            using var process = Process.GetProcessById((int)processId);
            return process.ProcessName;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException)
        {
            // The process can exit after Windows enumerates its audio session.
            return null;
        }
    }
}
