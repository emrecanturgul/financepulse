using FinPulse.Application.Abstractions;
using FinPulse.Application.Exceptions;
using FinPulse.Application.Features.Inflation;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Reports;

internal static class RealValuation
{
    // Loads the whole series (a few hundred rows at most); the base month is the latest one with a value.
    public static async Task<CpiScale> LoadScaleAsync(IAppDbContext db, CancellationToken cancellationToken)
    {
        var values = await db.CpiIndexValues.AsNoTracking()
            .Where(x => x.SeriesCode == CpiSeries.Turkey)
            .ToDictionaryAsync(x => x.Month, x => x.Value, cancellationToken);

        if (values.Count == 0)
            throw new ConflictException("Reel değerleme için TÜFE verisi henüz yüklenmedi. Lütfen daha sonra tekrar deneyin ya da nominal değerleri kullanın.");

        return new CpiScale(values);
    }
}
