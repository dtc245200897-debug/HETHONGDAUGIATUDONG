namespace Auction.API.Dtos;

public sealed record BidResponse(
    Guid Id,
    Guid AuctionId,
    Guid BidderId,
    string BidderName,
    decimal Amount,
    DateTimeOffset CreatedAt,
    string Status);
