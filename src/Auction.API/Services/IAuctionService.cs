using Auction.API.Dtos;

namespace Auction.API.Services;

public interface IAuctionService
{
    Task<AuctionResponse> CreateAuctionAsync(
        CreateAuctionRequest request,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<AuctionSummaryResponse>> GetAuctionsAsync(
        string? status,
        CancellationToken cancellationToken);
    Task<AuctionResponse?> GetAuctionAsync(Guid id, CancellationToken cancellationToken);
    Task<BidResponse> PlaceBidAsync(
        Guid auctionId,
        CreateBidRequest request,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<BidResponse>> GetBidsAsync(Guid auctionId, CancellationToken cancellationToken);
}
