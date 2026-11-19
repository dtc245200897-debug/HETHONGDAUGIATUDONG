using Auction.Contracts.BidValidation.V1;
using Grpc.Core;
using Google.Protobuf.WellKnownTypes;
using System.Globalization;

namespace BidValidation.Service.Services;

public sealed class BidValidationGrpcService :
    Auction.Contracts.BidValidation.V1.BidValidation.BidValidationBase
{
    private readonly ILogger<BidValidationGrpcService> _logger;

    public BidValidationGrpcService(ILogger<BidValidationGrpcService> logger)
    {
        _logger = logger;
    }

    public override Task<BidValidationReply> ValidateBid(
        BidValidationRequest request,
        ServerCallContext context)
    {
        _logger.LogInformation(
            "Received bid validation for auction {AuctionId}, bidder {BidderId}, amount {BidAmountMinorUnits}.",
            request.AuctionId,
            request.BidderId,
            request.BidAmountMinorUnits);

        var result = Validate(request);
        _logger.LogInformation(
            "Bid validation completed for auction {AuctionId}: valid={IsValid}, code={ErrorCode}, minimum={MinimumAllowedBidMinorUnits}.",
            request.AuctionId,
            result.IsValid,
            result.ErrorCode,
            result.MinimumAllowedBidMinorUnits);

        return Task.FromResult(result);
    }

    private static BidValidationReply Validate(BidValidationRequest request)
    {
        if (!Guid.TryParse(request.AuctionId, out _) || !request.AuctionExists)
        {
            return Invalid("AUCTION_NOT_FOUND", "Auction was not found.");
        }

        if (!Guid.TryParse(request.BidderId, out _))
        {
            return Invalid("INVALID_BIDDER", "Bidder ID is invalid.");
        }

        if (!string.Equals(request.AuctionStatus, "Active", StringComparison.OrdinalIgnoreCase))
        {
            return Invalid("AUCTION_NOT_ACTIVE", "Auction is not active.");
        }

        if (request.AuctionStartTime is null || request.AuctionEndTime is null)
        {
            return Invalid("INVALID_AUCTION_TIME", "Auction start and end times are required.");
        }

        var startTime = request.AuctionStartTime.ToDateTimeOffset();
        var endTime = request.AuctionEndTime.ToDateTimeOffset();
        if (startTime >= endTime)
        {
            return Invalid("INVALID_AUCTION_TIME", "Auction start time must be before end time.");
        }

        var now = DateTimeOffset.UtcNow;
        if (now < startTime)
        {
            return Invalid("AUCTION_NOT_STARTED", "Auction has not started yet.");
        }

        if (now >= endTime)
        {
            return Invalid("AUCTION_ENDED", "Auction has ended; bids are no longer accepted.");
        }

        if (request.CurrentPriceMinorUnits < 0 ||
            request.StartingPriceMinorUnits < 0 ||
            request.MinimumIncrementMinorUnits <= 0)
        {
            return Invalid("INVALID_AUCTION_PRICING", "Auction price configuration is invalid.");
        }

        long minimumAllowedBid;
        try
        {
            minimumAllowedBid = Math.Max(
                request.StartingPriceMinorUnits,
                checked(request.CurrentPriceMinorUnits + request.MinimumIncrementMinorUnits));
        }
        catch (OverflowException)
        {
            return Invalid("INVALID_AUCTION_PRICING", "Auction price configuration is invalid.");
        }

        if (request.BidAmountMinorUnits <= 0)
        {
            return Invalid(
                "INVALID_AMOUNT",
                "Bid amount must be greater than zero.",
                minimumAllowedBid);
        }

        if (request.BidAmountMinorUnits < request.StartingPriceMinorUnits)
        {
            return Invalid(
                "BELOW_STARTING_PRICE",
                $"Bid must be at least {FormatMoney(request.StartingPriceMinorUnits)}.",
                minimumAllowedBid);
        }

        if (request.BidAmountMinorUnits <= request.CurrentPriceMinorUnits)
        {
            return Invalid(
                "BID_NOT_HIGHER_THAN_CURRENT",
                $"Bid must be greater than the current price. Minimum allowed bid is {FormatMoney(minimumAllowedBid)}.",
                minimumAllowedBid);
        }

        if (request.BidAmountMinorUnits < minimumAllowedBid)
        {
            return Invalid(
                "BELOW_MINIMUM_BID",
                $"Bid is below the minimum allowed bid of {FormatMoney(minimumAllowedBid)}.",
                minimumAllowedBid);
        }

        return new BidValidationReply
        {
            IsValid = true,
            Message = "Bid is valid.",
            MinimumAllowedBidMinorUnits = minimumAllowedBid
        };
    }

    private static BidValidationReply Invalid(
        string errorCode,
        string message,
        long minimumAllowedBid = 0)
    {
        return new BidValidationReply
        {
            IsValid = false,
            ErrorCode = errorCode,
            Message = message,
            MinimumAllowedBidMinorUnits = minimumAllowedBid
        };
    }

    private static string FormatMoney(long minorUnits)
    {
        return (minorUnits / 100m).ToString("0.00", CultureInfo.InvariantCulture);
    }
}
