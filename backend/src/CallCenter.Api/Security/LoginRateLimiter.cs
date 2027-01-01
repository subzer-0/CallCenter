using Microsoft.Extensions.Options;

namespace CallCenter.Api.Security;

public sealed class LoginLimitOptions
{
    public int AttemptsPerAccount { get; set; } = 5;
    public int AttemptsPerAddress { get; set; } = 100;
    public int WindowSeconds { get; set; } = 60;
}

/// <summary>
/// Slows down password guessing. The strict limit is per account and address, so that one person's mistakes
/// do not block the colleagues behind the same office address, and a stranger cannot lock someone else out.
/// The loose limit per address stops one machine from trying many accounts. Counts are kept in memory, per instance.
/// </summary>
public sealed class LoginRateLimiter(IOptions<LoginLimitOptions> options, TimeProvider time)
{
    private readonly int perAccount = Math.Max(1, options.Value.AttemptsPerAccount);
    private readonly int perAddress = Math.Max(1, options.Value.AttemptsPerAddress);
    private readonly TimeSpan length = TimeSpan.FromSeconds(Math.Max(1, options.Value.WindowSeconds));
    private readonly Lock gate = new();
    private readonly Dictionary<string, Window> windows = [];
    private long lastCleanup = time.GetTimestamp();

    /// <summary>
    /// Counts an attempt before its result is known, so that many at once cannot slip past the limit.
    /// A refused attempt counts towards neither limit, so retrying a blocked account cannot block its neighbours.
    /// </summary>
    public LoginAttempt Start(string action, string address, string userName)
    {
        lock (gate)
        {
            RemoveEndedWindows();
            // The address comes first, so a blocked one cannot fill the memory with made-up names.
            var everyone = GetWindow(address);
            if (everyone.Count >= perAddress)
            {
                return new LoginAttempt(Remaining(everyone), null);
            }

            var account = GetWindow($"{action}|{address}|{userName.Trim().ToLowerInvariant()}");
            if (account.Count >= perAccount)
            {
                return new LoginAttempt(Remaining(account), null);
            }

            account.Count++;
            everyone.Count++;
            return new LoginAttempt(null, () =>
            {
                lock (gate)
                {
                    account.Count--;
                    everyone.Count--;
                }
            });
        }
    }

    private Window GetWindow(string key)
    {
        if (!windows.TryGetValue(key, out var window) || Remaining(window) <= TimeSpan.Zero)
        {
            windows[key] = window = new Window(time.GetTimestamp());
        }

        return window;
    }

    private TimeSpan Remaining(Window window) => length - time.GetElapsedTime(window.Started);

    private void RemoveEndedWindows()
    {
        if (time.GetElapsedTime(lastCleanup) < length)
        {
            return;
        }

        lastCleanup = time.GetTimestamp();
        foreach (var (key, window) in windows)
        {
            if (Remaining(window) <= TimeSpan.Zero)
            {
                windows.Remove(key);
            }
        }
    }

    private sealed class Window(long started)
    {
        public long Started { get; } = started;
        public int Count { get; set; }
    }
}

/// <param name="Wait">How long to wait when there have been too many attempts, otherwise null.</param>
/// <param name="Forgive">Takes the attempt back out of the count. Null when the attempt was refused.</param>
public sealed record LoginAttempt(TimeSpan? Wait, Action? Forgive);
