using System.Collections.Concurrent;
using FinPulse.Application.Abstractions.Messaging;
using Microsoft.Extensions.DependencyInjection;

namespace FinPulse.Application.Messaging;

// Scoped, so handlers and behaviors share the request's DbContext.
internal sealed class Dispatcher(IServiceProvider services) : IDispatcher
{
    // Reflection runs once per request type; later calls reuse the cached invoker.
    private static readonly ConcurrentDictionary<Type, object> Invokers = new();

    public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // The compile-time type is only IRequest<TResponse>; the handler is keyed by the concrete type.
        var invoker = (RequestInvoker<TResponse>)Invokers.GetOrAdd(
            request.GetType(),
            requestType => Activator.CreateInstance(
                typeof(RequestInvoker<,>).MakeGenericType(requestType, typeof(TResponse)))!);

        return invoker.Invoke(request, services, cancellationToken);
    }

    private abstract class RequestInvoker<TResponse>
    {
        public abstract Task<TResponse> Invoke(IRequest<TResponse> request, IServiceProvider services, CancellationToken cancellationToken);
    }

    private sealed class RequestInvoker<TRequest, TResponse> : RequestInvoker<TResponse>
        where TRequest : IRequest<TResponse>
    {
        public override Task<TResponse> Invoke(IRequest<TResponse> request, IServiceProvider services, CancellationToken cancellationToken)
        {
            var typedRequest = (TRequest)request;

            var handler = services.GetService<IRequestHandler<TRequest, TResponse>>()
                ?? throw new InvalidOperationException(
                    $"No handler registered for {typeof(TRequest).Name}. Add a class implementing IRequestHandler<{typeof(TRequest).Name}, {typeof(TResponse).Name}>.");

            Func<Task<TResponse>> next = () => handler.Handle(typedRequest, cancellationToken);

            // Wrap from the inside out so the first registered behavior runs first.
            foreach (var behavior in services.GetServices<IPipelineBehavior<TRequest, TResponse>>().Reverse())
            {
                var inner = next;
                next = () => behavior.Handle(typedRequest, inner, cancellationToken);
            }

            return next();
        }
    }
}
