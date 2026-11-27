using System.Text.Json;
using System.Text.Json.Serialization;

namespace Videomatic.SharedKernel;

/// <summary>Sends a typed ID as the bare number inside it.</summary>
public sealed class StronglyTypedIdJsonConverter<TId> : JsonConverter<TId>
    where TId : struct, IStronglyTypedId<int>
{
    public override TId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        (TId)Activator.CreateInstance(typeof(TId), reader.GetInt32())!;

    public override void Write(Utf8JsonWriter writer, TId value, JsonSerializerOptions options) =>
        writer.WriteNumberValue(value.Value);
}
