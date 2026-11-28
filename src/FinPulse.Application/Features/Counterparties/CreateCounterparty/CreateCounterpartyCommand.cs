using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Domain.Enums;

namespace FinPulse.Application.Features.Counterparties.CreateCounterparty;

public sealed record CreateCounterpartyCommand(string Name, CounterpartyKind Kind, string? TaxNumber) : ICommand<CounterpartyResponse>;
