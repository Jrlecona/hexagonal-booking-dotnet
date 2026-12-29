using Booking.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace Booking.Api.Common;

public static class ApiProblems
{
    public static IResult From(ApplicationError error)
    {
        (int status, string title) = error.Code switch
        {
            ErrorCode.Validation => (400, "Invalid request"),
            ErrorCode.RoomNotFound => (404, "Room not found"),
            ErrorCode.BookingNotFound => (404, "Booking not found"),
            ErrorCode.RoomInactive => (409, "Room inactive"),
            ErrorCode.BookingConflict => (409, "Booking conflict"),
            ErrorCode.StorageContention => (503, "Storage temporarily unavailable"),
            _ => throw new ArgumentOutOfRangeException(nameof(error))
        };
        return Results.Problem(Create(status, title, error.Message, error.Code.ToString()));
    }

    public static IResult InvalidTimestampRange() => From(Errors.Validation(
        "Provide both start and end as ISO 8601 timestamps with seconds and an explicit Z or +/-HH:mm offset; booking history also allows both to be omitted."));

    internal static ProblemDetails Create(int status, string title, string detail, string code) => new()
    {
        Status = status,
        Title = title,
        Detail = detail,
        Extensions = { ["code"] = code }
    };
}
