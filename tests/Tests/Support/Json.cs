using System.Text.Json;
using Videomatic.SharedKernel;

namespace Videomatic.Tests.Support;

/// <summary>How a test reads what the app sends: typed IDs travel as the bare number.</summary>
public static class Json
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new StronglyTypedIdJsonConverterFactory() },
    };
}
