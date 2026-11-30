using System.Collections.Concurrent;
using System.Reflection;

namespace Videomatic.SharedKernel.Behaviors;

/// <summary>
/// Finds the IDs a request, its result or an event carries, for logs and spans: the typed IDs, and those
/// another system gave. Nothing else of a message is read, so no message has to say what may be recorded.
/// </summary>
internal static class MessageIds
{
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> IdProperties = new();

    public static IReadOnlyList<KeyValuePair<string, object>> Of(object? message)
    {
        // A result carries its IDs in its value, which only a success has.
        var carrier = message is Ardalis.Result.IResult result
            ? result.IsSuccessful() ? result.GetValue() : null
            : message;
        if (carrier is null)
        {
            return [];
        }

        return
        [
            .. IdProperties.GetOrAdd(carrier.GetType(), Find)
                .Select(property => property.GetValue(carrier))
                .OfType<object>()
                .Select(Named),
        ];
    }

    /// <summary>The IDs as the end of a log message, such as " (VideoId 7)", or nothing if there are none.</summary>
    public static string Described(this IReadOnlyList<KeyValuePair<string, object>> ids) => ids.Count == 0
        ? string.Empty
        : $" ({string.Join(", ", ids.Select(id => FormattableString.Invariant($"{id.Key} {id.Value}")))})";

    private static PropertyInfo[] Find(Type type) =>
    [
        .. type.GetProperties().Where(property =>
        {
            var held = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            return held.IsAssignableTo(typeof(IExternalId)) || Contract(held).Length > 0;
        }),
    ];

    // The typed ID interface the type implements, if it implements one.
    private static Type[] Contract(Type type) =>
    [
        .. type.GetInterfaces().Where(contract =>
            contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IStronglyTypedId<>)),
    ];

    private static KeyValuePair<string, object> Named(object id) => id is IExternalId external
        ? new(external.Issuer, external.Value)
        : new(id.GetType().Name, Contract(id.GetType())[0].GetProperty(nameof(IStronglyTypedId<int>.Value))!.GetValue(id)!);
}
