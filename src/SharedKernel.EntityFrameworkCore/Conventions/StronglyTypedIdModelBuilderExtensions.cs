using System.Reflection;

namespace Videomatic.SharedKernel.EntityFrameworkCore.Conventions;

public static class StronglyTypedIdModelBuilderExtensions
{
    /// <summary>Maps every typed ID of the assemblies, so that no entity has to say how.</summary>
    public static ModelConfigurationBuilder RegisterStronglyTypedIds(
        this ModelConfigurationBuilder builder, params IEnumerable<Assembly> assemblies)
    {
        foreach (var idType in assemblies.SelectMany(assembly => assembly.GetTypes()))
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
