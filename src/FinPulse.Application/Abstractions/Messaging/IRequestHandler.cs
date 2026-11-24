namespace FinPulse.Application.Abstractions.Messaging;

// Exactly one handler per request type; the dispatcher fails loudly if none is registered.
public interface IRequestHandler<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    Task<TResponse> Handle(TRequest request, CancellationToken cancellationToken);
}
