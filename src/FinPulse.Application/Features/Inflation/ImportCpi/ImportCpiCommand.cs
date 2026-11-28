using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.Inflation.ImportCpi;

// Only the month of each date matters: From = 2024-03-17 imports from March 2024.
public sealed record ImportCpiCommand(DateOnly From, DateOnly To) : ICommand<ImportCpiResponse>;

// Fetched = published months returned by the source; Updated = stored months whose value was revised.
public sealed record ImportCpiResponse(int Fetched, int Inserted, int Updated, int Unchanged);
