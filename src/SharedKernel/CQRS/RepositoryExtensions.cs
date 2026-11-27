namespace Videomatic.SharedKernel.CQRS;

public static class RepositoryExtensions
{
    /// <summary>The one match, or a result saying there is none, so that no caller handles a null.</summary>
    public static async Task<Result<T>> FindAsync<T>(
        this IReadRepositoryBase<T> repository,
        ISingleResultSpecification<T> specification,
        CancellationToken cancellationToken)
        where T : class =>
        await repository.SingleOrDefaultAsync(specification, cancellationToken) is { } found
            ? Result.Success(found)
            : Result.NotFound();
}
