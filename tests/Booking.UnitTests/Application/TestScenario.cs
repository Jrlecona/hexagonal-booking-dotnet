using Booking.Application.Bookings;
using Booking.Application.Rooms;
using Booking.Domain.Bookings;
using Booking.Domain.Rooms;
using Booking.Domain.ValueObjects;
using BookingAggregate = Booking.Domain.Bookings.Booking;

namespace Booking.UnitTests.Application;

internal sealed record RepositoryCall(string Operation, CancellationToken Token);

internal sealed class TestScenario
{
    public static DateTimeOffset Now { get; } = new(2030, 1, 15, 12, 0, 0, TimeSpan.Zero);
    public List<RepositoryCall> Calls { get; } = [];
    public TestRoomRepository Rooms { get; }
    public TestBookingRepository Bookings { get; }
    public TestTimeProvider Clock { get; } = new(Now);

    public TestScenario()
    {
        Rooms = new TestRoomRepository(Calls);
        Bookings = new TestBookingRepository(Calls);
    }

    public Room AddRoom(bool active = true, string name = "Board Room")
    {
        var room = Room.Create(name, 8);
        if (!active)
        {
            room.Deactivate();
        }

        Rooms.Items.Add(room);
        return room;
    }

    public BookingAggregate AddBooking(Guid roomId, int startMinutes = 60, int endMinutes = 120, bool cancelled = false)
    {
        var booking = BookingAggregate.Create(roomId,
            TimeRange.Create(Now.AddMinutes(startMinutes), Now.AddMinutes(endMinutes)), Now.AddDays(-1));
        if (cancelled)
        {
            booking.Cancel();
        }

        Bookings.Items.Add(booking);
        return booking;
    }
}

internal sealed class TestTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public int Reads { get; private set; }

    public override DateTimeOffset GetUtcNow()
    {
        Reads++;
        return Now;
    }
}

internal sealed class TestRoomRepository(List<RepositoryCall> calls) : IRoomRepository
{
    public List<Room> Items { get; } = [];
    public Exception? Failure { get; set; }
    public Action? AfterGetById { get; set; }
    public Guid? LastRequestedId { get; private set; }

    public Task<Room?> GetByIdAsync(Guid roomId, CancellationToken cancellationToken)
    {
        Record("rooms.get", cancellationToken);
        LastRequestedId = roomId;
        Room? room = Items.SingleOrDefault(item => item.Id == roomId);
        AfterGetById?.Invoke();
        return Task.FromResult(room);
    }

    public Task<IReadOnlyList<Room>> GetAllAsync(CancellationToken cancellationToken)
    {
        Record("rooms.list", cancellationToken);
        return Task.FromResult<IReadOnlyList<Room>>(Items.ToArray());
    }

    public Task AddAsync(Room room, CancellationToken cancellationToken)
    {
        Record("rooms.add", cancellationToken);
        Items.Add(room);
        return Task.CompletedTask;
    }

    private void Record(string operation, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        calls.Add(new RepositoryCall(operation, token));
        if (Failure is not null)
        {
            throw Failure;
        }
    }
}

internal sealed class TestBookingRepository(List<RepositoryCall> calls) : IBookingRepository
{
    public List<BookingAggregate> Items { get; } = [];
    public Exception? Failure { get; set; }
    public Exception? WriteFailure { get; set; }
    public BookingCreationOutcome AddOutcome { get; set; } = BookingCreationOutcome.Created;
    public TaskCompletionSource<BookingCreationOutcome>? PendingAdd { get; set; }
    public Action? AfterGetById { get; set; }
    public Action? AfterOverlapCheck { get; set; }
    public Guid? LastRequestedRoomId { get; private set; }
    public Guid? LastRequestedBookingId { get; private set; }
    public TimeRange? LastRange { get; private set; }

    public Task<BookingAggregate?> GetByIdAsync(Guid bookingId, CancellationToken cancellationToken)
    {
        Record("bookings.get", cancellationToken);
        LastRequestedBookingId = bookingId;
        var booking = Items.SingleOrDefault(item => item.Id == bookingId);
        AfterGetById?.Invoke();
        return Task.FromResult(booking);
    }

    public Task<BookingCreationOutcome> AddAsync(BookingAggregate booking, CancellationToken cancellationToken)
    {
        Record("bookings.add", cancellationToken);
        if (WriteFailure is not null)
        {
            throw WriteFailure;
        }

        if (PendingAdd is not null)
        {
            return PendingAdd.Task;
        }

        if (AddOutcome == BookingCreationOutcome.Created)
        {
            Items.Add(booking);
        }

        return Task.FromResult(AddOutcome);
    }

    public Task UpdateAsync(BookingAggregate booking, CancellationToken cancellationToken)
    {
        Record("bookings.update", cancellationToken);
        if (WriteFailure is not null)
        {
            throw WriteFailure;
        }

        Assert.Contains(booking, Items);
        return Task.CompletedTask;
    }

    public Task<bool> HasOverlappingConfirmedBookingAsync(Guid roomId, TimeRange range, CancellationToken cancellationToken)
    {
        Record("bookings.overlap", cancellationToken);
        LastRequestedRoomId = roomId;
        LastRange = range;
        bool overlaps = Items.Any(booking => booking.RoomId == roomId && booking.Status == BookingStatus.Confirmed
            && booking.TimeRange.Start < range.End && range.Start < booking.TimeRange.End);
        AfterOverlapCheck?.Invoke();
        return Task.FromResult(overlaps);
    }

    public Task<IReadOnlyList<BookingAggregate>> GetByRoomAsync(Guid roomId, TimeRange? range, CancellationToken cancellationToken)
    {
        Record("bookings.list", cancellationToken);
        LastRequestedRoomId = roomId;
        LastRange = range;
        IReadOnlyList<BookingAggregate> result = Items.Where(booking => booking.RoomId == roomId
            && (range is null || (booking.TimeRange.Start < range.End && range.Start < booking.TimeRange.End))).ToArray();
        return Task.FromResult(result);
    }

    private void Record(string operation, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        calls.Add(new RepositoryCall(operation, token));
        if (Failure is not null)
        {
            throw Failure;
        }
    }
}
