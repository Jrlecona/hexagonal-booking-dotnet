namespace Booking.Application.Common;

// Outbound storage fault; HTTP adapters may map it without referencing a database provider.
public sealed class StorageContentionException(Exception innerException)
    : Exception("Storage is temporarily busy.", innerException);
