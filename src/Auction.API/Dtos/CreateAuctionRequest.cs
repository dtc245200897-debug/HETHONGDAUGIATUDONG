using System.ComponentModel.DataAnnotations;

namespace Auction.API.Dtos;

public sealed class CreateAuctionRequest
{
    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string ProductName { get; init; } = string.Empty;

    [StringLength(10_000)]
    public string? ProductDescription { get; init; }

    [Url]
    [StringLength(2048)]
    public string? ImageUrl { get; init; }

    [Range(typeof(decimal), "0.01", "9999999999999999.99")]
    public decimal StartingPrice { get; init; }

    public Guid SellerId { get; init; }
    public DateTimeOffset StartTime { get; init; }
    public DateTimeOffset EndTime { get; init; }
}
