namespace Booking.Application.Bookings;

public enum BookingCreationOutcome
{
    Created,
    Conflict,
    RoomNotFound,
    RoomInactive,
    Contended
}
