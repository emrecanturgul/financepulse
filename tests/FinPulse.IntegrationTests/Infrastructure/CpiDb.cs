using FinPulse.Application.Features.Inflation;
using FinPulse.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.IntegrationTests.Infrastructure;

// CPI is shared by every company, so tests that need a known table clear it first and again afterwards.
// Safe because the assembly runs its tests one at a time.
public static class CpiDb
{
    public const string TestSource = "Test";

    public static Task ClearAsync(ApiFactory factory) =>
        factory.WithDbAsync(db => db.CpiIndexValues.ExecuteDeleteAsync());

    // Months are (year, month, value); every row is stored under the real series code the reports read.
    public static Task AddAsync(ApiFactory factory, params (int Year, int Month, decimal Value)[] values) =>
        factory.WithDbAsync(async db =>
        {
            var now = new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.Zero);
            db.CpiIndexValues.AddRange(values.Select(v =>
                new CpiIndexValue(CpiSeries.Turkey, new DateOnly(v.Year, v.Month, 1), v.Value, TestSource, now)));
            return await db.SaveChangesAsync();
        });
}
