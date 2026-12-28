using Booking.Application.Bookings;
using Booking.Application.Bookings.CancelBooking;
using Booking.Application.Bookings.GetBookingsByRoom;
using Booking.Application.Common;
using Booking.Application.Rooms.CheckRoomAvailability;
using Booking.Domain.Bookings;
using Booking.Domain.ValueObjects;
using Booking.Infrastructure;
using Booking.Infrastructure.Persistence;
using Booking.Infrastructure.Persistence.Mapping;
using Booking.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using BookingAggregate = Booking.Domain.Bookings.Booking;

namespace Booking.IntegrationTests.Persistence;

public sealed class PersistenceTests
{
    [Fact]
    public async Task Migrations_CreateCleanDatabaseAndAreRepeatableWithNoModelDrift()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var db = database.NewContext();

        await db.Database.MigrateAsync();

        Assert.Single(await db.Database.GetAppliedMigrationsAsync());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Empty(await db.Rooms.ToListAsync());
        Assert.Empty(await db.Bookings.ToListAsync());
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "PRAGMA index_list('Bookings')";
        await using var reader = await command.ExecuteReaderAsync();
        var names = new List<string>();
        while (await reader.ReadAsync())
        {
            names.Add(reader.GetString(1));
        }

        Assert.Contains("IX_Bookings_Confirmed_Range", names);
        Assert.Contains("IX_Bookings_RoomId_StartUtcTicks", names);
    }

    [Fact]
    public async Task Rooms_RoundTripInactiveStateAndIdentityAsDetachedSnapshots()
    {
        await using var database = await TestDatabase.CreateAsync();
        var room = await database.AddRoomAsync(false);
        await using var db = database.NewContext();
        var repository = new SqliteRoomRepository(db);

        var loaded = await repository.GetByIdAsync(room.Id, CancellationToken.None);
        Assert.NotNull(loaded);
        Assert.Equal(room.Id, loaded.Id);
        Assert.Equal(room.Name, loaded.Name);
        Assert.Equal(room.Capacity, loaded.Capacity);
        Assert.False(loaded.IsActive);
        loaded.Activate();
        Assert.False((await repository.GetByIdAsync(room.Id, CancellationToken.None))!.IsActive);
        Assert.Single(await repository.GetAllAsync(CancellationToken.None));
        Assert.Null(await repository.GetByIdAsync(Guid.NewGuid(), CancellationToken.None));
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Bookings_RehydrateHistoricalIntervalsAndCancelledStateWithoutCreationClockValidation(bool cancelled)
    {
        await using var database = await TestDatabase.CreateAsync();
        var room = await database.AddRoomAsync();
        DateTimeOffset start = new DateTimeOffset(2000, 1, 1, 12, 0, 0, TimeSpan.FromHours(5.5)).AddTicks(1234);
        var range = TimeRange.Create(start, start.AddMinutes(30).AddTicks(99).ToOffset(TimeSpan.FromHours(-4)));
        var original = BookingAggregate.Restore(Guid.NewGuid(), room.Id, range,
            cancelled ? BookingStatus.Cancelled : BookingStatus.Confirmed);
        await using (var writer = database.NewContext())
        {
            Assert.Equal(BookingCreationOutcome.Created,
                await new SqliteBookingRepository(writer).AddAsync(original, CancellationToken.None));
        }

        await using var reader = database.NewContext();
        var loaded = await new SqliteBookingRepository(reader).GetByIdAsync(original.Id, CancellationToken.None);
        Assert.NotNull(loaded);
        Assert.Equal(original.Id, loaded.Id);
        Assert.Equal(room.Id, loaded.RoomId);
        Assert.Equal(original.Status, loaded.Status);
        Assert.Equal(range, loaded.TimeRange);
        Assert.Equal(TimeSpan.Zero, loaded.TimeRange.Start.Offset);
        Assert.Equal(TimeSpan.Zero, loaded.TimeRange.End.Offset);
        var row = await reader.Bookings.AsNoTracking().SingleAsync();
        Assert.Equal(range.Start.UtcTicks, row.StartUtcTicks);
        Assert.Equal(range.End.UtcTicks, row.EndUtcTicks);
        Assert.Equal(range, PersistenceMapper.ToDomain(row).TimeRange);
        Assert.Null(await new SqliteBookingRepository(reader).GetByIdAsync(Guid.NewGuid(), CancellationToken.None));
    }

    [Fact]
    public async Task Cancellation_PersistsAndIsIdempotentAcrossIndependentContextsAndFreesAvailability()
    {
        await using var database = await TestDatabase.CreateAsync();
        var room = await database.AddRoomAsync();
        var booking = await database.AddBookingAsync(room.Id);
        for (int attempt = 0; attempt < 2; attempt++)
        {
            await using var db = database.NewContext();
            var result = await new CancelBookingHandler(new SqliteBookingRepository(db))
                .HandleAsync(new CancelBookingCommand(booking.Id));
            Assert.True(result.IsSuccess);
            Assert.Equal(BookingStatus.Cancelled, result.Value.Status);
        }

        await using var verify = database.NewContext();
        var repository = new SqliteBookingRepository(verify);
        Assert.Equal(BookingStatus.Cancelled, (await repository.GetByIdAsync(booking.Id, CancellationToken.None))!.Status);
        Assert.False(await repository.HasOverlappingConfirmedBookingAsync(room.Id, booking.TimeRange, CancellationToken.None));
        Assert.Equal(BookingCreationOutcome.Created,
            await repository.AddAsync(TestDatabase.Booking(room.Id), CancellationToken.None));
        Assert.Equal(2, await verify.Bookings.CountAsync());
    }

    [Fact]
    public async Task DependencyInjection_RegistersScopedPortsWithoutConnectingOrMigrating()
    {
        await using var database = await TestDatabase.CreateAsync();
        var services = new ServiceCollection();
        services.AddBookingInfrastructure(database.ConnectionString);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        Assert.IsType<SqliteRoomRepository>(scope.ServiceProvider.GetRequiredService<Booking.Application.Rooms.IRoomRepository>());
        Assert.IsType<SqliteBookingRepository>(scope.ServiceProvider.GetRequiredService<IBookingRepository>());
        Assert.Same(scope.ServiceProvider.GetRequiredService<BookingDbContext>(), scope.ServiceProvider.GetRequiredService<BookingDbContext>());
    }
    [Fact]
    public async Task InactiveRoomHistory_RemainsReadableWhileAvailabilityReturnsInactiveFailure()
    {
        await using var database = await TestDatabase.CreateAsync();
        var room = await database.AddRoomAsync();
        var booking = await database.AddBookingAsync(room.Id, cancelled: true);
        await using var db = database.NewContext();
        await db.Rooms.Where(row => row.Id == room.Id).ExecuteUpdateAsync(setters => setters.SetProperty(row => row.IsActive, false));
        var rooms = new SqliteRoomRepository(db);
        var bookings = new SqliteBookingRepository(db);

        var history = await new GetBookingsByRoomHandler(rooms, bookings).HandleAsync(new GetBookingsByRoomQuery(room.Id));
        var availability = await new CheckRoomAvailabilityHandler(rooms, bookings)
            .HandleAsync(new CheckRoomAvailabilityQuery(room.Id, TestDatabase.Start, TestDatabase.Start.AddHours(1)));

        Assert.True(history.IsSuccess);
        Assert.Equal(booking.Id, Assert.Single(history.Value).Id);
        Assert.Equal(BookingStatus.Cancelled, history.Value[0].Status);
        Assert.Equal(ErrorCode.RoomInactive, availability.Error?.Code);
    }

}
