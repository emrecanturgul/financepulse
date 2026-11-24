using FinPulse.Application.Abstractions.Messaging;
using FluentValidation;

namespace FinPulse.Application.Behaviors;

// Runs every validator for the request before the handler; invalid requests never reach business logic.
internal sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> Handle(TRequest request, Func<Task<TResponse>> next, CancellationToken cancellationToken)
    {
        var context = new ValidationContext<TRequest>(request);
        var failures = new List<FluentValidation.Results.ValidationFailure>();

        // Sequential on purpose: async validators may share the request's DbContext, which is not thread-safe.
        foreach (var validator in validators)
        {
            var result = await validator.ValidateAsync(context, cancellationToken);
            failures.AddRange(result.Errors);
        }

        // All errors are reported at once so the form can show every problem in a single round trip.
        if (failures.Count > 0)
            throw new ValidationException(failures);

        return await next();
    }
}
