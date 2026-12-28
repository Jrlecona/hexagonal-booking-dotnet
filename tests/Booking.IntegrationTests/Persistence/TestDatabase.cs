using Booking.Application.Bookings;
using Booking.Domain.Bookings;
using Booking.Domain.Rooms;
using Booking.Domain.ValueObjects;
using Booking.Infrastructure.Persistence;
using Booking.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using BookingAggregate = Booking.Domain.Bookings.Booking;

namespace Booking.IntegrationTests.Persistence;

internal sealed class TestDatabase : IAsyncDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "hexagonal-booking-tests-" + Guid.NewGuid());
    public static DateTimeOffset Start { get; } = new(2020, 1, 15, 12, 0, 0, TimeSpan.Zero);
    public string ConnectionString { get; }

    private TestDatabase()
    {
        Directory.CreateDirectory(_directory);
        ConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(_directory, "booking.db"),
            ForeignKeys = true,
            DefaultTimeout = 2,
            Pooling = false
        }.ToString();
    }

    public static async Task<TestDatabase> CreateAsync()
    {
        var database = new TestDatabase();
        await using var db = database.NewContext();
        await db.Database.MigrateAsync();
        return database;
    }

    public BookingDbContext NewContext(params IInterceptor[] interceptors) => new(
        new DbContextOptionsBuilder<BookingDbContext>()
            .UseSqlite(ConnectionString, sqlite => sqlite.CommandTimeout(2)).AddInterceptors(interceptors).Options);

    public async Task<Room> AddRoomAsync(bool active = true)
    {
        var room = Room.Create("Board Room", 8);
        if (!active)
        {
            room.Deactivate();
        }

        await using var db = NewContext();
        await new SqliteRoomRepository(db).AddAsync(room, CancellationToken.None);
        return room;
    }

    public static BookingAggregate Booking(Guid roomId, int start = 0, int end = 60, bool cancelled = false) =>
        BookingAggregate.Restore(Guid.NewGuid(), roomId,
            TimeRange.Create(Start.AddMinutes(start), Start.AddMinutes(end)),
            cancelled ? BookingStatus.Cancelled : BookingStatus.Confirmed);

    public async Task<BookingAggregate> AddBookingAsync(Guid roomId, int start = 0, int end = 60, bool cancelled = false)
    {
        var booking = Booking(roomId, start, end, cancelled);
        await using var db = NewContext();
        Assert.Equal(BookingCreationOutcome.Created, await new SqliteBookingRepository(db).AddAsync(booking, CancellationToken.None));
        return booking;
    }

    public ValueTask DisposeAsync()
    {
        Directory.Delete(_directory, recursive: true);
        return ValueTask.CompletedTask;
    }
}
