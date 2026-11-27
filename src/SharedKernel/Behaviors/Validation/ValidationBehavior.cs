using System.Collections.Concurrent;
using System.Reflection;
using Ardalis.Result.FluentValidation;
using FluentValidation;

namespace Videomatic.SharedKernel.Behaviors.Validation;

/// <summary>
/// Runs a request's validators ahead of its handler. A refusal is returned as a result; a request
/// whose response cannot carry one throws instead.
/// </summary>
public sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    // Looked up once per response type; null means the type cannot carry a refusal.
    private static readonly ConcurrentDictionary<Type, MethodInfo?> Refusals = new();

    private readonly IEnumerable<IValidator<TRequest>> _validators = validators;

    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var context = new ValidationContext<TRequest>(request);
        var outcomes = await Task.WhenAll(
            _validators.Select(validator => validator.ValidateAsync(context, cancellationToken)));
        var errors = outcomes.SelectMany(outcome => outcome.AsErrors()).ToList();
        if (errors.Count == 0)
        {
            return await next(cancellationToken);
        }

        return Refusals.GetOrAdd(typeof(TResponse), FindRefusal) is { } refusal
            ? (TResponse)refusal.Invoke(null, [errors])!
            : throw new ValidationException(outcomes.SelectMany(outcome => outcome.Errors));
    }

    private static MethodInfo? FindRefusal(Type response) =>
        response == typeof(Result) || (response.IsGenericType && response.GetGenericTypeDefinition() == typeof(Result<>))
            ? response.GetMethod(
                nameof(Result.Invalid),
                BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly,
                [typeof(IEnumerable<ValidationError>)])
            : null;
}
