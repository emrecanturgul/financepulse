using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.Counterparties.DeleteCounterparty;

public sealed record DeleteCounterpartyCommand(Guid Id) : ICommand<bool>;
