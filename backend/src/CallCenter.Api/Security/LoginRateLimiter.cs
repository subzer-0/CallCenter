using System.Threading.RateLimiting;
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
public sealed class LoginRateLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<string> byAccount;
    private readonly PartitionedRateLimiter<string> byAddress;

    public LoginRateLimiter(IOptions<LoginLimitOptions> options)
    {
        var window = TimeSpan.FromSeconds(Math.Max(1, options.Value.WindowSeconds));
        byAccount = Create(options.Value.AttemptsPerAccount, window);
        byAddress = Create(options.Value.AttemptsPerAddress, window);
    }

    /// <summary>Counts an attempt. Returns how long to wait when there have been too many, otherwise null.</summary>
    public TimeSpan? Check(string address, string userName) =>
        Acquire(byAddress, address) ?? Acquire(byAccount, $"{address}|{userName.Trim().ToLowerInvariant()}");

    public void Dispose()
    {
        byAccount.Dispose();
        byAddress.Dispose();
    }

    private static TimeSpan? Acquire(PartitionedRateLimiter<string> limiter, string key)
    {
        using var lease = limiter.AttemptAcquire(key);
        if (lease.IsAcquired)
        {
            return null;
        }

        return lease.TryGetMetadata(MetadataName.RetryAfter, out var wait) ? wait : TimeSpan.FromSeconds(1);
    }

    private static PartitionedRateLimiter<string> Create(int attempts, TimeSpan window) =>
        PartitionedRateLimiter.Create<string, string>(key => RateLimitPartition.GetFixedWindowLimiter(
            key, _ => new FixedWindowRateLimiterOptions { PermitLimit = Math.Max(1, attempts), Window = window }));
}
