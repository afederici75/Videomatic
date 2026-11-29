using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Videomatic.SharedKernel.EntityFrameworkCore.Conventions;

/// <summary>Keeps a typed ID in the database as the bare value inside it.</summary>
internal sealed class StronglyTypedIdValueConverter<TId, TValue>()
    : ValueConverter<TId, TValue>(id => id.Value, Wrap())
    where TId : struct, IStronglyTypedId<TValue>
    where TValue : notnull
{
    private static Expression<Func<TValue, TId>> Wrap()
    {
        var value = Expression.Parameter(typeof(TValue));
        var constructor = typeof(TId).GetConstructor([typeof(TValue)])
            ?? throw new InvalidOperationException($"{typeof(TId).Name} has no constructor taking its value.");
        return Expression.Lambda<Func<TValue, TId>>(Expression.New(constructor, value), value);
    }
}
