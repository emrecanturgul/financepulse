using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Inflation;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinPulse.Application.Features.Inflation.ImportCpi;

internal sealed class ImportCpiCommandHandler(
    IAppDbContext db,
    ICpiSource source,
    TimeProvider timeProvider,
    ILogger<ImportCpiCommandHandler> logger) : IRequestHandler<ImportCpiCommand, ImportCpiResponse>
{
    public async Task<ImportCpiResponse> Handle(ImportCpiCommand request, CancellationToken cancellationToken)
    {
        var from = FirstOfMonth(request.From);
        var to = FirstOfMonth(request.To);

        // Monthly data: even ten years is about 120 values, so one call is enough.
        var published = await source.GetMonthlyAsync(from, to, cancellationToken);

        var existing = await db.CpiIndexValues
            .Where(x => x.SeriesCode == source.SeriesCode && x.Month >= from && x.Month <= to)
            .ToDictionaryAsync(x => x.Month, cancellationToken);

        var now = timeProvider.GetUtcNow();
        int fetched = 0, inserted = 0, updated = 0;

        foreach (var item in published.Where(p => p.Month >= from && p.Month <= to).DistinctBy(p => p.Month))
        {
            fetched++;
            if (!existing.TryGetValue(item.Month, out var stored))
            {
                db.CpiIndexValues.Add(new CpiIndexValue(source.SeriesCode, item.Month, item.Value, source.Name, now));
                inserted++;
            }
            else if (stored.Value != item.Value)
            {
                stored.Revise(item.Value, now);
                updated++;
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Imported CPI {From:yyyy-MM}..{To:yyyy-MM}: fetched {Fetched}, inserted {Inserted}, updated {Updated}",
            from, to, fetched, inserted, updated);

        return new ImportCpiResponse(fetched, inserted, updated, fetched - inserted - updated);
    }

    private static DateOnly FirstOfMonth(DateOnly date) => new(date.Year, date.Month, 1);
}
