using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.Companies.GetMyCompany;

// No id parameter: a user can only ever see the company in their token.
public sealed record GetMyCompanyQuery : IQuery<CompanyResponse>;
