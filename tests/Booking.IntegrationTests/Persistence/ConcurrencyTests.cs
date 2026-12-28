using System.Diagnostics;
using Booking.Application.Bookings;
using Booking.Application.Bookings.CreateBooking;
using Booking.Application.Common;
using Booking.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Booking.IntegrationTests.Persistence;

public sealed class ConcurrencyTests
{
    [Theory]
    [InlineData(0, 60)]
    [InlineData(30, 90)]
    [InlineData(15, 45)]
    public async Task IndependentConnections_CannotCommitOverlappingConfirmedBookings(int start, int end)
    {
        await using var database = await TestDatabase.CreateAsync();
        var room = await database.AddRoomAsync();
        var results = await Race(database, room.Id, start, end);

        Assert.Single(results, result => result == BookingCreationOutcome.Created);
        Assert.Single(results, result => result == BookingCreationOutcome.Conflict);
        await using var verify = database.NewContext();
        Assert.Equal(1, await verify.Bookings.CountAsync());
        Assert.Equal(0, (await verify.Bookings.SingleAsync()).Status);
    }

    [Theory]
    [InlineData(60, 120)]
    [InlineData(120, 180)]
    public async Task IndependentConnections_CommitBothNonOverlappingBookings(int start, int end)
    {
        await using var database = await TestDatabase.CreateAsync();
        var room = await database.AddRoomAsync();
        var results = await Race(database, room.Id, start, end);

        Assert.All(results, result => Assert.Equal(BookingCreationOutcome.Created, result));
        await using var verify = database.NewContext();
        var rows = await verify.Bookings.OrderBy(booking => booking.StartUtcTicks).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.True(rows[0].EndUtcTicks <= rows[1].StartUtcTicks);
    }

    [Fact]
    public async Task HeldWriter_ReturnsBoundedContentionNotConflictAndPersistsNothing()
    {
        await using var database = await TestDatabase.CreateAsync();
        var room = await database.AddRoomAsync();
        await using var blocker = new SqliteConnection(database.ConnectionString);
        await blocker.OpenAsync();
        await using var transaction = blocker.BeginTransaction(deferred: false);
        await using var contender = database.NewContext();
        var stopwatch = Stopwatch.StartNew();

        var outcome = await new SqliteBookingRepository(contender).AddAsync(TestDatabase.Booking(room.Id), CancellationToken.None);

        Assert.Equal(BookingCreationOutcome.Contended, outcome);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(10));
        await transaction.RollbackAsync();
        await using var verify = database.NewContext();
        Assert.Empty(await verify.Bookings.ToListAsync());
        Assert.Empty(contender.ChangeTracker.Entries());
    }

    [Fact]
    public async Task CancellationWhileWaitingForWriter_PropagatesTokenAfterBoundedProviderWait()
    {
        await using var database = await TestDatabase.CreateAsync();
        var room = await database.AddRoomAsync();
        await using var blocker = new SqliteConnection(database.ConnectionString);
        await blocker.OpenAsync();
        await using var transaction = blocker.BeginTransaction(deferred: false);
        await using var contender = database.NewContext();
        using var source = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new SqliteBookingRepository(contender).AddAsync(TestDatabase.Booking(room.Id), source.Token));

        Assert.Equal(source.Token, exception.CancellationToken);
        await transaction.RollbackAsync();
        await using var verify = database.NewContext();
        Assert.Equal(0, await verify.Bookings.CountAsync());
    }

    [Fact]
    public async Task CreateBooking_ReportsStorageContentionSeparatelyFromBusinessOverlap()
    {
        await using var database = await TestDatabase.CreateAsync();
        var room = await database.AddRoomAsync();
        await using var blocker = new SqliteConnection(database.ConnectionString);
        await blocker.OpenAsync();
        await using var transaction = blocker.BeginTransaction(deferred: false);
        await using var contender = database.NewContext();
        var handler = new CreateBookingHandler(new SqliteRoomRepository(contender), new SqliteBookingRepository(contender), new FixedClock());

        var result = await handler.HandleAsync(new CreateBookingCommand(room.Id, TestDatabase.Start, TestDatabase.Start.AddHours(1)));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.StorageContention, result.Error?.Code);
        await transaction.RollbackAsync();
        await using var verify = database.NewContext();
        Assert.Equal(0, await verify.Bookings.CountAsync());
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => TestDatabase.Start;
    }

    private static async Task<BookingCreationOutcome[]> Race(TestDatabase database, Guid roomId, int start, int end)
    {
        await using var first = database.NewContext();
        await using var second = database.NewContext();
        await first.Database.OpenConnectionAsync();
        await second.Database.OpenConnectionAsync();
        Assert.NotSame(first.Database.GetDbConnection(), second.Database.GetDbConnection());
        using var barrier = new Barrier(2);

        Task<BookingCreationOutcome> Attempt(Booking.Infrastructure.Persistence.BookingDbContext db, int from, int to) =>
            Task.Factory.StartNew(async () =>
            {
                if (!barrier.SignalAndWait(TimeSpan.FromSeconds(10)))
                {
                    throw new TimeoutException("Both independent writers must reach the start barrier.");
                }

                return await new SqliteBookingRepository(db).AddAsync(TestDatabase.Booking(roomId, from, to), CancellationToken.None);
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default).Unwrap();

        return await Task.WhenAll(Attempt(first, 0, 60), Attempt(second, start, end)).WaitAsync(TimeSpan.FromSeconds(15));
    }
}
