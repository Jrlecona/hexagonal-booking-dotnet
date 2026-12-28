using System.Data.Common;
using Booking.Application.Bookings;
using Booking.Domain.ValueObjects;
using Booking.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Booking.IntegrationTests.Persistence;

public sealed class QueryTests
{
    [Theory]
    [InlineData(-60, 0, false)]
    [InlineData(60, 120, false)]
    [InlineData(0, 60, true)]
    [InlineData(-30, 30, true)]
    [InlineData(30, 90, true)]
    [InlineData(15, 45, true)]
    [InlineData(-30, 90, true)]
    public async Task OverlapAndHistoryFilters_ExecuteOnServerWithHalfOpenSemantics(int start, int end, bool overlaps)
    {
        await using var database = await TestDatabase.CreateAsync();
        var room = await database.AddRoomAsync();
        var booking = await database.AddBookingAsync(room.Id);
        var otherRoom = await database.AddRoomAsync();
        await database.AddBookingAsync(otherRoom.Id);
        var cancelled = await database.AddBookingAsync(room.Id, cancelled: true);
        var capture = new CaptureCommands();
        await using var db = database.NewContext(capture);
        var repository = new SqliteBookingRepository(db);
        var range = TimeRange.Create(TestDatabase.Start.AddMinutes(start).ToOffset(TimeSpan.FromHours(8)),
            TestDatabase.Start.AddMinutes(end).ToOffset(TimeSpan.FromHours(-3)));

        Assert.Equal(overlaps, await repository.HasOverlappingConfirmedBookingAsync(room.Id, range, CancellationToken.None));
        var history = await repository.GetByRoomAsync(room.Id, range, CancellationToken.None);
        Assert.Equal(overlaps ? 2 : 0, history.Count);
        if (overlaps)
        {
            Assert.Contains(history, item => item.Id == booking.Id);
            Assert.Contains(history, item => item.Id == cancelled.Id);
        }

        Assert.Equal(2, capture.Commands.Count);
        Assert.Contains("EXISTS", capture.Commands[0]);
        Assert.Contains("Status", capture.Commands[0]);
        Assert.All(capture.Commands, sql =>
        {
            Assert.Contains("WHERE", sql);
            Assert.Contains("RoomId", sql);
            Assert.Contains("StartUtcTicks", sql);
            Assert.Contains("EndUtcTicks", sql);
            Assert.Contains(" < ", sql);
        });
        Assert.Contains("ORDER BY", capture.Commands[1]);
        Assert.Equal(2, (await repository.GetByRoomAsync(room.Id, null, CancellationToken.None)).Count);
        Assert.Empty(await repository.GetByRoomAsync(Guid.NewGuid(), null, CancellationToken.None));
    }

    [Fact]
    public async Task AtomicInsert_AllowsAdjacentAndCancelledIntervalsButRejectsConfirmedConflict()
    {
        await using var database = await TestDatabase.CreateAsync();
        var room = await database.AddRoomAsync();
        await database.AddBookingAsync(room.Id);
        await database.AddBookingAsync(room.Id, 60, 120);
        await database.AddBookingAsync(room.Id, cancelled: true);
        await using var db = database.NewContext();
        Assert.Equal(BookingCreationOutcome.Conflict,
            await new SqliteBookingRepository(db).AddAsync(TestDatabase.Booking(room.Id, 30, 90), CancellationToken.None));
    }

    [Fact]
    public async Task AtomicInsert_RechecksRoomExistenceAndActiveStatus()
    {
        await using var database = await TestDatabase.CreateAsync();
        var inactive = await database.AddRoomAsync(false);
        await using var db = database.NewContext();
        var repository = new SqliteBookingRepository(db);
        Assert.Equal(BookingCreationOutcome.RoomNotFound,
            await repository.AddAsync(TestDatabase.Booking(Guid.NewGuid()), CancellationToken.None));
        Assert.Equal(BookingCreationOutcome.RoomInactive,
            await repository.AddAsync(TestDatabase.Booking(inactive.Id), CancellationToken.None));
    }

    private sealed class CaptureCommands : DbCommandInterceptor
    {
        public List<string> Commands { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
    }
}
