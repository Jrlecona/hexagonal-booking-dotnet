using Booking.Application.Common;
using Booking.Domain.Bookings;

namespace Booking.Application.Bookings.CancelBooking;

public sealed class CancelBookingHandler(IBookingRepository bookings)
{
    public async Task<Result<BookingDto>> HandleAsync(CancelBookingCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        cancellationToken.ThrowIfCancellationRequested();

        if (command.BookingId == Guid.Empty)
        {
            return Result<BookingDto>.Failure(Errors.Validation("Booking identifier must not be empty."));
        }

        var booking = await bookings.GetByIdAsync(command.BookingId, cancellationToken);
        if (booking is null)
        {
            return Result<BookingDto>.Failure(Errors.BookingNotFound);
        }

        if (booking.Status != BookingStatus.Cancelled)
        {
            cancellationToken.ThrowIfCancellationRequested();
            booking.Cancel();
            await bookings.UpdateAsync(booking, cancellationToken);
        }

        return Result<BookingDto>.Success(BookingDto.FromDomain(booking));
    }
}
