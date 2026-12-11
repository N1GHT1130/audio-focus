internal sealed class DuckingEnvelope
{
    private const long AttackMs = 200;
    private const long HoldMs = 2000;
    private const long ReleaseMs = 1000;

    private long? lastSoundAt;
    private long changedAt;
    private float amountAtChange;

    public bool IsDucking { get; private set; }
    public float Amount { get; private set; }

    public void Update(long now, bool soundDetected)
    {
        if (soundDetected)
            lastSoundAt = now;

        var elapsed = now - changedAt;
        Amount = IsDucking
            ? Math.Clamp(amountAtChange + elapsed / (float)AttackMs, 0f, 1f)
            : Math.Clamp(amountAtChange - elapsed / (float)ReleaseMs, 0f, 1f);

        var shouldDuck = lastSoundAt is long lastSound && now - lastSound < HoldMs;
        if (shouldDuck == IsDucking)
            return;

        // Reverse the fade from its current level if sound returns during recovery.
        amountAtChange = Amount;
        changedAt = now;
        IsDucking = shouldDuck;
    }
}
