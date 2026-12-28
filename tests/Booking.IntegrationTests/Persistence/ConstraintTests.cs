using Booking.Infrastructure.Persistence.Entities;
using Booking.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Booking.IntegrationTests.Persistence;

public sealed class ConstraintTests
{
    [Theory]
    [InlineData("foreign-key")]
    [InlineData("status")]
    [InlineData("duration")]
    [InlineData("end-before-start")]
    [InlineData("timestamp-bounds")]
    [InlineData("empty-id")]
    public async Task BookingConstraints_RejectInvalidRows(string invalid)
    {
        await using var database = await TestDatabase.CreateAsync();
        var room = await database.AddRoomAsync();
        await using var db = database.NewContext();
        var row = new BookingRow
        {
            Id = Guid.NewGuid(),
            RoomId = room.Id,
            StartUtcTicks = TestDatabase.Start.UtcTicks,
            EndUtcTicks = TestDatabase.Start.AddHours(1).UtcTicks,
            Status = 0
        };
        switch (invalid)
        {
            case "foreign-key": row.RoomId = Guid.NewGuid(); break;
            case "status": row.Status = 3; break;
            case "duration": row.EndUtcTicks = row.StartUtcTicks + 1; break;
            case "end-before-start": row.EndUtcTicks = row.StartUtcTicks; break;
            case "timestamp-bounds": row.StartUtcTicks = -1; row.EndUtcTicks = TimeSpan.TicksPerHour; break;
            case "empty-id": row.Id = Guid.Empty; break;
        }

        db.Bookings.Add(row);
        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(19, Assert.IsType<SqliteException>(exception.InnerException).SqliteErrorCode);
        await using var verify = database.NewContext();
        Assert.Empty(await verify.Bookings.ToListAsync());
    }

    [Theory]
    [InlineData("capacity")]
    [InlineData("blank-name")]
    [InlineData("required-name")]
    [InlineData("empty-id")]
    public async Task RoomConstraints_RejectInvalidRows(string invalid)
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var db = database.NewContext();
        var row = new RoomRow { Id = Guid.NewGuid(), Name = "Room", Capacity = 8, IsActive = true };
        switch (invalid)
        {
            case "capacity": row.Capacity = 0; break;
            case "blank-name": row.Name = " "; break;
            case "required-name": row.Name = null!; break;
            case "empty-id": row.Id = Guid.Empty; break;
        }

        db.Rooms.Add(row);
        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(19, Assert.IsType<SqliteException>(exception.InnerException).SqliteErrorCode);
    }

    [Fact]
    public async Task ForeignKey_RestrictsDeletionOfRoomWithBookings()
    {
        await using var database = await TestDatabase.CreateAsync();
        var room = await database.AddRoomAsync();
        await database.AddBookingAsync(room.Id);
        await using var db = database.NewContext();

        var exception = await Assert.ThrowsAsync<SqliteException>(() => db.Rooms.Where(row => row.Id == room.Id).ExecuteDeleteAsync());

        Assert.Equal(19, exception.SqliteErrorCode);
        await using var verify = database.NewContext();
        Assert.Single(await verify.Rooms.ToListAsync());
        Assert.Single(await verify.Bookings.ToListAsync());
    }
    [Fact]
    public async Task DuplicatePrimaryKey_IsTechnicalFailureNotBookingConflictAndRollsBack()
    {
        await using var database = await TestDatabase.CreateAsync();
        var room = await database.AddRoomAsync();
        var booking = await database.AddBookingAsync(room.Id, cancelled: true);
        await using var db = database.NewContext();

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() =>
            new SqliteBookingRepository(db).AddAsync(booking, CancellationToken.None));

        Assert.Equal(19, Assert.IsType<SqliteException>(exception.InnerException).SqliteErrorCode);
        Assert.Null(db.Database.CurrentTransaction);
        Assert.Empty(db.ChangeTracker.Entries());
        await using var verify = database.NewContext();
        Assert.Equal(booking.Id, (await verify.Bookings.SingleAsync()).Id);
    }

}
