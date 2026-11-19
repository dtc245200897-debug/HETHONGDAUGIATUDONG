using System.Text.Json;
using Auction.Infrastructure.Entities;
using Auction.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using AuctionEntity = Auction.Infrastructure.Entities.Auction;

namespace Auction.API.Data;

public static class DevelopmentDataSeeder
{
    private static readonly Guid SellerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid BidderId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid ProductId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid AuctionId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid BidId = Guid.Parse("55555555-5555-5555-5555-555555555555");
    private static readonly Guid AuditLogId = Guid.Parse("66666666-6666-6666-6666-666666666666");
    private static readonly Guid OutboxMessageId = Guid.Parse("77777777-7777-7777-7777-777777777777");

    public static async Task SeedAsync(AuctionDbContext dbContext, CancellationToken cancellationToken = default)
    {
        if (await dbContext.Users.AnyAsync(user => user.Id == SellerId, cancellationToken))
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var seller = new User
        {
            Id = SellerId,
            FullName = "Demo Seller",
            Email = "seller@example.local",
            PasswordHash = "development-seed-no-login",
            Role = "Seller",
            CreatedAt = now
        };
        var bidder = new User
        {
            Id = BidderId,
            FullName = "Demo Bidder",
            Email = "bidder@example.local",
            PasswordHash = "development-seed-no-login",
            Role = "Bidder",
            CreatedAt = now
        };
        var product = new Product
        {
            Id = ProductId,
            Name = "Demo collectible",
            Description = "Development-only sample product.",
            StartingPrice = 100_000m,
            SellerId = SellerId
        };
        var auction = new AuctionEntity
        {
            Id = AuctionId,
            ProductId = ProductId,
            StartTime = now.AddHours(-1),
            EndTime = now.AddHours(1),
            CurrentPrice = 110_000m,
            Status = "Active"
        };
        var bid = new Bid
        {
            Id = BidId,
            AuctionId = AuctionId,
            BidderId = BidderId,
            Amount = 110_000m,
            CreatedAt = now,
            Status = "Accepted"
        };

        dbContext.Users.AddRange(seller, bidder);
        dbContext.Products.Add(product);
        dbContext.Auctions.Add(auction);
        dbContext.Bids.Add(bid);
        dbContext.AuditLogs.Add(new AuditLog
        {
            Id = AuditLogId,
            AuctionId = AuctionId,
            UserId = BidderId,
            Action = "BidAccepted",
            Details = "Development seed bid.",
            CreatedAt = now
        });
        dbContext.OutboxMessages.Add(new OutboxMessage
        {
            Id = OutboxMessageId,
            EventType = "AuctionBidAccepted",
            Payload = JsonSerializer.Serialize(new
            {
                auctionId = AuctionId,
                bidId = BidId,
                bidderId = BidderId,
                amount = bid.Amount
            }),
            CreatedAt = now
        });

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
