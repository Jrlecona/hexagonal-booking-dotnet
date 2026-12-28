namespace Booking.Application.Common;

public sealed record ApplicationError(ErrorCode Code, string Message);
