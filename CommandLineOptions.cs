internal sealed record CommandLineOptions(string TriggerApp, string MusicApp, int VolumePercent, bool MicrophoneEnabled, int MicrophoneThreshold)
{
    public static CommandLineOptions? Parse(string[] args)
    {
        var microphoneEnabled = false;
        var microphoneThreshold = 1;
        var positional = new List<string>();
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--mic":
                    microphoneEnabled = true;
                    break;
                case "--mic-threshold":
                    if (++i == args.Length || !int.TryParse(args[i], out microphoneThreshold) || microphoneThreshold is < 1 or > 99)
                        return null;
                    break;
                default:
                    if (args[i].StartsWith("--", StringComparison.Ordinal))
                        return null;
                    positional.Add(args[i]);
                    break;
            }
        }

        var triggerApp = ProcessName(positional.ElementAtOrDefault(0) ?? "msedge");
        var musicApp = ProcessName(positional.ElementAtOrDefault(1) ?? "chrome");
        var volumePercent = 20;
        if (positional.Count > 3 || triggerApp.Length == 0 || musicApp.Length == 0 ||
            triggerApp.Equals(musicApp, StringComparison.OrdinalIgnoreCase) ||
            (positional.Count == 3 && (!int.TryParse(positional[2], out volumePercent) || volumePercent is < 0 or > 100)))
            return null;

        return new(triggerApp, musicApp, volumePercent, microphoneEnabled, microphoneThreshold);
    }

    private static string ProcessName(string value)
    {
        value = value.Trim();
        return value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? value[..^4] : value;
    }
}
