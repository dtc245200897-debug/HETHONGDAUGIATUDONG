using System.Text.Json;
using Auction.API.Dtos;
using Auction.API.Exceptions;
using Auction.API.Repositories;
using Auction.Contracts.BidValidation.V1;
using Auction.Contracts.Events;
using Auction.Infrastructure.Entities;
using Grpc.Core;
using Google.Protobuf.WellKnownTypes;
using AuctionEntity = Auction.Infrastructure.Entities.Auction;

namespace Auction.API.Services;

public sealed class AuctionService(
    IAuctionRepository repository,
    BidValidation.BidValidationClient bidValidationClient,
    IConfiguration configuration) : IAuctionService
{
    private static readonly HashSet<string> AuctionStatuses =
        new(StringComparer.OrdinalIgnoreCase) { "Scheduled", "Active", "Closed" };

    public async Task<AuctionResponse> CreateAuctionAsync(
        CreateAuctionRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ProductName))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "ProductName is required.");
        }

        if (request.SellerId == Guid.Empty)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "SellerId is required.");
        }

        var startTime = request.StartTime.ToUniversalTime();
        var endTime = request.EndTime.ToUniversalTime();
        if (startTime == DateTimeOffset.MinValue ||
            endTime == DateTimeOffset.MinValue ||
            startTime >= endTime)
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "StartTime and EndTime are required, and StartTime must be before EndTime.");
        }

        EnsureMoneyHasAtMostTwoDecimalPlaces(request.StartingPrice, "StartingPrice");

        var seller = await repository.GetUserAsync(request.SellerId, cancellationToken);
        if (seller is null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, "Seller was not found.");
        }

        var product = new Product
        {
            Id = Guid.NewGuid(),
            Name = request.ProductName.Trim(),
            Description = request.ProductDescription,
            ImageUrl = request.ImageUrl,
            StartingPrice = request.StartingPrice,
            SellerId = seller.Id
        };
        var now = DateTimeOffset.UtcNow;
        var auction = new AuctionEntity
        {
            Id = Guid.NewGuid(),
            ProductId = product.Id,
            StartTime = startTime,
            EndTime = endTime,
            CurrentPrice = product.StartingPrice,
            Status = startTime > now ? "Scheduled" : "Active"
        };

        await repository.CreateAuctionAsync(product, auction, cancellationToken);
        return MapAuction(auction);
    }

    public async Task<IReadOnlyList<AuctionSummaryResponse>> GetAuctionsAsync(
        string? status,
        CancellationToken cancellationToken)
    {
        string? normalizedStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            normalizedStatus = AuctionStatuses.FirstOrDefault(
                knownStatus => string.Equals(knownStatus, status.Trim(), StringComparison.OrdinalIgnoreCase));
            if (normalizedStatus is null)
            {
                throw new ApiException(
                    StatusCodes.Status400BadRequest,
                    "Status must be Scheduled, Active, or Closed.");
            }
        }

        var auctions = await repository.GetAuctionsAsync(normalizedStatus, cancellationToken);
        return auctions.Select(auction => new AuctionSummaryResponse(
            auction.Id,
            auction.ProductId,
            auction.Product.Name,
            auction.StartTime,
            auction.EndTime,
            auction.CurrentPrice,
            auction.Status)).ToArray();
    }

    public async Task<AuctionResponse?> GetAuctionAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var auction = await repository.GetAuctionAsync(id, cancellationToken);
        return auction is null ? null : MapAuction(auction);
    }

    public async Task<BidResponse> PlaceBidAsync(
        Guid auctionId,
        CreateBidRequest request,
        CancellationToken cancellationToken)
    {
        if (auctionId == Guid.Empty)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "Auction ID is invalid.");
        }

        if (request.BidderId == Guid.Empty)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "BidderId is required.");
        }

        EnsureMoneyHasAtMostTwoDecimalPlaces(request.Amount, "Amount");
        var bidder = await repository.GetUserAsync(request.BidderId, cancellationToken);
        if (bidder is null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, "Bidder was not found.");
        }

        var minimumIncrement = configuration.GetValue<decimal>("Auctions:MinimumBidIncrement", 1m);
        EnsureMoneyHasAtMostTwoDecimalPlaces(minimumIncrement, "Auctions:MinimumBidIncrement");
        if (minimumIncrement <= 0)
        {
            throw new InvalidOperationException(
                "Configuration value 'Auctions:MinimumBidIncrement' must be greater than zero.");
        }

        await using var transaction = await repository.BeginTransactionAsync(cancellationToken);
        var auction = await repository.GetAuctionForUpdateAsync(auctionId, cancellationToken);
        var validationRequest = new BidValidationRequest
        {
            AuctionId = auctionId.ToString(),
            BidderId = bidder.Id.ToString(),
            BidAmountMinorUnits = ToMinorUnits(request.Amount),
            AuctionExists = auction is not null,
            MinimumIncrementMinorUnits = ToMinorUnits(minimumIncrement)
        };

        if (auction is not null)
        {
            validationRequest.CurrentPriceMinorUnits = ToMinorUnits(auction.CurrentPrice);
            validationRequest.StartingPriceMinorUnits = ToMinorUnits(auction.Product.StartingPrice);
            validationRequest.AuctionStartTime = Timestamp.FromDateTimeOffset(auction.StartTime);
            validationRequest.AuctionEndTime = Timestamp.FromDateTimeOffset(auction.EndTime);
            validationRequest.AuctionStatus = auction.Status;
        }

        BidValidationReply validation;
        try
        {
            var timeoutSeconds = configuration.GetValue(
                "Services:BidValidation:TimeoutSeconds",
                5);
            validation = await bidValidationClient.ValidateBidAsync(
                validationRequest,
                deadline: DateTime.UtcNow.AddSeconds(timeoutSeconds),
                cancellationToken: cancellationToken);
        }
        catch (RpcException exception)
        {
            throw new DependencyUnavailableException(
                exception.StatusCode == StatusCode.DeadlineExceeded
                    ? "Bid Validation Service timed out."
                    : "Bid Validation Service is unavailable.",
                exception);
        }

        if (!validation.IsValid)
        {
            var statusCode = validation.ErrorCode switch
            {
                "AUCTION_NOT_FOUND" => StatusCodes.Status404NotFound,
                "AUCTION_NOT_ACTIVE" or "AUCTION_NOT_STARTED" or "AUCTION_ENDED" =>
                    StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest
            };
            throw new ApiException(
                statusCode,
                validation.Message,
                validation.MinimumAllowedBidMinorUnits > 0
                    ? validation.MinimumAllowedBidMinorUnits / 100m
                    : null);
        }

        if (auction is null)
        {
            throw new InvalidOperationException(
                "Bid Validation Service accepted a bid for a missing auction.");
        }

        var now = DateTimeOffset.UtcNow;
        auction.CurrentPrice = request.Amount;
        auction.Status = "Active";
        var bid = new Bid
        {
            Id = Guid.NewGuid(),
            AuctionId = auction.Id,
            BidderId = bidder.Id,
            Bidder = bidder,
            Amount = request.Amount,
            CreatedAt = now,
            Status = "Accepted"
        };
        var bidPlacedEvent = new BidPlacedEvent(
            Guid.NewGuid(),
            auction.Id,
            bid.Id,
            bidder.Id,
            bidder.FullName,
            bid.Amount,
            now);
        var outboxMessage = new OutboxMessage
        {
            Id = bidPlacedEvent.EventId,
            EventType = nameof(BidPlacedEvent),
            Payload = JsonSerializer.Serialize(bidPlacedEvent),
            CreatedAt = now
        };

        repository.AddAcceptedBid(bid, outboxMessage);
        await repository.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return MapBid(bid);
    }

    public async Task<IReadOnlyList<BidResponse>> GetBidsAsync(
        Guid auctionId,
        CancellationToken cancellationToken)
    {
        if (!await repository.AuctionExistsAsync(auctionId, cancellationToken))
        {
            throw new ApiException(StatusCodes.Status404NotFound, "Auction was not found.");
        }

        var bids = await repository.GetBidsAsync(auctionId, cancellationToken);
        return bids.Select(MapBid).ToArray();
    }

    private static AuctionResponse MapAuction(AuctionEntity auction)
    {
        return new AuctionResponse(
            auction.Id,
            new ProductResponse(
                auction.Product.Id,
                auction.Product.Name,
                auction.Product.Description,
                auction.Product.ImageUrl,
                auction.Product.StartingPrice,
                auction.Product.SellerId),
            auction.StartTime,
            auction.EndTime,
            auction.CurrentPrice,
            auction.Status,
            auction.WinnerId);
    }

    private static BidResponse MapBid(Bid bid)
    {
        return new BidResponse(
            bid.Id,
            bid.AuctionId,
            bid.BidderId,
            bid.Bidder.FullName,
            bid.Amount,
            bid.CreatedAt,
            bid.Status);
    }

    private static void EnsureMoneyHasAtMostTwoDecimalPlaces(decimal amount, string fieldName)
    {
        if (decimal.Round(amount, 2) != amount)
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                $"{fieldName} must have at most two decimal places.");
        }
    }

    private static long ToMinorUnits(decimal amount)
    {
        return checked((long)(amount * 100m));
    }
}
