namespace Booking.Application.Common;

public sealed class Result<T> where T : notnull
{
    private readonly T? _value;

    private Result(T value)
    {
        _value = value;
    }

    private Result(ApplicationError error)
    {
        Error = error;
    }

    public bool IsSuccess => Error is null;
    public ApplicationError? Error { get; }
    public T Value => IsSuccess ? _value! : throw new InvalidOperationException("A failed result has no value.");

    public static Result<T> Success(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new Result<T>(value);
    }

    public static Result<T> Failure(ApplicationError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new Result<T>(error);
    }
}
