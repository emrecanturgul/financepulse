using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Domain.Enums;

namespace FinPulse.Application.Features.Counterparties.GetCounterparties;

// Parameter name is the query string name (?kind=Customer|Supplier).
public sealed record GetCounterpartiesQuery(CounterpartyKind? Kind) : IQuery<IReadOnlyList<CounterpartyResponse>>;
