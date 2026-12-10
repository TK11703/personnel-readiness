using Irma.Api.Domain;

namespace Irma.Api.Features.Freshness;

public sealed record StalePersonDto(
    Guid Id,
    string DisplayName,
    string Email,
    ReadinessStatus Status,
    DateTimeOffset LastStatusUpdateAt);

public sealed record StalePersonnelPage(
    int ThresholdMonths,
    IReadOnlyList<StalePersonDto> Items,
    int Total,
    int Page,
    int PageSize);
