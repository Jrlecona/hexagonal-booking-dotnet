using Booking.Api.Common;
using Booking.Application.Bookings.CancelBooking;
using Booking.Application.Bookings.CreateBooking;

namespace Booking.Api.Bookings;

public static class BookingEndpoints
{
    public static IEndpointRouteBuilder MapBookingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var bookings = endpoints.MapGroup("/api/bookings").WithTags("Bookings");
        bookings.MapPost("", CreateBooking).WithName("CreateBooking").WithSummary("Create a confirmed room booking")
            .WithDescription("Requires an existing active room, a start at/after current UTC time, and duration from 30 minutes through four hours. Confirmed overlaps conflict; adjacent/cancelled intervals do not. Returns the identifier without a Location header.")
            .Accepts<CreateBookingRequest>("application/json").Produces<CreatedResourceResponse>(201)
            .ProducesProblem(400).ProducesProblem(404).ProducesProblem(409).ProducesProblem(415).ProducesProblem(503).ProducesProblem(500);
        bookings.MapPost("/{id}/cancel", CancelBooking).WithName("CancelBooking").WithSummary("Cancel a booking idempotently")
            .WithDescription("Requires no request body. Repeated cancellation succeeds with 204; no cancellation deadline is imposed.")
            .Produces(204).ProducesProblem(400).ProducesProblem(404).ProducesProblem(503).ProducesProblem(500);
        return endpoints;
    }

    private static async Task<IResult> CreateBooking(CreateBookingRequest request, CreateBookingHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new CreateBookingCommand(request.RoomId, request.Start, request.End), cancellationToken);
        return result.IsSuccess ? TypedResults.Created((string?)null, new CreatedResourceResponse(result.Value)) : ApiProblems.From(result.Error!);
    }

    private static async Task<IResult> CancelBooking(Guid id, CancelBookingHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new CancelBookingCommand(id), cancellationToken);
        return result.IsSuccess ? TypedResults.NoContent() : ApiProblems.From(result.Error!);
    }
}
