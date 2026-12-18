namespace ChatGPTUsage.Windows;

// The two providers have different normal intervals and recover independently.
internal sealed class RefreshSchedule
{
    private DateTimeOffset next;
    private int retries;

    internal bool IsDue(DateTimeOffset now) => now >= next;

    internal void RequestRefresh()
    {
        next = default;
        retries = 0;
    }

    internal void Started(DateTimeOffset now, TimeSpan interval) => next = now + interval;

    internal void Succeeded() => retries = 0;

    internal void RetryAfterFailure(DateTimeOffset now)
    {
        // Never postpone a refresh requested while an older request was in flight.
        if (retries >= 2 || IsDue(now)) return;
        var retry = now.AddSeconds(retries == 0 ? 10 : 30);
        retries++;
        if (retry < next) next = retry;
    }
}
