using System.Text;
using System.Text.Json;
using Auction.Contracts.Events;
using Auction.Infrastructure.Entities;
using Auction.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Audit.Worker;

public sealed class AuditWorker(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<AuditWorker> logger) : BackgroundService
{
    private const string DefaultExchange = "auction.events";
    private const string DefaultRoutingKey = "auction.bid.placed";
    private const string RetryCountHeader = "x-retry-count";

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
                logger.LogError(exception, "Audit worker lost its RabbitMQ consumer; reconnecting.");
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
            ConsumerDispatchConcurrency = 1
        };
        var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using (connection)
        {
            var channelOptions = new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true);
            var channel = await connection.CreateChannelAsync(channelOptions, stoppingToken);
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

                var queue = configuration["RabbitMq:Queue"] ?? "audit.bid-placed";
                await channel.BasicConsumeAsync(
                    queue: queue,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);
                logger.LogInformation("Consuming BidPlaced events from RabbitMQ queue {Queue}.", queue);

                var shutdown = new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                connection.ConnectionShutdownAsync += (_, _) =>
                {
                    shutdown.TrySetResult(true);
                    return Task.CompletedTask;
                };
                await shutdown.Task.WaitAsync(stoppingToken);
            }
        }
    }

    private async Task DeclareTopologyAsync(IChannel channel, CancellationToken cancellationToken)
    {
        var exchange = configuration["RabbitMq:Exchange"] ?? DefaultExchange;
        var routingKey = configuration["RabbitMq:RoutingKey"] ?? DefaultRoutingKey;
        var queue = configuration["RabbitMq:Queue"] ?? "audit.bid-placed";
        var retryExchange = configuration["RabbitMq:RetryExchange"] ?? "auction.audit.retry";
        var retryQueue = configuration["RabbitMq:RetryQueue"] ?? "audit.bid-placed.retry";
        var retryRoutingKey = configuration["RabbitMq:RetryRoutingKey"] ?? retryQueue;
        var deadLetterExchange =
            configuration["RabbitMq:DeadLetterExchange"] ?? "auction.audit.dead";
        var deadLetterQueue =
            configuration["RabbitMq:DeadLetterQueue"] ?? "audit.bid-placed.dead";
        var deadLetterRoutingKey =
            configuration["RabbitMq:DeadLetterRoutingKey"] ?? deadLetterQueue;
        var retryDelay = configuration.GetValue("RabbitMq:RetryDelayMilliseconds", 10_000);

        await channel.ExchangeDeclareAsync(
            exchange, "topic", durable: true, autoDelete: false,
            cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(
            retryExchange, "direct", durable: true, autoDelete: false,
            cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(
            deadLetterExchange, "direct", durable: true, autoDelete: false,
            cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(
            queue, durable: true, exclusive: false, autoDelete: false,
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(
            queue, exchange, routingKey, cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(
            retryQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-message-ttl"] = retryDelay,
                ["x-dead-letter-exchange"] = exchange,
                ["x-dead-letter-routing-key"] = routingKey
            },
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(
            retryQueue, retryExchange, retryRoutingKey, cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(
            deadLetterQueue, durable: true, exclusive: false, autoDelete: false,
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(
            deadLetterQueue,
            deadLetterExchange,
            deadLetterRoutingKey,
            cancellationToken: cancellationToken);
    }

    private async Task ProcessDeliveryAsync(
        IChannel channel,
        BasicDeliverEventArgs delivery,
        CancellationToken stoppingToken)
    {
        var messageId = delivery.BasicProperties.MessageId;
        logger.LogInformation(
            "Received RabbitMQ message {MessageId} from {RoutingKey}.",
            messageId,
            delivery.RoutingKey);

        try
        {
            var payload = Encoding.UTF8.GetString(delivery.Body.Span);
            var bidPlacedEvent = JsonSerializer.Deserialize<BidPlacedEvent>(payload)
                ?? throw new JsonException("BidPlaced event payload was empty.");
            ValidateEvent(bidPlacedEvent);
            await StoreAuditLogAsync(bidPlacedEvent, stoppingToken);

            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, stoppingToken);
            logger.LogInformation(
                "Processed BidPlaced event {EventId} for bid {BidId}.",
                bidPlacedEvent.EventId,
                bidPlacedEvent.BidId);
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
                "Failed to process RabbitMQ message {MessageId}; routing it to retry or dead-letter handling.",
                messageId);
            await RetryOrDeadLetterAsync(channel, delivery, stoppingToken);
        }
    }

    private async Task StoreAuditLogAsync(
        BidPlacedEvent bidPlacedEvent,
        CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AuctionDbContext>();
        if (await dbContext.AuditLogs.AnyAsync(
                auditLog => auditLog.EventId == bidPlacedEvent.EventId,
                cancellationToken))
        {
            logger.LogInformation(
                "BidPlaced event {EventId} was already persisted; acknowledging duplicate delivery.",
                bidPlacedEvent.EventId);
            return;
        }

        dbContext.AuditLogs.Add(new AuditLog
        {
            Id = bidPlacedEvent.EventId,
            EventId = bidPlacedEvent.EventId,
            AuctionId = bidPlacedEvent.AuctionId,
            UserId = bidPlacedEvent.BidderId,
            Action = "BidPlaced",
            Details = JsonSerializer.Serialize(new
            {
                bidPlacedEvent.BidId,
                bidPlacedEvent.BidAmount
            }),
            CreatedAt = bidPlacedEvent.CreatedAt
        });
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task RetryOrDeadLetterAsync(
        IChannel channel,
        BasicDeliverEventArgs delivery,
        CancellationToken cancellationToken)
    {
        try
        {
            var currentRetryCount = GetRetryCount(delivery.BasicProperties.Headers);
            var maximumRetries = configuration.GetValue("RabbitMq:MaxRetries", 5);
            var isDeadLetter = currentRetryCount >= maximumRetries;
            var exchange = isDeadLetter
                ? configuration["RabbitMq:DeadLetterExchange"] ?? "auction.audit.dead"
                : configuration["RabbitMq:RetryExchange"] ?? "auction.audit.retry";
            var routingKey = isDeadLetter
                ? configuration["RabbitMq:DeadLetterRoutingKey"] ?? "audit.bid-placed.dead"
                : configuration["RabbitMq:RetryRoutingKey"] ?? "audit.bid-placed.retry";
            var headers = new Dictionary<string, object?>
            {
                [RetryCountHeader] = isDeadLetter ? currentRetryCount : currentRetryCount + 1
            };
            var properties = new BasicProperties
            {
                ContentType = delivery.BasicProperties.ContentType,
                MessageId = delivery.BasicProperties.MessageId,
                Type = delivery.BasicProperties.Type,
                Persistent = true,
                Headers = headers
            };

            await channel.BasicPublishAsync(
                exchange,
                routingKey,
                mandatory: true,
                basicProperties: properties,
                body: delivery.Body,
                cancellationToken: cancellationToken);
            await channel.BasicAckAsync(
                delivery.DeliveryTag,
                multiple: false,
                cancellationToken: cancellationToken);

            if (isDeadLetter)
            {
                logger.LogError(
                    "Message {MessageId} exceeded {MaxRetries} retries and was sent to the dead-letter queue.",
                    delivery.BasicProperties.MessageId,
                    maximumRetries);
            }
            else
            {
                logger.LogWarning(
                    "Message {MessageId} scheduled for retry {RetryNumber} of {MaxRetries}.",
                    delivery.BasicProperties.MessageId,
                    currentRetryCount + 1,
                    maximumRetries);
            }
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Failed to publish retry/dead-letter copy for message {MessageId}; requeueing original delivery.",
                delivery.BasicProperties.MessageId);
            await channel.BasicNackAsync(
                delivery.DeliveryTag,
                multiple: false,
                requeue: true,
                cancellationToken: CancellationToken.None);
        }
    }

    private static int GetRetryCount(IDictionary<string, object?>? headers)
    {
        if (headers is null || !headers.TryGetValue(RetryCountHeader, out var value) || value is null)
        {
            return 0;
        }

        return value switch
        {
            byte[] bytes when int.TryParse(Encoding.UTF8.GetString(bytes), out var parsed) => parsed,
            _ when int.TryParse(Convert.ToString(value), out var parsed) => parsed,
            _ => 0
        };
    }

    private static void ValidateEvent(BidPlacedEvent bidPlacedEvent)
    {
        if (bidPlacedEvent.EventId == Guid.Empty ||
            bidPlacedEvent.AuctionId == Guid.Empty ||
            bidPlacedEvent.BidId == Guid.Empty ||
            bidPlacedEvent.BidderId == Guid.Empty ||
            bidPlacedEvent.BidAmount <= 0 ||
            bidPlacedEvent.CreatedAt == default)
        {
            throw new JsonException("BidPlaced event contains invalid required fields.");
        }
    }
}
