namespace FinPulse.Application.Common;

// One page of a long list plus the total, so the client can draw "1–50 / 1.667" and the page buttons.
public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
