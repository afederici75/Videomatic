using System.Text.Json.Serialization;

namespace Videomatic.Domain.Jobs.ValueObjects;

/// <summary>The database's number for a Job.</summary>
[JsonConverter(typeof(StronglyTypedIdJsonConverter<JobId>))]
public readonly record struct JobId(int Value) : IStronglyTypedId<int>;
