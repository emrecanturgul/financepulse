using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.ExchangeRates;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Domain.Entities;
using FinPulse.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinPulse.Application.Features.ExchangeRates.ImportExchangeRates;

internal sealed class ImportExchangeRatesCommandHandler(
    IAppDbContext db,
    IExchangeRateSource source,
    ILogger<ImportExchangeRatesCommandHandler> logger) : IRequestHandler<ImportExchangeRatesCommand, ImportExchangeRatesResponse>
{
    // Keeps every EVDS call small (about 26 weeks).
    private const int ChunkDays = 180;

    private static readonly CurrencyCode[] Currencies = [CurrencyCode.USD, CurrencyCode.EUR];

    public async Task<ImportExchangeRatesResponse> Handle(ImportExchangeRatesCommand request, CancellationToken cancellationToken)
    {
        int fetched = 0, inserted = 0;

        foreach (var currency in Currencies)
        {
            foreach (var (chunkFrom, chunkTo) in Chunk(request.From, request.To))
            {
                var rates = await source.GetRatesAsync(currency, chunkFrom, chunkTo, cancellationToken);

                var existing = (await db.ExchangeRates
                    .Where(rate => rate.Currency == currency && rate.Date >= chunkFrom && rate.Date <= chunkTo)
                    .Select(rate => rate.Date)
                    .ToListAsync(cancellationToken)).ToHashSet();

                foreach (var rate in rates.Where(r => r.Date >= chunkFrom && r.Date <= chunkTo).DistinctBy(r => r.Date))
                {
                    fetched++;
                    // Stored rows are not overwritten: a published TCMB rate does not change.
                    if (!existing.Add(rate.Date))
                        continue;

                    db.ExchangeRates.Add(new ExchangeRate(currency, rate.Date, rate.BuyingRate, rate.SellingRate, source.Name));
                    inserted++;
                }

                // Saving per chunk keeps finished work if a later call fails; re-running then only fills the rest.
                await db.SaveChangesAsync(cancellationToken);
            }
        }

        logger.LogInformation("Imported exchange rates {From}..{To}: fetched {Fetched}, inserted {Inserted}",
            request.From, request.To, fetched, inserted);

        return new ImportExchangeRatesResponse(fetched, inserted, fetched - inserted);
    }

    private static IEnumerable<(DateOnly From, DateOnly To)> Chunk(DateOnly from, DateOnly to)
    {
        for (var start = from; start <= to; start = start.AddDays(ChunkDays))
            yield return (start, DateOnly.FromDayNumber(Math.Min(start.DayNumber + ChunkDays - 1, to.DayNumber)));
    }
}
