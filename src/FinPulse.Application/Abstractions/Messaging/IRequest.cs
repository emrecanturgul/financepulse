namespace FinPulse.Application.Abstractions.Messaging;

// Marker: ties a request to its response type so Send<TResponse> can infer it.
public interface IRequest<TResponse>;

// Changes state (register, add transaction). Separate from queries so intent is visible in the type name.
public interface ICommand<TResponse> : IRequest<TResponse>;

// Reads only (forecast, report); must not change state.
public interface IQuery<TResponse> : IRequest<TResponse>;
