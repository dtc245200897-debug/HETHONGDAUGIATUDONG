using System.ComponentModel.DataAnnotations;

namespace Auction.API.Dtos;

public sealed class CreateBidRequest
{
    public Guid BidderId { get; init; }

    [Range(typeof(decimal), "-9999999999999999.99", "9999999999999999.99")]
    public decimal Amount { get; init; }
}
