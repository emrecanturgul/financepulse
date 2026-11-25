using System.Security.Cryptography;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Features.ExchangeRates;
using FinPulse.DemoData.Generation;
using FinPulse.Domain.Entities;
using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;
using FinPulse.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.DemoData.Seeding;

public sealed record SeedSettings(DemoDataOptions Data, decimal FallbackUsdRate, bool Replace);

public sealed record SeedResult(
    Guid CompanyId,
    string ManagerEmail,
    string ViewerEmail,
    string ManagerPassword,
    string ViewerPassword,
    int TransactionCount,
    int FxPositionCount,
    int FallbackRateCount,
    IReadOnlyList<LabelRecord> Labels);

public sealed record LabelRecord(AnomalyLabel Label, IReadOnlyList<Guid> TransactionIds, int AffectedTransactionCount);

// Safe to run twice: refuses when the demo company exists, unless Replace is set.
public sealed class DemoSeeder(AppDbContext db, IPasswordHasher hasher)
{
    public const string CompanyName = "Demo Ambalaj Sanayi A.Ş.";
    public const string ManagerEmail = "manager@finpulse.local";
    public const string ViewerEmail = "viewer@finpulse.local";
    private const string EmailDomain = "@finpulse.local";

    public async Task<SeedResult> SeedAsync(SeedSettings settings, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        await EnsureCleanAsync(settings.Replace, ct);

        var data = new DemoDataGenerator(settings.Data).Generate();
        var start = settings.Data.Start;
        var end = settings.Data.End;

        var company = new Company(CompanyName, null, new DateTimeOffset(start.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero));
        var managerPassword = NewPassword();
        var viewerPassword = NewPassword();
        var now = DateTimeOffset.UtcNow;
        var manager = new User(company.Id, ManagerEmail, hasher.Hash(managerPassword), "Demo Yönetici", UserRole.Manager, now);
        var viewer = new User(company.Id, ViewerEmail, hasher.Hash(viewerPassword), "Demo Görüntüleyici", UserRole.Viewer, now);

        var categories = data.Categories.ToDictionary(c => c.Name, c => new Category(company.Id, c.Name, c.Type));

        // Real rates when imported; a constant otherwise (counted and reported, never silent).
        var lookup = new ExchangeRateLookup(db);
        var rateCache = new Dictionary<DateOnly, decimal?>();
        var fallbackCount = 0;

        var transactions = new List<Transaction>(data.Transactions.Count);
        var idsByAnomaly = new Dictionary<string, List<Guid>>();
        foreach (var row in data.Transactions)
        {
            decimal? rate = null;
            if (row.Currency != CurrencyCode.TRY)
            {
                if (!rateCache.TryGetValue(row.Date, out var found))
                {
                    // Company buys foreign currency at the bank's selling rate (domain decision 2).
                    found = (await lookup.FindOnOrBeforeAsync(row.Currency, row.Date, ct))?.SellingRate;
                    rateCache[row.Date] = found;
                }

                if (found is null)
                    fallbackCount++;

                rate = found ?? settings.FallbackUsdRate;
            }

            var createdAt = new DateTimeOffset(row.Date.ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero);
            var t = new Transaction(categories[row.CategoryName], row.Date, new Money(row.Amount, row.Currency), rate, row.Description, createdAt);
            transactions.Add(t);

            if (row.AnomalyId is not null)
            {
                if (!idsByAnomaly.TryGetValue(row.AnomalyId, out var list))
                    idsByAnomaly[row.AnomalyId] = list = [];
                list.Add(t.Id);
            }
        }

        var positions = BuildFxPositions(company.Id, end);

        db.Companies.Add(company);
        db.Users.AddRange(manager, viewer);
        db.Categories.AddRange(categories.Values);
        db.Transactions.AddRange(transactions);
        db.FxPositions.AddRange(positions);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var labels = data.Anomalies.Select(a =>
        {
            var ids = idsByAnomaly.GetValueOrDefault(a.Id) ?? [];
            // A level shift touches hundreds of rows; the label keeps the count, not the list.
            return a.Type == AnomalyType.LevelShift
                ? new LabelRecord(a, [], ids.Count)
                : new LabelRecord(a, ids, ids.Count);
        }).ToList();

        return new SeedResult(company.Id, ManagerEmail, ViewerEmail, managerPassword, viewerPassword,
            transactions.Count, positions.Count, fallbackCount, labels);
    }

    private static List<FxPosition> BuildFxPositions(Guid companyId, DateOnly end)
    {
        DateTimeOffset At(int daysBeforeEnd) => new(end.AddDays(-daysBeforeEnd).ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero);

        return
        [
            new(companyId, FxPositionKind.Liability, new Money(350_000m, CurrencyCode.USD), "Banka - ithalat kredisi", end.AddDays(90), At(60)),
            new(companyId, FxPositionKind.Liability, new Money(120_000m, CurrencyCode.EUR), "Yurt dışı tedarikçi", end.AddDays(45), At(40)),
            new(companyId, FxPositionKind.Asset, new Money(150_000m, CurrencyCode.USD), "Yurt dışı müşteri - ihracat alacağı", end.AddDays(30), At(20)),
        ];
    }

    // Only ever deletes a company that is clearly demo data: fixed name and every user on @finpulse.local.
    private async Task EnsureCleanAsync(bool replace, CancellationToken ct)
    {
        var emails = new[] { ManagerEmail, ViewerEmail };
        var existingCompany = await db.Companies.FirstOrDefaultAsync(c => c.Name == CompanyName, ct);
        var emailOwners = await db.Users.Where(u => emails.Contains(u.Email)).Select(u => u.CompanyId).Distinct().ToListAsync(ct);

        if (existingCompany is null && emailOwners.Count == 0)
            return;

        if (!replace)
            throw new InvalidOperationException("Demo data already exists. Run again with --replace to delete and recreate it.");

        if (existingCompany is null || emailOwners.Any(id => id != existingCompany.Id))
            throw new InvalidOperationException("The demo e-mail addresses belong to another company; refusing to delete anything.");

        var users = await db.Users.Where(u => u.CompanyId == existingCompany.Id).Select(u => u.Email).ToListAsync(ct);
        if (users.Any(e => !e.EndsWith(EmailDomain, StringComparison.Ordinal)))
            throw new InvalidOperationException("The demo company has non-demo users; refusing to delete it.");

        var id = existingCompany.Id;
        await db.Transactions.Where(t => t.CompanyId == id).ExecuteDeleteAsync(ct);
        await db.FxPositions.Where(p => p.CompanyId == id).ExecuteDeleteAsync(ct);
        await db.Categories.Where(c => c.CompanyId == id).ExecuteDeleteAsync(ct);
        // Refresh tokens go with their users (cascade).
        await db.Users.Where(u => u.CompanyId == id).ExecuteDeleteAsync(ct);
        await db.Companies.Where(c => c.Id == id).ExecuteDeleteAsync(ct);
    }

    // No look-alike characters, so the printed password is easy to copy by eye.
    private static string NewPassword()
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
        return string.Create(16, 0, (span, _) =>
        {
            for (var i = 0; i < span.Length; i++)
                span[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
        });
    }
}
