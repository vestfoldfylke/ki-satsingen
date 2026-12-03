using kisatsingen.Data;
using kisatsingen.Data.Entities;
using kisatsingen.Data.Repositories;
using kisatsingen.Services;
using kisatsingen.Services.Chat;
using kisatsingen.Tests.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace kisatsingen.Tests.Data.Repositories;

[Collection(PostgresCollection.Name)]
public sealed class UserUsageRepositoryTests(PostgresFixture fixture) : IAsyncLifetime
{
    private static readonly Guid UserId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherUserId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly UserInfoCache _userInfoCache = new(new FakeGraphService());

    private IDbContextFactory<AppDbContext> Factory => fixture.Factory;

    private UserUsageRepository Repo => new(Factory, _userInfoCache, NullLogger<UserUsageRepository>.Instance);

    public Task InitializeAsync() => fixture.ResetAsync();

    public Task DisposeAsync()
    {
        _userInfoCache.Dispose();
        return Task.CompletedTask;
    }

    // Seeds a row at an exact timestamp, which the repository's
    // InsertUsageRecordAsync (always now) can't.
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
    public async Task Quota_units_since_sum_the_user_s_rows_from_the_cutoff_on()
    {
        var since = new DateTimeOffset(2026, 11, 30, 23, 0, 0, TimeSpan.Zero);
        await SeedRowAsync(UserId, since, quotaUnits: 100);
        await SeedRowAsync(UserId, since.AddDays(3), quotaUnits: 20);
        await SeedRowAsync(UserId, since.AddMicroseconds(-1), quotaUnits: 4_000);
        await SeedRowAsync(OtherUserId, since.AddDays(3), quotaUnits: 50_000);

        var quotaUnits = await Repo.GetQuotaUnitsSinceAsync(UserId, since);

        Assert.Equal(120, quotaUnits);
    }

    [Fact]
    public async Task Quota_units_since_count_rows_without_quota_units_as_nothing()
    {
        var since = new DateTimeOffset(2026, 11, 30, 23, 0, 0, TimeSpan.Zero);
        await SeedRowAsync(UserId, since.AddDays(1), quotaUnits: null);

        var quotaUnits = await Repo.GetQuotaUnitsSinceAsync(UserId, since);

        Assert.Equal(0, quotaUnits);
    }
}
