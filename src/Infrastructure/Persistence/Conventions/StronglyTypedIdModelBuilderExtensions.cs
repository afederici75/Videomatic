using System.Reflection;

namespace Videomatic.Infrastructure.Persistence.Conventions;

internal static class StronglyTypedIdModelBuilderExtensions
{
    /// <summary>Maps every typed ID of an assembly, so that no entity has to say how.</summary>
    public static ModelConfigurationBuilder RegisterStronglyTypedIds(
        this ModelConfigurationBuilder builder, Assembly assembly)
    {
        foreach (var idType in assembly.GetTypes())
        {
            var contract = Array.Find(
                idType.GetInterfaces(),
                type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IStronglyTypedId<>));
            if (contract is not null)
            {
                var converter = typeof(StronglyTypedIdValueConverter<,>)
                    .MakeGenericType(idType, contract.GetGenericArguments()[0]);
                builder.Properties(idType).HaveConversion(converter);
            }
        }

        return builder;
    }
}
