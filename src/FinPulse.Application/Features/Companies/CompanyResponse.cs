using FinPulse.Domain.Entities;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.Application.Features.Companies;

public sealed record CompanyResponse(Guid Id, string Name, string? TaxNumber, CurrencyCode BaseCurrency, DateTimeOffset CreatedAt)
{
    public static CompanyResponse From(Company company) =>
        new(company.Id, company.Name, company.TaxNumber, company.BaseCurrency, company.CreatedAt);
}
