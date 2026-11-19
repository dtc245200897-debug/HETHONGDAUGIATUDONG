namespace Auction.API.Exceptions;

public sealed class ApiException(
    int statusCode,
    string message,
    decimal? minimumAllowedBid = null) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public decimal? MinimumAllowedBid { get; } = minimumAllowedBid;
}

public sealed class DependencyUnavailableException(string message, Exception innerException)
    : Exception(message, innerException);
