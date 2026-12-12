using System.Text.Json;
using Auction.Contracts.Events;
using Auction.Infrastructure.Entities;
using Auction.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Auction.API.Messaging;

public sealed class AuctionCloserService(
    IServiceScopeFactory scopeFactory,
    ILogger<AuctionCloserService> logger) : BackgroundService
{
    private static readonly TimeSpan ScanInterval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CloseExpiredAuctionsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Failed to close expired auctions.");
            }

            await Task.Delay(ScanInterval, stoppingToken);
        }
    }

    private async Task CloseExpiredAuctionsAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AuctionDbContext>();
        var now = DateTimeOffset.UtcNow;
        var expiredAuctions = await dbContext.Auctions
            .Where(auction => auction.Status != "Closed" && auction.EndTime <= now)
            .ToListAsync(cancellationToken);

        foreach (var auction in expiredAuctions)
        {
            var winnerId = await dbContext.Bids
                .Where(bid => bid.AuctionId == auction.Id && bid.Status == "Accepted")
                .OrderByDescending(bid => bid.Amount)
                .ThenByDescending(bid => bid.CreatedAt)
                .Select(bid => (Guid?)bid.BidderId)
                .FirstOrDefaultAsync(cancellationToken);

            auction.Status = "Closed";
            auction.WinnerId = winnerId;

            var auctionEndedEvent = new AuctionEndedEvent(
                Guid.NewGuid(),
                auction.Id,
                winnerId,
                now);
            dbContext.OutboxMessages.Add(new OutboxMessage
            {
                Id = auctionEndedEvent.EventId,
                EventType = nameof(AuctionEndedEvent),
                Payload = JsonSerializer.Serialize(auctionEndedEvent),
                CreatedAt = now
            });
        }

        if (expiredAuctions.Count > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            logger.LogInformation(
                "Closed {Count} expired auction(s) and created realtime end events.",
                expiredAuctions.Count);
        }
    }
}
