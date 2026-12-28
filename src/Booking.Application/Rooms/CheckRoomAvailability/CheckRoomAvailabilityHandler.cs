using Booking.Application.Bookings;
using Booking.Application.Common;
using Booking.Domain.ValueObjects;

namespace Booking.Application.Rooms.CheckRoomAvailability;

public sealed class CheckRoomAvailabilityHandler(IRoomRepository rooms, IBookingRepository bookings)
{
    public async Task<Result<RoomAvailabilityDto>> HandleAsync(CheckRoomAvailabilityQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        if (query.RoomId == Guid.Empty)
        {
            return Result<RoomAvailabilityDto>.Failure(Errors.Validation("Room identifier must not be empty."));
        }

        TimeRange range;
        try
        {
            range = TimeRange.Create(query.Start, query.End);
        }
        catch (ArgumentException exception)
        {
            return Result<RoomAvailabilityDto>.Failure(Errors.Validation(exception.Message));
        }

        var room = await rooms.GetByIdAsync(query.RoomId, cancellationToken);
        if (room is null)
        {
            return Result<RoomAvailabilityDto>.Failure(Errors.RoomNotFound);
        }

        if (!room.IsActive)
        {
            return Result<RoomAvailabilityDto>.Failure(Errors.RoomInactive);
        }

        bool hasConflict = await bookings.HasOverlappingConfirmedBookingAsync(query.RoomId, range, cancellationToken);
        return Result<RoomAvailabilityDto>.Success(new RoomAvailabilityDto(query.RoomId, range.Start, range.End, !hasConflict));
    }
}
