namespace Auction.API.Dtos;

public sealed record AuctionResponse(
    Guid Id,
    ProductResponse Product,
    DateTimeOffset StartTime,
    DateTimeOffset EndTime,
    decimal CurrentPrice,
    string Status,
    Guid? WinnerId);

public sealed record ProductResponse(
    Guid Id,
    string Name,
    string? Description,
    string? ImageUrl,
    decimal StartingPrice,
    Guid SellerId);
