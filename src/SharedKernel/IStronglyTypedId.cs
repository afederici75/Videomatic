namespace Videomatic.SharedKernel;

/// <summary>An ID wrapped in a type of its own, so it cannot be mistaken for another kind of ID.</summary>
public interface IStronglyTypedId<out TValue>
    where TValue : notnull
{
    TValue Value { get; }
}
