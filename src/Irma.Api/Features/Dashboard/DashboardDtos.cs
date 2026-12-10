using Irma.Api.Domain;

namespace Irma.Api.Features.Dashboard;

public sealed record StatusCounts(int Red, int Yellow, int Green, int Total);

public sealed record NeedsAttentionPerson(
    Guid PersonId,
    string DisplayName,
    ReadinessStatus Status,
    DateTimeOffset LastStatusUpdateAt);

/// <summary>Active people who have not updated their status within the configured threshold.</summary>
public sealed record NeedsAttention(int ThresholdMonths, int Total, IReadOnlyList<NeedsAttentionPerson> Items);

public sealed record RecentChange(
    Guid Id,
    Guid PersonId,
    string PersonName,
    ReadinessStatus? PreviousStatus,
    ReadinessStatus NewStatus,
    string? Note,
    string ChangedByName,
    DateTimeOffset ChangedAt);

public sealed record UpcomingEvent(
    Guid Id,
    string Title,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    bool IsCancelled,
    string? LocationLabel,
    decimal RadiusMiles,
    int LinkedCount,
    int RedCount);

public sealed record DashboardDto(
    StatusCounts Counts,
    NeedsAttention NeedsAttention,
    IReadOnlyList<RecentChange> RecentChanges,
    IReadOnlyList<UpcomingEvent> UpcomingEvents);
