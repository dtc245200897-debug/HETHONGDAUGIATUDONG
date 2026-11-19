using System.Text.Json.Serialization;

namespace Auction.API.Dtos;

public sealed record ApiErrorResponse(
    int Status,
    string Error,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    decimal? MinimumAllowedBid = null);
