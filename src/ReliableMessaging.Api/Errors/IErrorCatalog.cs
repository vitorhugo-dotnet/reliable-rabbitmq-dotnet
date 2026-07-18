namespace ReliableMessaging.Api.Errors;

public interface IErrorCatalog
{
    Task AddAsync(ErrorRecord error, CancellationToken cancellationToken);

    Task<PagedResult<ErrorRecord>> GetPageAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<ErrorRecord?> FindAsync(Guid originalMessageId, CancellationToken cancellationToken);

    Task<ReplayReservation?> ReserveReplayAsync(
        Guid originalMessageId,
        Guid replayMessageId,
        CancellationToken cancellationToken);
}
