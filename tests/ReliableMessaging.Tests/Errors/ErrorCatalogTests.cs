using Microsoft.EntityFrameworkCore;
using ReliableMessaging.Api.Errors;

namespace ReliableMessaging.Tests.Errors;

public sealed class ErrorCatalogTests
{
    [Fact]
    public async Task ReserveReplay_returns_same_identifier_after_first_reservation()
    {
        await using var db = CreateContext();
        var messageId = Guid.NewGuid();
        var firstReplayId = Guid.NewGuid();
        var secondReplayId = Guid.NewGuid();
        db.ErrorRecords.Add(ErrorRecord.Create(
            messageId,
            Guid.NewGuid(),
            "{\"content\":\"hello\"}",
            "TransientProviderException",
            "failed",
            7,
            DateTimeOffset.UtcNow));
        await db.SaveChangesAsync();
        var catalog = new ErrorCatalog(db);

        var first = await catalog.ReserveReplayAsync(messageId, firstReplayId, default);
        var second = await catalog.ReserveReplayAsync(messageId, secondReplayId, default);

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(firstReplayId, first.ReplayMessageId);
        Assert.False(first.AlreadyReplayed);
        Assert.Equal(firstReplayId, second.ReplayMessageId);
        Assert.True(second.AlreadyReplayed);
    }

    [Fact]
    public async Task GetPage_orders_newest_first_and_reports_total()
    {
        await using var db = CreateContext();
        var older = ErrorRecord.Create(Guid.NewGuid(), Guid.NewGuid(), "{}", "Old", "old", 1, DateTimeOffset.UtcNow.AddMinutes(-1));
        var newer = ErrorRecord.Create(Guid.NewGuid(), Guid.NewGuid(), "{}", "New", "new", 1, DateTimeOffset.UtcNow);
        db.ErrorRecords.AddRange(older, newer);
        await db.SaveChangesAsync();

        var result = await new ErrorCatalog(db).GetPageAsync(1, 1, default);

        Assert.Equal(2, result.TotalCount);
        Assert.Single(result.Items);
        Assert.Equal(newer.OriginalMessageId, result.Items[0].OriginalMessageId);
    }

    private static ErrorCatalogDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ErrorCatalogDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ErrorCatalogDbContext(options);
    }
}
