using Booking.Api.Common;
using Booking.Application.Bookings;
using Booking.Application.Bookings.GetBookingsByRoom;
using Booking.Application.Rooms;
using Booking.Application.Rooms.CheckRoomAvailability;
using Booking.Application.Rooms.CreateRoom;
using Booking.Application.Rooms.GetRooms;
using Microsoft.AspNetCore.Mvc;

namespace Booking.Api.Rooms;

public static class RoomEndpoints
{
    public static IEndpointRouteBuilder MapRoomEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var rooms = endpoints.MapGroup("/api/rooms").WithTags("Rooms");
        rooms.MapPost("", CreateRoom).WithName("CreateRoom").WithSummary("Create an active meeting room")
            .WithDescription("Names must be nonblank and capacity positive. Returns the new identifier without a Location header.")
            .Accepts<CreateRoomRequest>("application/json").Produces<CreatedResourceResponse>(201)
            .ProducesProblem(400).ProducesProblem(415).ProducesProblem(503).ProducesProblem(500);
        rooms.MapGet("", GetRooms).WithName("GetRooms").WithSummary("List all meeting rooms")
            .WithDescription("Includes inactive rooms; ordered by name and identifier.")
            .Produces<IReadOnlyList<RoomDto>>().ProducesProblem(503).ProducesProblem(500);
        rooms.MapGet("/{id}/bookings", GetBookingsByRoom).WithName("GetBookingsByRoom").WithSummary("List a room's booking history")
            .WithDescription("Includes cancelled bookings and inactive-room history. Omit both start/end for all history, or supply both to select half-open overlaps. Ordered by start then identifier.")
            .Produces<IReadOnlyList<BookingDto>>().ProducesProblem(400).ProducesProblem(404).ProducesProblem(503).ProducesProblem(500);
        rooms.MapGet("/{id}/availability", CheckRoomAvailability).WithName("CheckRoomAvailability").WithSummary("Check room occupancy for an interval")
            .WithDescription("Requires both start/end. Historical and non-bookable durations are allowed. Unavailable intervals return 200 with isAvailable=false. Inactive rooms return 409.")
            .Produces<RoomAvailabilityDto>().ProducesProblem(400).ProducesProblem(404).ProducesProblem(409).ProducesProblem(503).ProducesProblem(500);
        return endpoints;
    }

    private static async Task<IResult> CreateRoom(CreateRoomRequest request, CreateRoomHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new CreateRoomCommand(request.Name, request.Capacity), cancellationToken);
        return result.IsSuccess ? TypedResults.Created((string?)null, new CreatedResourceResponse(result.Value)) : ApiProblems.From(result.Error!);
    }

    private static async Task<IResult> GetRooms(GetRoomsHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetRoomsQuery(), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : ApiProblems.From(result.Error!);
    }

    private static async Task<IResult> GetBookingsByRoom(Guid id, [FromQuery] string? start, [FromQuery] string? end,
        GetBookingsByRoomHandler handler, CancellationToken cancellationToken)
    {
        if (!TimestampInput.TryParseRange(start, end, false, out DateTimeOffset? from, out DateTimeOffset? to))
        {
            return ApiProblems.InvalidTimestampRange();
        }

        var result = await handler.HandleAsync(new GetBookingsByRoomQuery(id, from, to), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : ApiProblems.From(result.Error!);
    }

    private static async Task<IResult> CheckRoomAvailability(Guid id, [FromQuery] string? start, [FromQuery] string? end,
        CheckRoomAvailabilityHandler handler, CancellationToken cancellationToken)
    {
        if (!TimestampInput.TryParseRange(start, end, true, out DateTimeOffset? from, out DateTimeOffset? to))
        {
            return ApiProblems.InvalidTimestampRange();
        }

        var result = await handler.HandleAsync(new CheckRoomAvailabilityQuery(id, from!.Value, to!.Value), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : ApiProblems.From(result.Error!);
    }
}
