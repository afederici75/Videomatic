using System.Reflection;
using Ardalis.Result.FluentValidation;
using FluentValidation;

namespace Videomatic.SharedKernel.Behaviors.Validation;

/// <summary>
/// Runs a request's validators ahead of its handler. A refusal is returned as a result, so a request's
/// response must be a <see cref="Result"/>.
/// </summary>
public sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    // The way to make a refusal of this response type; empty if it cannot carry one, which no request may have.
    private static readonly MethodInfo[] Refusals = FindRefusals(typeof(TResponse));

    private readonly IEnumerable<IValidator<TRequest>> _validators = validators ?? throw new ArgumentNullException(nameof(validators));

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

        return Refusals is [var refusal]
            ? (TResponse)refusal.Invoke(null, [errors])!
            : throw new InvalidOperationException(
                $"{typeof(TRequest).Name} was refused, and its response, {typeof(TResponse).Name}, cannot say so.");
    }

    private static MethodInfo[] FindRefusals(Type response) =>
        response == typeof(Result) || (response.IsGenericType && response.GetGenericTypeDefinition() == typeof(Result<>))
            ? [.. response
                .GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Where(method => method.Name == nameof(Result.Invalid)
                    && method.GetParameters() is [var only]
                    && only.ParameterType == typeof(IEnumerable<ValidationError>))]
            : [];
}
