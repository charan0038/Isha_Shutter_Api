using System.Collections.Concurrent;

namespace IshaShutter.Api.Services;

public interface ILoginThrottleService
{
    bool IsLockedOut(string key, out int remainingSeconds);
    bool RecordFailure(string key, out int remainingSeconds);
    void Reset(string key);
}

public class LoginThrottleService : ILoginThrottleService
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromSeconds(30);

    private sealed class AttemptState
    {
        public int FailedCount { get; set; }
        public DateTime? LockedUntilUtc { get; set; }
    }

    private readonly ConcurrentDictionary<string, AttemptState> _attempts = new(StringComparer.OrdinalIgnoreCase);

    public bool IsLockedOut(string key, out int remainingSeconds)
    {
        remainingSeconds = 0;
        if (!_attempts.TryGetValue(key, out var state)) return false;

        lock (state)
        {
            if (state.LockedUntilUtc == null) return false;

            var remaining = state.LockedUntilUtc.Value - DateTime.UtcNow;
            if (remaining <= TimeSpan.Zero)
            {
                state.LockedUntilUtc = null;
                state.FailedCount = 0;
                return false;
            }

            remainingSeconds = Math.Max(1, (int)Math.Ceiling(remaining.TotalSeconds));
            return true;
        }
    }

    public bool RecordFailure(string key, out int remainingSeconds)
    {
        remainingSeconds = 0;
        var state = _attempts.GetOrAdd(key, _ => new AttemptState());

        lock (state)
        {
            var now = DateTime.UtcNow;
            if (state.LockedUntilUtc != null)
            {
                var remaining = state.LockedUntilUtc.Value - now;
                if (remaining > TimeSpan.Zero)
                {
                    remainingSeconds = Math.Max(1, (int)Math.Ceiling(remaining.TotalSeconds));
                    return true;
                }

                state.LockedUntilUtc = null;
                state.FailedCount = 0;
            }

            state.FailedCount += 1;
            if (state.FailedCount >= MaxFailedAttempts)
            {
                state.LockedUntilUtc = now.Add(LockoutDuration);
                state.FailedCount = 0;
                remainingSeconds = (int)LockoutDuration.TotalSeconds;
                return true;
            }

            return false;
        }
    }

    public void Reset(string key)
    {
        _attempts.TryRemove(key, out _);
    }
}
