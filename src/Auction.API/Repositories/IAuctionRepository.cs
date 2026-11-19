using Auction.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore.Storage;
using AuctionEntity = Auction.Infrastructure.Entities.Auction;

namespace Auction.API.Repositories;

public interface IAuctionRepository
{
    Task<IReadOnlyList<AuctionEntity>> GetAuctionsAsync(string? status, CancellationToken cancellationToken);
    Task<AuctionEntity?> GetAuctionAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<Bid>> GetBidsAsync(Guid auctionId, CancellationToken cancellationToken);
    Task<bool> AuctionExistsAsync(Guid id, CancellationToken cancellationToken);
    Task<User?> GetUserAsync(Guid id, CancellationToken cancellationToken);
    Task CreateAuctionAsync(Product product, AuctionEntity auction, CancellationToken cancellationToken);
    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken);
    Task<AuctionEntity?> GetAuctionForUpdateAsync(Guid id, CancellationToken cancellationToken);
    void AddAcceptedBid(Bid bid, OutboxMessage outboxMessage);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
