using System.Text.Json.Serialization;

namespace Booking.Api.Bookings;

public sealed record CreateBookingRequest(
    [property: JsonRequired] Guid RoomId,
    [property: JsonRequired] DateTimeOffset Start,
    [property: JsonRequired] DateTimeOffset End);
