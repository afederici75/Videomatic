namespace Videomatic.Cli;

public static class DependencyInjection
{
    /// <summary>
    /// The same commands and queries the app answers, each with a handler here that carries it to
    /// the app. Their rules are checked there, once.
    /// </summary>
    public static IServiceCollection AddCli(
        this IServiceCollection services, SignIn signIn, string refusedMessage = Messages.SavedTokenRefused)
    {
        services.AddCore();
        services.AddMediatR(options => options.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));
        services.AddLogging();
        services.AddLoggingBehavior();
        services.AddSingleton(_ => new AppClient(signIn, refusedMessage));
        return services;
    }
}
