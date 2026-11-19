namespace Auction.Infrastructure.Entities;

public sealed class AuditLog
{
    public Guid Id { get; set; }
    public Guid? EventId { get; set; }
    public Guid AuctionId { get; set; }
    public Guid UserId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? Details { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Auction Auction { get; set; } = null!;
    public User User { get; set; } = null!;
}
