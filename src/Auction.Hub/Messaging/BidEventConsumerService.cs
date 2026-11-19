using System.Text;
using System.Text.Json;
using Auction.Contracts.Events;
using Auction.Hub.Hubs;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Auction.Hub.Messaging;

public sealed class BidEventConsumerService(
    IHubContext<AuctionHub> hubContext,
    IConfiguration configuration,
    ILogger<BidEventConsumerService> logger) : BackgroundService
{
    private const string DefaultExchange = "auction.events";
    private const string BidPlacedRoutingKey = "auction.bid.placed";
    private const string AuctionEndedRoutingKey = "auction.ended";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Auction Hub lost its RabbitMQ consumer.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task ConsumeAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = configuration["RabbitMq:Host"] ?? "localhost",
            Port = configuration.GetValue("RabbitMq:Port", 5672),
            UserName = configuration["RabbitMq:UserName"] ?? "guest",
            Password = configuration["RabbitMq:Password"] ?? "guest",
            VirtualHost = configuration["RabbitMq:VirtualHost"] ?? "/",
            AutomaticRecoveryEnabled = false,
            ConsumerDispatchConcurrency = 1
        };
        var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using (connection)
        {
            var connectionClosed = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously);
            connection.ConnectionShutdownAsync += (_, _) =>
            {
                connectionClosed.TrySetResult();
                return Task.CompletedTask;
            };

            var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
            await using (channel)
            {
                await DeclareTopologyAsync(channel, stoppingToken);
                await channel.BasicQosAsync(
                    prefetchSize: 0,
                    prefetchCount: 1,
                    global: false,
                    cancellationToken: stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += (_, delivery) =>
                    ProcessDeliveryAsync(channel, delivery, stoppingToken);

                var queue = configuration["RabbitMq:HubQueue"] ?? "hub.auction-events";
                await channel.BasicConsumeAsync(
                    queue: queue,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);
                logger.LogInformation("Auction Hub consuming RabbitMQ queue {Queue}.", queue);

                await connectionClosed.Task.WaitAsync(stoppingToken);
            }
        }
    }

    private async Task DeclareTopologyAsync(IChannel channel, CancellationToken cancellationToken)
    {
        var exchange = configuration["RabbitMq:Exchange"] ?? DefaultExchange;
        var queue = configuration["RabbitMq:HubQueue"] ?? "hub.auction-events";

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
            BidPlacedRoutingKey,
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(
            queue,
            exchange,
            AuctionEndedRoutingKey,
            cancellationToken: cancellationToken);
    }

    private async Task ProcessDeliveryAsync(
        IChannel channel,
        BasicDeliverEventArgs delivery,
        CancellationToken stoppingToken)
    {
        try
        {
            var messageType = delivery.BasicProperties.Type;
            var payload = Encoding.UTF8.GetString(delivery.Body.Span);
            switch (messageType)
            {
                case nameof(BidPlacedEvent):
                    await BroadcastBidPlacedAsync(
                        JsonSerializer.Deserialize<BidPlacedEvent>(payload)
                            ?? throw new JsonException("BidPlaced event payload was empty."),
                        stoppingToken);
                    break;
                case nameof(AuctionEndedEvent):
                    await BroadcastAuctionEndedAsync(
                        JsonSerializer.Deserialize<AuctionEndedEvent>(payload)
                            ?? throw new JsonException("AuctionEnded event payload was empty."),
                        stoppingToken);
                    break;
                default:
                    logger.LogWarning(
                        "Ignoring unsupported RabbitMQ event type {EventType} with message {MessageId}.",
                        messageType,
                        delivery.BasicProperties.MessageId);
                    break;
            }

            await channel.BasicAckAsync(
                delivery.DeliveryTag,
                multiple: false,
                cancellationToken: stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            await channel.BasicNackAsync(
                delivery.DeliveryTag,
                multiple: false,
                requeue: true,
                cancellationToken: CancellationToken.None);
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Could not broadcast RabbitMQ message {MessageId}; requeueing it.",
                delivery.BasicProperties.MessageId);
            await channel.BasicNackAsync(
                delivery.DeliveryTag,
                multiple: false,
                requeue: true,
                cancellationToken: CancellationToken.None);
        }
    }

    private async Task BroadcastBidPlacedAsync(
        BidPlacedEvent bidPlacedEvent,
        CancellationToken cancellationToken)
    {
        if (bidPlacedEvent.AuctionId == Guid.Empty ||
            bidPlacedEvent.BidId == Guid.Empty ||
            bidPlacedEvent.BidderId == Guid.Empty ||
            string.IsNullOrWhiteSpace(bidPlacedEvent.BidderName) ||
            bidPlacedEvent.BidAmount <= 0 ||
            bidPlacedEvent.CreatedAt == default)
        {
            throw new JsonException("BidPlaced event contains invalid required fields.");
        }

        var group = AuctionHub.GetAuctionGroup(bidPlacedEvent.AuctionId.ToString());
        var update = new
        {
            auctionId = bidPlacedEvent.AuctionId,
            bidId = bidPlacedEvent.BidId,
            bidderId = bidPlacedEvent.BidderId,
            bidderName = bidPlacedEvent.BidderName,
            amount = bidPlacedEvent.BidAmount,
            currentPrice = bidPlacedEvent.BidAmount,
            createdAt = bidPlacedEvent.CreatedAt
        };

        await hubContext.Clients.Group(group).SendAsync(
            "ReceiveNewBid",
            update,
            cancellationToken);
        await hubContext.Clients.Group(group).SendAsync(
            "AuctionUpdated",
            new
            {
                auctionId = bidPlacedEvent.AuctionId,
                currentPrice = bidPlacedEvent.BidAmount,
                updatedAt = bidPlacedEvent.CreatedAt
            },
            cancellationToken);
        logger.LogInformation(
            "Broadcast bid {BidId} for auction {AuctionId} to its SignalR group.",
            bidPlacedEvent.BidId,
            bidPlacedEvent.AuctionId);
    }

    private async Task BroadcastAuctionEndedAsync(
        AuctionEndedEvent auctionEndedEvent,
        CancellationToken cancellationToken)
    {
        if (auctionEndedEvent.AuctionId == Guid.Empty || auctionEndedEvent.EndedAt == default)
        {
            throw new JsonException("AuctionEnded event contains invalid required fields.");
        }

        var group = AuctionHub.GetAuctionGroup(auctionEndedEvent.AuctionId.ToString());
        await hubContext.Clients.Group(group).SendAsync(
            "AuctionEnded",
            new
            {
                auctionId = auctionEndedEvent.AuctionId,
                winnerId = auctionEndedEvent.WinnerId,
                endedAt = auctionEndedEvent.EndedAt
            },
            cancellationToken);
        logger.LogInformation(
            "Broadcast ended notification for auction {AuctionId} to its SignalR group.",
            auctionEndedEvent.AuctionId);
    }
}
