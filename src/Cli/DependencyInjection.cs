using Videomatic.SharedKernel.UserContext;

namespace Videomatic.Cli;

public static class DependencyInjection
{
    // As long as the HTTP client itself waits by default.
    private static readonly TimeSpan DefaultPatience = TimeSpan.FromSeconds(100);

    /// <summary>
    /// The same commands and queries the app answers, each with a handler here that carries it to
    /// the app. Their rules are checked there, once.
    /// </summary>
    /// <param name="patience">How long the app may say nothing before it counts as unreachable.</param>
    public static IServiceCollection AddCli(
        this IServiceCollection services,
        SignIn signIn,
        string refusedMessage = Messages.SavedTokenRefused,
        TimeSpan? patience = null)
    {
        services.AddCore();
        services.AddMediatR(options => options.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));
        services.AddLogging();
        // The logging says who is asking. Here it is whoever runs the command line, whom the app knows
        // only by the token.
        services.AddStaticUserContext(IUserContext.UnknownName);
        services.AddLoggingBehavior();
        services.AddSingleton(_ => new AppClient(signIn, refusedMessage, patience ?? DefaultPatience));
        return services;
    }
}
