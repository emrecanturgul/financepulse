using FinPulse.Domain.Entities;
using FinPulse.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.IntegrationTests.Infrastructure;

// Rates are shared by every company, so tests that need a known rates table clear it first and again afterwards.
// Safe because the assembly runs its tests one at a time.
public static class RatesDb
{
    public const string TestSource = "Test";

    public static Task ClearAsync(ApiFactory factory) =>
        factory.WithDbAsync(db => db.ExchangeRates.ExecuteDeleteAsync());

    public static Task AddAsync(ApiFactory factory, params ExchangeRate[] rates) =>
        factory.WithDbAsync(async db =>
        {
            db.ExchangeRates.AddRange(rates);
            return await db.SaveChangesAsync();
        });

    public static ExchangeRate Rate(CurrencyCode currency, DateOnly date, decimal buying) =>
        new(currency, date, buying, buying + 0.1m, TestSource);
}
