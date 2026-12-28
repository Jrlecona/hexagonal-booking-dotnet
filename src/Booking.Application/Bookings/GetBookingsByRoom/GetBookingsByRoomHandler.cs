using Booking.Application.Common;
using Booking.Application.Rooms;
using Booking.Domain.ValueObjects;

namespace Booking.Application.Bookings.GetBookingsByRoom;

public sealed class GetBookingsByRoomHandler(IRoomRepository rooms, IBookingRepository bookings)
{
    public async Task<Result<IReadOnlyList<BookingDto>>> HandleAsync(GetBookingsByRoomQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        if (query.RoomId == Guid.Empty)
        {
            return Result<IReadOnlyList<BookingDto>>.Failure(Errors.Validation("Room identifier must not be empty."));
        }

        if (query.Start.HasValue != query.End.HasValue)
        {
            return Result<IReadOnlyList<BookingDto>>.Failure(Errors.Validation("Provide both range boundaries or neither."));
        }

        TimeRange? range = null;
        if (query.Start.HasValue && query.End.HasValue)
        {
            try
            {
                range = TimeRange.Create(query.Start.Value, query.End.Value);
            }
            catch (ArgumentException exception)
            {
                return Result<IReadOnlyList<BookingDto>>.Failure(Errors.Validation(exception.Message));
            }
        }

        var room = await rooms.GetByIdAsync(query.RoomId, cancellationToken);
        if (room is null)
        {
            return Result<IReadOnlyList<BookingDto>>.Failure(Errors.RoomNotFound);
        }

        var roomBookings = await bookings.GetByRoomAsync(query.RoomId, range, cancellationToken);
        IReadOnlyList<BookingDto> result = roomBookings
            .OrderBy(booking => booking.TimeRange.Start)
            .ThenBy(booking => booking.Id)
            .Select(BookingDto.FromDomain)
            .ToArray();

        return Result<IReadOnlyList<BookingDto>>.Success(result);
    }
}
