using System.Data.Common;
using Booking.Application.Bookings;
using Booking.Application.Bookings.CancelBooking;
using Booking.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Booking.IntegrationTests.Persistence;

public sealed class RollbackAndCancellationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailureAfterInsertBeforeCommit_RollsBackAndLeavesContextReusable(bool cancel)
    {
        await using var database = await TestDatabase.CreateAsync();
        var room = await database.AddRoomAsync();
        using var source = new CancellationTokenSource();
        var interceptor = new AfterSave(() =>
        {
            if (cancel)
            {
                source.Cancel();
            }
            else
            {
                throw new InvalidOperationException("Injected failure after actual INSERT");
            }
        });
        await using var writer = database.NewContext(interceptor);
        var repository = new SqliteBookingRepository(writer);
        var booking = TestDatabase.Booking(room.Id);
        if (cancel)
        {
            var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => repository.AddAsync(booking, source.Token));
            Assert.Equal(source.Token, exception.CancellationToken);
        }
        else
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => repository.AddAsync(booking, source.Token));
        }

        await using (var verify = database.NewContext())
        {
            Assert.Empty(await verify.Bookings.ToListAsync());
        }

        Assert.True(interceptor.Fired);
        Assert.Empty(writer.ChangeTracker.Entries());
        Assert.Null(writer.Database.CurrentTransaction);
        Assert.Equal(BookingCreationOutcome.Created, await repository.AddAsync(booking, CancellationToken.None));
        await using var committed = database.NewContext();
        Assert.Equal(booking.Id, (await committed.Bookings.SingleAsync()).Id);
    }

    [Theory]
    [InlineData("room-get")]
    [InlineData("room-list")]
    [InlineData("room-add")]
    [InlineData("booking-get")]
    [InlineData("booking-list")]
    [InlineData("booking-overlap")]
    [InlineData("booking-add")]
    [InlineData("booking-update")]
    public async Task EveryPortOperation_ObservesPreCancelledTokenWithoutWrites(string operation)
    {
        await using var database = await TestDatabase.CreateAsync();
        var room = await database.AddRoomAsync();
        var booking = await database.AddBookingAsync(room.Id);
        booking.Cancel();
        await using var db = database.NewContext();
        var rooms = new SqliteRoomRepository(db);
        var bookings = new SqliteBookingRepository(db);
        using var source = new CancellationTokenSource();
        source.Cancel();

        Task Invoke() => operation switch
        {
            "room-get" => rooms.GetByIdAsync(room.Id, source.Token),
            "room-list" => rooms.GetAllAsync(source.Token),
            "room-add" => rooms.AddAsync(room, source.Token),
            "booking-get" => bookings.GetByIdAsync(booking.Id, source.Token),
            "booking-list" => bookings.GetByRoomAsync(room.Id, null, source.Token),
            "booking-overlap" => bookings.HasOverlappingConfirmedBookingAsync(room.Id, booking.TimeRange, source.Token),
            "booking-add" => bookings.AddAsync(booking, source.Token),
            "booking-update" => bookings.UpdateAsync(booking, source.Token),
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(Invoke);
        Assert.Equal(source.Token, exception.CancellationToken);
        await using var verify = database.NewContext();
        Assert.Equal(1, await verify.Rooms.CountAsync());
        Assert.Equal(0, (await verify.Bookings.SingleAsync()).Status);
    }

    [Fact]
    public async Task FailedCancellation_DoesNotPoisonReadStateAndRetryReallyPersists()
    {
        await using var database = await TestDatabase.CreateAsync();
        var room = await database.AddRoomAsync();
        var booking = await database.AddBookingAsync(room.Id);
        var interceptor = new FailFirstUpdate();
        await using var writer = database.NewContext(interceptor);
        var handler = new CancelBookingHandler(new SqliteBookingRepository(writer));
        var command = new CancelBookingCommand(booking.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.HandleAsync(command));
        await using (var verify = database.NewContext())
        {
            Assert.Equal(0, (await verify.Bookings.SingleAsync()).Status);
        }

        Assert.True((await handler.HandleAsync(command)).IsSuccess);
        await using var committed = database.NewContext();
        Assert.Equal(1, (await committed.Bookings.SingleAsync()).Status);
        Assert.Empty(writer.ChangeTracker.Entries());
    }

    private sealed class FailFirstUpdate : DbCommandInterceptor
    {
        private bool _failed;

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!_failed && command.CommandText.StartsWith("UPDATE", StringComparison.Ordinal))
            {
                _failed = true;
                throw new InvalidOperationException("Injected failure before UPDATE");
            }

            return ValueTask.FromResult(result);
        }
    }

    private sealed class AfterSave(Action action) : SaveChangesInterceptor
    {
        public bool Fired { get; private set; }

        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
            CancellationToken cancellationToken = default)
        {
            if (!Fired)
            {
                Fired = true;
                action();
            }

            return ValueTask.FromResult(result);
        }
    }
}
