using kisatsingen.Data;
using kisatsingen.Data.Entities;
using kisatsingen.Data.Repositories;
using kisatsingen.Services.Chat;
using kisatsingen.Services.Usage;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace kisatsingen.Tests.Data.Repositories;

[Collection(PostgresCollection.Name)]
public sealed class UsageQuotaStatisticsRepositoryTests(PostgresFixture fixture) : IAsyncLifetime
{
    private static readonly Guid UserId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherUserId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly UsageStatisticsFilter December = new(
        new DateTimeOffset(2026, 11, 30, 23, 0, 0, TimeSpan.Zero),
        new DateTimeOffset(2026, 12, 31, 23, 0, 0, TimeSpan.Zero));

    private IDbContextFactory<AppDbContext> Factory => fixture.Factory;

    private UsageQuotaStatisticsRepository Repo => new(Factory);

    public Task InitializeAsync() => fixture.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task SeedRowAsync(Guid userId, DateTimeOffset timestamp, long? quotaUnits)
    {
        await using var db = await Factory.CreateDbContextAsync();
        db.UsageRecords.Add(new UsageRecord
        {
            Id = Guid.NewGuid(),
            Kind = UsageKind.ChatTurn,
            UserId = userId,
            Timestamp = timestamp,
            Provider = "openai",
            ModelId = "gpt-5-mini",
            Status = TurnStatus.Completed,
            QuotaUnits = quotaUnits
        });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Sums_each_user_s_rows_inside_the_month()
    {
        await SeedRowAsync(UserId, December.Start, quotaUnits: 100);
        await SeedRowAsync(UserId, December.End.AddMicroseconds(-1), quotaUnits: 20);
        await SeedRowAsync(UserId, December.Start.AddMicroseconds(-1), quotaUnits: 4_000);
        await SeedRowAsync(UserId, December.End, quotaUnits: 4_000);
        await SeedRowAsync(OtherUserId, December.Start.AddDays(3), quotaUnits: 7);

        var quotaUnitsPerUser = await Repo.ListQuotaUnitsPerUserAsync(December, CancellationToken.None);

        Assert.Equal([7, 120], quotaUnitsPerUser.Order());
    }

    [Fact]
    public async Task Counts_a_user_whose_rows_have_no_quota_units_as_spending_nothing()
    {
        await SeedRowAsync(UserId, December.Start.AddDays(1), quotaUnits: null);

        var quotaUnitsPerUser = await Repo.ListQuotaUnitsPerUserAsync(December, CancellationToken.None);

        Assert.Equal([0], quotaUnitsPerUser);
    }
}
