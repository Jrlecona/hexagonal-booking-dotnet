using System.Text.Json.Serialization;

namespace Booking.Api.Rooms;

public sealed record CreateRoomRequest([property: JsonRequired] string Name, [property: JsonRequired] int Capacity);
