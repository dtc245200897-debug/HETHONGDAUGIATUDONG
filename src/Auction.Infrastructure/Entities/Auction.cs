namespace Auction.Infrastructure.Entities;

public sealed class Auction
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public DateTimeOffset StartTime { get; set; }
    public DateTimeOffset EndTime { get; set; }
    public decimal CurrentPrice { get; set; }
    public string Status { get; set; } = "Scheduled";
    public Guid? WinnerId { get; set; }

    public Product Product { get; set; } = null!;
    public User? Winner { get; set; }
    public ICollection<Bid> Bids { get; set; } = new List<Bid>();
    public ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();
}
