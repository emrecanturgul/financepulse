using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.ExchangeRates.ImportExchangeRates;

public sealed record ImportExchangeRatesCommand(DateOnly From, DateOnly To) : ICommand<ImportExchangeRatesResponse>;

// Fetched = published days returned by the source; Inserted = new rows; AlreadyStored = skipped duplicates.
public sealed record ImportExchangeRatesResponse(int Fetched, int Inserted, int AlreadyStored);
