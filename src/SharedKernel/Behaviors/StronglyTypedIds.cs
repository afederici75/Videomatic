using System.Collections.Concurrent;
using System.Reflection;

namespace Videomatic.SharedKernel.Behaviors;

/// <summary>
/// Finds the typed IDs a request or its result carries, for logs and spans. Nothing else of a message
/// is read, so no message has to say what may be recorded.
/// </summary>
internal static class StronglyTypedIds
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
                .Select(id => new KeyValuePair<string, object>(id.GetType().Name, Bare(id))),
        ];
    }

    private static PropertyInfo[] Find(Type type) =>
    [
        .. type.GetProperties().Where(property =>
            Contract(Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType).Length > 0),
    ];

    // The typed ID interface the type implements, if it implements one.
    private static Type[] Contract(Type type) =>
    [
        .. type.GetInterfaces().Where(contract =>
            contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IStronglyTypedId<>)),
    ];

    private static object Bare(object id) =>
        Contract(id.GetType())[0].GetProperty(nameof(IStronglyTypedId<int>.Value))!.GetValue(id)!;
}
