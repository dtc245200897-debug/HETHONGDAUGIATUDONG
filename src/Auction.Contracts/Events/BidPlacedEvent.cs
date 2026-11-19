namespace Auction.Contracts.Events;

public sealed record BidPlacedEvent(
    Guid EventId,
    Guid AuctionId,
    Guid BidId,
    Guid BidderId,
    string BidderName,
    decimal BidAmount,
    DateTimeOffset CreatedAt);
