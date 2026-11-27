using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.FxPositions.DeleteFxPosition;

public sealed record DeleteFxPositionCommand(Guid Id) : ICommand<bool>;
