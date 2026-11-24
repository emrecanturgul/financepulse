namespace FinPulse.Application.Abstractions.Messaging;

// A step every request passes through before its handler (validation in task 27, logging in task 29).
// Calling next() continues the chain; not calling it stops the request.
public interface IPipelineBehavior<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    Task<TResponse> Handle(TRequest request, Func<Task<TResponse>> next, CancellationToken cancellationToken);
}
