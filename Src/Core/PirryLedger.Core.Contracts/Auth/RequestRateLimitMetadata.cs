namespace PirryLedger.Core.Contracts.Auth;

public sealed class RequestRateLimitMetadata
{
    public RequestRateLimitMetadata(int maxRequests, TimeSpan window)
    {
        if (maxRequests < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxRequests));
        }

        if (window <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(window));
        }

        MaxRequests = maxRequests;
        Window = window;
    }

    public int MaxRequests { get; }

    public TimeSpan Window { get; }
}
