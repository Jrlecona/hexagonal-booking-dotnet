using Booking.Domain.Rooms;
using Booking.Infrastructure.Persistence.Entities;
using Booking.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Booking.IntegrationTests.Persistence;

public sealed class WriteBoundaryTests
{
    [Theory]
    [InlineData("room-add", false)]
    [InlineData("booking-add", false)]
    [InlineData("booking-update", false)]
    [InlineData("room-add", true)]
    [InlineData("booking-add", true)]
    [InlineData("booking-update", true)]
    public async Task Writes_RejectCallerTransactionOrPendingChangesWithoutFlushingThem(string operation, bool pending)
    {
        await using var database = await TestDatabase.CreateAsync();
        var room = await database.AddRoomAsync();
        var booking = await database.AddBookingAsync(room.Id);
        booking.Cancel();
        await using var db = database.NewContext();
        await using var transaction = pending ? null : await db.Database.BeginTransactionAsync();
        if (pending)
        {
            db.Rooms.Add(new RoomRow { Id = Guid.NewGuid(), Name = "Unrelated pending room", Capacity = 1, IsActive = true });
        }

        Task Invoke() => operation switch
        {
            "room-add" => new SqliteRoomRepository(db).AddAsync(Room.Create("New room", 2), CancellationToken.None),
            "booking-add" => new SqliteBookingRepository(db).AddAsync(TestDatabase.Booking(room.Id, 60, 120), CancellationToken.None),
            "booking-update" => new SqliteBookingRepository(db).UpdateAsync(booking, CancellationToken.None),
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };
        await Assert.ThrowsAsync<InvalidOperationException>(Invoke);
        Assert.Equal(pending, db.ChangeTracker.HasChanges());
        if (transaction is not null)
        {
            Assert.Same(transaction, db.Database.CurrentTransaction);
            await transaction.RollbackAsync();
        }

        await using var verify = database.NewContext();
        Assert.Single(await verify.Rooms.ToListAsync());
        Assert.Equal(0, (await verify.Bookings.SingleAsync()).Status);
    }

    [Fact]
    public async Task CancellationUpdate_RejectsConfirmedStateAndMissingBookingWithoutInserting()
    {
        await using var database = await TestDatabase.CreateAsync();
        var room = await database.AddRoomAsync();
        var booking = TestDatabase.Booking(room.Id);
        await using var db = database.NewContext();
        var repository = new SqliteBookingRepository(db);
        await Assert.ThrowsAsync<ArgumentException>(() => repository.UpdateAsync(booking, CancellationToken.None));
        booking.Cancel();
        await Assert.ThrowsAsync<InvalidOperationException>(() => repository.UpdateAsync(booking, CancellationToken.None));
        Assert.Empty(db.ChangeTracker.Entries());
        await using var verify = database.NewContext();
        Assert.Empty(await verify.Bookings.ToListAsync());
    }
}
