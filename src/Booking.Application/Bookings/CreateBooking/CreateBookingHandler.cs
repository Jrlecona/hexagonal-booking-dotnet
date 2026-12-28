using Booking.Application.Common;
using Booking.Application.Rooms;
using Booking.Domain.ValueObjects;
using BookingAggregate = Booking.Domain.Bookings.Booking;

namespace Booking.Application.Bookings.CreateBooking;

public sealed class CreateBookingHandler(IRoomRepository rooms, IBookingRepository bookings, TimeProvider timeProvider)
{
    public async Task<Result<Guid>> HandleAsync(CreateBookingCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        cancellationToken.ThrowIfCancellationRequested();

        DateTimeOffset currentTime = timeProvider.GetUtcNow();
        BookingAggregate booking;
        try
        {
            var range = TimeRange.Create(command.Start, command.End);
            booking = BookingAggregate.Create(command.RoomId, range, currentTime);
        }
        catch (ArgumentException exception)
        {
            return Result<Guid>.Failure(Errors.Validation(exception.Message));
        }

        var room = await rooms.GetByIdAsync(command.RoomId, cancellationToken);
        if (room is null)
        {
            return Result<Guid>.Failure(Errors.RoomNotFound);
        }

        if (!room.IsActive)
        {
            return Result<Guid>.Failure(Errors.RoomInactive);
        }

        bool hasConflict = await bookings.HasOverlappingConfirmedBookingAsync(command.RoomId, booking.TimeRange, cancellationToken);
        if (hasConflict)
        {
            return Result<Guid>.Failure(Errors.BookingConflict);
        }

        cancellationToken.ThrowIfCancellationRequested();
        BookingCreationOutcome outcome = await bookings.AddAsync(booking, cancellationToken);
        return outcome switch
        {
            BookingCreationOutcome.Created => Result<Guid>.Success(booking.Id),
            BookingCreationOutcome.Conflict => Result<Guid>.Failure(Errors.BookingConflict),
            BookingCreationOutcome.RoomNotFound => Result<Guid>.Failure(Errors.RoomNotFound),
            BookingCreationOutcome.RoomInactive => Result<Guid>.Failure(Errors.RoomInactive),
            BookingCreationOutcome.Contended => Result<Guid>.Failure(Errors.StorageContention),
            _ => throw new InvalidOperationException("Unknown booking creation outcome.")
        };
    }
}
