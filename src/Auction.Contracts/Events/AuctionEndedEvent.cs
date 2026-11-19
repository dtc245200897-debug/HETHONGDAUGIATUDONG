namespace Auction.Contracts.Events;

public sealed record AuctionEndedEvent(
    Guid EventId,
    Guid AuctionId,
    Guid? WinnerId,
    DateTimeOffset EndedAt);
