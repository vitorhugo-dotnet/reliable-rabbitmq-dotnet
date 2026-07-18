using Microsoft.EntityFrameworkCore;

namespace ReliableMessaging.Api.Errors;

public sealed class ErrorCatalog(ErrorCatalogDbContext dbContext) : IErrorCatalog
{
    public async Task AddAsync(ErrorRecord error, CancellationToken cancellationToken)
    {
        if (await dbContext.ErrorRecords.AnyAsync(
                x => x.OriginalMessageId == error.OriginalMessageId,
                cancellationToken))
        {
            return;
        }

        dbContext.ErrorRecords.Add(error);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<PagedResult<ErrorRecord>> GetPageAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = dbContext.ErrorRecords.AsNoTracking();
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(x => x.FailedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<ErrorRecord>(items, page, pageSize, totalCount);
    }

    public Task<ErrorRecord?> FindAsync(
        Guid originalMessageId,
        CancellationToken cancellationToken) =>
        dbContext.ErrorRecords
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.OriginalMessageId == originalMessageId, cancellationToken);

    public async Task<ReplayReservation?> ReserveReplayAsync(
        Guid originalMessageId,
        Guid replayMessageId,
        CancellationToken cancellationToken)
    {
        var error = await dbContext.ErrorRecords.SingleOrDefaultAsync(
            x => x.OriginalMessageId == originalMessageId,
            cancellationToken);
        if (error is null)
        {
            return null;
        }

        if (!error.TryReserveReplay(replayMessageId, DateTimeOffset.UtcNow))
        {
            return ToReservation(error, true);
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return ToReservation(error, false);
        }
        catch (DbUpdateConcurrencyException)
        {
            dbContext.Entry(error).State = EntityState.Detached;
            var stored = await dbContext.ErrorRecords.AsNoTracking().SingleAsync(
                x => x.OriginalMessageId == originalMessageId,
                cancellationToken);
            return ToReservation(stored, true);
        }
    }

    private static ReplayReservation ToReservation(ErrorRecord error, bool alreadyReplayed) =>
        new(
            error.OriginalMessageId,
            error.ReplayMessageId!.Value,
            alreadyReplayed,
            error.Payload,
            error.CorrelationId);
}
