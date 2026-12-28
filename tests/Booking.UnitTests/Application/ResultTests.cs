using Booking.Application.Common;

namespace Booking.UnitTests.Application;

public sealed class ResultTests
{
    [Fact]
    public void Success_CarriesValueWithoutError()
    {
        var result = Result<bool>.Success(false);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value);
        Assert.Null(result.Error);
    }

    [Fact]
    public void Failure_CarriesErrorAndHasNoValue()
    {
        var result = Result<Guid>.Failure(Errors.BookingConflict);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.BookingConflict, result.Error?.Code);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void Factories_RejectNullValueAndError()
    {
        Assert.Throws<ArgumentNullException>(() => Result<string>.Success(null!));
        Assert.Throws<ArgumentNullException>(() => Result<string>.Failure(null!));
    }
}
