namespace Auction.Infrastructure.Entities;

public sealed class Product
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public decimal StartingPrice { get; set; }
    public Guid SellerId { get; set; }

    public User Seller { get; set; } = null!;
    public ICollection<Auction> Auctions { get; set; } = new List<Auction>();
}
