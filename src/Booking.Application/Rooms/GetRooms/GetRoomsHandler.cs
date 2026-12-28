using Booking.Application.Common;

namespace Booking.Application.Rooms.GetRooms;

public sealed class GetRoomsHandler(IRoomRepository rooms)
{
    public async Task<Result<IReadOnlyList<RoomDto>>> HandleAsync(GetRoomsQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        var allRooms = await rooms.GetAllAsync(cancellationToken);
        IReadOnlyList<RoomDto> result = allRooms
            .OrderBy(room => room.Name, StringComparer.Ordinal)
            .ThenBy(room => room.Id)
            .Select(room => new RoomDto(room.Id, room.Name, room.Capacity, room.IsActive))
            .ToArray();

        return Result<IReadOnlyList<RoomDto>>.Success(result);
    }
}
