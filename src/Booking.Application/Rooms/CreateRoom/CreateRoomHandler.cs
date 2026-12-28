using Booking.Application.Common;
using Booking.Domain.Rooms;

namespace Booking.Application.Rooms.CreateRoom;

public sealed class CreateRoomHandler(IRoomRepository rooms)
{
    public async Task<Result<Guid>> HandleAsync(CreateRoomCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        cancellationToken.ThrowIfCancellationRequested();

        Room room;
        try
        {
            room = Room.Create(command.Name, command.Capacity);
        }
        catch (ArgumentException exception)
        {
            return Result<Guid>.Failure(Errors.Validation(exception.Message));
        }

        await rooms.AddAsync(room, cancellationToken);
        return Result<Guid>.Success(room.Id);
    }
}
