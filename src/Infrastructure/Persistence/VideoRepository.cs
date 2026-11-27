using Microsoft.EntityFrameworkCore;
using Npgsql;
using Videomatic.Application.Videos;
using Videomatic.Domain.Videos;

namespace Videomatic.Infrastructure.Persistence;

internal sealed class VideoRepository(VideomaticDbContext database) : IVideoRepository
{
    private readonly VideomaticDbContext _database = database;

    public Task<Video?> Find(ProviderVideoId providerVideoId, CancellationToken cancellationToken) =>
        _database.Videos.SingleOrDefaultAsync(
            video => video.ProviderVideoId.Provider == providerVideoId.Provider
                && video.ProviderVideoId.Value == providerVideoId.Value,
            cancellationToken);

    public async Task<bool> TryAdd(Video video, CancellationToken cancellationToken)
    {
        _database.Videos.Add(video);
        try
        {
            await _database.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            _database.Entry(video).State = EntityState.Detached;
            return false;
        }
    }

    public async Task<IReadOnlyList<Video>> List(CancellationToken cancellationToken) =>
        await _database.Videos.AsNoTracking().OrderBy(video => video.Id).ToListAsync(cancellationToken);
}
