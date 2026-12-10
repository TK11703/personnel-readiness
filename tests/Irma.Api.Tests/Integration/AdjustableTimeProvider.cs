namespace Irma.Api.Tests.Integration;

/// <summary>Returns the system time unless a test pins it with <see cref="SetUtcNow"/>.</summary>
public sealed class AdjustableTimeProvider : TimeProvider
{
    private DateTimeOffset? _pinned;

    public void SetUtcNow(DateTimeOffset now) => _pinned = now;

    public void Reset() => _pinned = null;

    public override DateTimeOffset GetUtcNow() => _pinned ?? base.GetUtcNow();
}
