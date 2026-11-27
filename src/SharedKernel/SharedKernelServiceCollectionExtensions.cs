using Microsoft.Extensions.DependencyInjection;
using Videomatic.SharedKernel.Messaging;
using Videomatic.SharedKernel.Telemetry;

namespace Videomatic.SharedKernel;

public static class SharedKernelServiceCollectionExtensions
{
    public static IServiceCollection AddSharedKernel(this IServiceCollection services) => services
        .AddSingleton(TimeProvider.System)
        .AddSingleton<OperationRecorder>()
        .AddScoped<ISender, MediatorSender>();
}
