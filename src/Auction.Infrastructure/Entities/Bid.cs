namespace Auction.Infrastructure.Entities;

public sealed class Bid
{
    public Guid Id { get; set; }
    public Guid AuctionId { get; set; }
    public Guid BidderId { get; set; }
    public decimal Amount { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string Status { get; set; } = "Pending";

    public Auction Auction { get; set; } = null!;
    public User Bidder { get; set; } = null!;
}
