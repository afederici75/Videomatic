using System.Text.Json;
using System.Text.Json.Serialization;

namespace Videomatic.SharedKernel;

/// <summary>Sends every typed ID as the bare number inside it, so that no new one has to be listed.</summary>
public sealed class StronglyTypedIdJsonConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) =>
        typeToConvert.IsValueType && typeToConvert.IsAssignableTo(typeof(IStronglyTypedId<int>));

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(typeof(StronglyTypedIdJsonConverter<>).MakeGenericType(typeToConvert))!;
}
