namespace FinPulse.Application.Abstractions.Messaging;

// Endpoints depend only on this; they never know which handler or behaviors run.
public interface IDispatcher
{
    Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default);
}
