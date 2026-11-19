namespace Auction.API.Dtos;

public sealed record AuctionSummaryResponse(
    Guid Id,
    Guid ProductId,
    string ProductName,
    DateTimeOffset StartTime,
    DateTimeOffset EndTime,
    decimal CurrentPrice,
    string Status);
