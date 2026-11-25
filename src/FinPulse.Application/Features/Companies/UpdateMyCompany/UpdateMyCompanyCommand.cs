using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.Companies.UpdateMyCompany;

// No CompanyId in the body: the target is always the caller's own company, so it cannot be redirected.
public sealed record UpdateMyCompanyCommand(string Name, string? TaxNumber) : ICommand<CompanyResponse>;
