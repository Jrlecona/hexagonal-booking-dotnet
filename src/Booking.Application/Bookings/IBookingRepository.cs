using Booking.Domain.ValueObjects;
using BookingAggregate = Booking.Domain.Bookings.Booking;

namespace Booking.Application.Bookings;

public interface IBookingRepository
{
    Task<BookingAggregate?> GetByIdAsync(Guid bookingId, CancellationToken cancellationToken);
    Task AddAsync(BookingAggregate booking, CancellationToken cancellationToken);
    Task UpdateAsync(BookingAggregate booking, CancellationToken cancellationToken);

    // Match only this room's Confirmed bookings with Start < range.End && range.Start < End.
    Task<bool> HasOverlappingConfirmedBookingAsync(Guid roomId, TimeRange range, CancellationToken cancellationToken);

    // Include all statuses; null means all history, otherwise match half-open overlap.
    Task<IReadOnlyList<BookingAggregate>> GetByRoomAsync(Guid roomId, TimeRange? range, CancellationToken cancellationToken);
}
