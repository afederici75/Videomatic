using Videomatic.Application;
using Videomatic.Infrastructure;
using Videomatic.Infrastructure.Configuration;
using Videomatic.ServiceDefaults;

namespace Videomatic.Worker;

public static class WorkerRegistration
{
    /// <summary>The name that is given as the one who changed what the Worker changes.</summary>
    public const string UserName = "videomatic-worker";

    /// <summary>
    /// What runs in the background, apart from the Api, so that a failure in slow work cannot take it down: the
    /// lanes that publish the saved events to their handlers, and the removal of old ones. It reads the same
    /// config folder and database as the Api.
    /// </summary>
    public static IHostApplicationBuilder AddWorker(this IHostApplicationBuilder builder)
    {
        builder.AddServiceDefaults();
        ((ConfigurationManager)builder.Configuration).AddConfigFolder();
        builder.Services.AddStaticUserContext(UserName);
        builder.Services.AddApplication();
        builder.Services.AddInfrastructure();
        builder.Services.AddEventLane(Lanes.Network);
        builder.Services.AddEventLane(Lanes.Quick);
        builder.Services.AddPublishedEventRemoval();
        return builder;
    }
}
