using Auction.Infrastructure.Entities;
using Auction.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using AuctionEntity = Auction.Infrastructure.Entities.Auction;

namespace Auction.API.Repositories;

public sealed class AuctionRepository(AuctionDbContext dbContext) : IAuctionRepository
{
    public async Task<IReadOnlyList<AuctionEntity>> GetAuctionsAsync(
        string? status,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Auctions.AsNoTracking().Include(auction => auction.Product);
        if (status is not null)
        {
            query = query.Where(auction => auction.Status == status)
                .Include(auction => auction.Product);
        }

        return await query
            .OrderBy(auction => auction.StartTime)
            .ToListAsync(cancellationToken);
    }

    public Task<AuctionEntity?> GetAuctionAsync(Guid id, CancellationToken cancellationToken)
    {
        return dbContext.Auctions
            .AsNoTracking()
            .Include(auction => auction.Product)
            .SingleOrDefaultAsync(auction => auction.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Bid>> GetBidsAsync(
        Guid auctionId,
        CancellationToken cancellationToken)
    {
        return await dbContext.Bids
            .AsNoTracking()
            .Include(bid => bid.Bidder)
            .Where(bid => bid.AuctionId == auctionId)
            .OrderByDescending(bid => bid.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> AuctionExistsAsync(Guid id, CancellationToken cancellationToken)
    {
        return dbContext.Auctions.AnyAsync(auction => auction.Id == id, cancellationToken);
    }

    public Task<User?> GetUserAsync(Guid id, CancellationToken cancellationToken)
    {
        return dbContext.Users.SingleOrDefaultAsync(user => user.Id == id, cancellationToken);
    }

    public async Task CreateAuctionAsync(
        Product product,
        AuctionEntity auction,
        CancellationToken cancellationToken)
    {
        dbContext.Products.Add(product);
        auction.Product = product;
        dbContext.Auctions.Add(auction);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken)
    {
        return dbContext.Database.BeginTransactionAsync(cancellationToken);
    }

    public async Task<AuctionEntity?> GetAuctionForUpdateAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var auction = await dbContext.Auctions
            .FromSqlInterpolated(
                $"SELECT * FROM \"Auctions\" WHERE \"Id\" = {id} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
        if (auction is not null)
        {
            auction.Product = await dbContext.Products
                .SingleAsync(product => product.Id == auction.ProductId, cancellationToken);
        }

        return auction;
    }

    public void AddAcceptedBid(Bid bid, OutboxMessage outboxMessage)
    {
        dbContext.Bids.Add(bid);
        dbContext.OutboxMessages.Add(outboxMessage);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        return dbContext.SaveChangesAsync(cancellationToken);
    }
}
