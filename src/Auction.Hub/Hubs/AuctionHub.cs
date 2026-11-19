using Microsoft.AspNetCore.SignalR;

namespace Auction.Hub.Hubs;

public sealed class AuctionHub : Microsoft.AspNetCore.SignalR.Hub
{
    private readonly ILogger<AuctionHub> logger;

    public AuctionHub(ILogger<AuctionHub> logger)
    {
        this.logger = logger;
    }

    public async Task JoinAuction(string auctionId)
    {
        var group = GetAuctionGroup(auctionId);
        await Groups.AddToGroupAsync(Context.ConnectionId, group);
        logger.LogInformation(
            "Connection {ConnectionId} joined auction {AuctionId}.",
            Context.ConnectionId,
            auctionId);
    }

    public async Task LeaveAuction(string auctionId)
    {
        var group = GetAuctionGroup(auctionId);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, group);
        logger.LogInformation(
            "Connection {ConnectionId} left auction {AuctionId}.",
            Context.ConnectionId,
            auctionId);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        logger.LogInformation(
            exception,
            "Connection {ConnectionId} disconnected from Auction Hub.",
            Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }

    public static string GetAuctionGroup(string auctionId)
    {
        if (!Guid.TryParse(auctionId, out var parsedAuctionId) || parsedAuctionId == Guid.Empty)
        {
            throw new HubException("A valid auction ID is required.");
        }

        return $"auction:{parsedAuctionId:D}";
    }
}
