using Npgsql;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(PostgresContainer))]

namespace Videomatic.Tests.Support;

/// <summary>
/// One throwaway PostgreSQL for the whole test run, because starting a container costs seconds.
/// Tests stay apart by each using a database of its own.
/// </summary>
public sealed class PostgresContainer : IAsyncLifetime
{
    private const string Image = "postgres:18.6";
    private const string DockerHostVariable = "DOCKER_HOST";
    private const string RuntimeFolderVariable = "XDG_RUNTIME_DIR";
    private const string PodmanSocket = "podman/podman.sock";

    private PostgreSqlContainer? _container;

    public string NewDatabaseConnectionString() =>
        new NpgsqlConnectionStringBuilder(_container!.GetConnectionString())
        {
            Database = $"videomatic_{Guid.NewGuid():N}",
        }.ConnectionString;

    public async ValueTask InitializeAsync()
    {
        // Each test has a database of its own, whose idle connections stay open for a while, so the server's usual
        // 100 run out.
        var builder = new PostgreSqlBuilder(Image).WithCommand("-c", "max_connections=500");
        if (UserPodmanSocket() is { } socket)
        {
            builder = builder.WithDockerEndpoint(socket);
        }

        _container = builder.Build();
        await _container.StartAsync(TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    /// <summary>The user's own Podman socket, unless <c>DOCKER_HOST</c> already says where to go.</summary>
    private static Uri? UserPodmanSocket()
    {
        if (Environment.GetEnvironmentVariable(DockerHostVariable) is not null
            || Environment.GetEnvironmentVariable(RuntimeFolderVariable) is not { } runtimeFolder)
        {
            return null;
        }

        var path = Path.Combine(runtimeFolder, PodmanSocket);
        return File.Exists(path) ? new Uri($"unix://{path}") : null;
    }
}
