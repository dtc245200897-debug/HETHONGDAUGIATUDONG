using System.Text;
using Auction.Contracts.Events;
using Auction.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;

namespace Auction.API.Messaging;

public sealed class OutboxPublisherService(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<OutboxPublisherService> logger) : BackgroundService
{
    private const string DefaultRoutingKey = "auction.bid.placed";
    private const int BatchSize = 25;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var publishedCount = await PublishBatchAsync(stoppingToken);
                if (publishedCount == 0)
                {
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Failed to publish auction outbox messages.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task<int> PublishBatchAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AuctionDbContext>();
        var messages = await dbContext.OutboxMessages
            .Where(message => message.ProcessedAt == null)
            .Where(message =>
                message.EventType == nameof(BidPlacedEvent) ||
                message.EventType == nameof(AuctionEndedEvent))
            .OrderBy(message => message.CreatedAt)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        if (messages.Count == 0)
        {
            return 0;
        }

        var factory = new ConnectionFactory
        {
            HostName = configuration["RabbitMq:Host"] ?? "localhost",
            Port = configuration.GetValue("RabbitMq:Port", 5672),
            UserName = configuration["RabbitMq:UserName"] ?? "guest",
            Password = configuration["RabbitMq:Password"] ?? "guest",
            VirtualHost = configuration["RabbitMq:VirtualHost"] ?? "/"
        };
        var exchange = configuration["RabbitMq:Exchange"] ?? "auction.events";
        var queue = configuration["RabbitMq:Queue"] ?? "audit.bid-placed";
        var bidRoutingKey = configuration["RabbitMq:RoutingKey"] ?? DefaultRoutingKey;
        var auctionEndedRoutingKey =
            configuration["RabbitMq:AuctionEndedRoutingKey"] ?? "auction.ended";

        await using var connection = await factory.CreateConnectionAsync(cancellationToken);
        var channelOptions = new CreateChannelOptions(
            publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true);
        await using var channel = await connection.CreateChannelAsync(channelOptions, cancellationToken);
        await channel.ExchangeDeclareAsync(
            exchange,
            "topic",
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(
            queue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(
            queue,
            exchange,
            bidRoutingKey,
            cancellationToken: cancellationToken);

        foreach (var message in messages)
        {
            var routingKey = message.EventType == nameof(AuctionEndedEvent)
                ? auctionEndedRoutingKey
                : bidRoutingKey;
            var properties = new BasicProperties
            {
                ContentType = "application/json",
                MessageId = message.Id.ToString(),
                Type = message.EventType,
                Persistent = true
            };
            await channel.BasicPublishAsync(
                exchange,
                routingKey,
                mandatory: true,
                basicProperties: properties,
                body: Encoding.UTF8.GetBytes(message.Payload),
                cancellationToken: cancellationToken);
            message.ProcessedAt = DateTimeOffset.UtcNow;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Published {Count} auction event(s) to RabbitMQ.", messages.Count);
        return messages.Count;
    }
}
