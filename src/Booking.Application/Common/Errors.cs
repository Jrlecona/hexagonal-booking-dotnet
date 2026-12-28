namespace Booking.Application.Common;

public static class Errors
{
    public static ApplicationError RoomNotFound { get; } = new(ErrorCode.RoomNotFound, "Room was not found.");
    public static ApplicationError RoomInactive { get; } = new(ErrorCode.RoomInactive, "Room is inactive.");
    public static ApplicationError BookingNotFound { get; } = new(ErrorCode.BookingNotFound, "Booking was not found.");
    public static ApplicationError BookingConflict { get; } = new(ErrorCode.BookingConflict, "A confirmed booking overlaps the requested interval.");

    public static ApplicationError StorageContention { get; } = new(ErrorCode.StorageContention, "Storage is busy; retry the operation later.");

    public static ApplicationError Validation(string message) => new(ErrorCode.Validation, message);
}
