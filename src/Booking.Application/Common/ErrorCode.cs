namespace Booking.Application.Common;

public enum ErrorCode
{
    Validation,
    RoomNotFound,
    RoomInactive,
    BookingNotFound,
    BookingConflict,
    StorageContention
}
