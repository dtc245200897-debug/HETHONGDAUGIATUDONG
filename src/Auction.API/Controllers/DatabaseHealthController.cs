using Auction.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auction.API.Controllers;

[ApiController]
[Route("health/database")]
public sealed class DatabaseHealthController(AuctionDbContext dbContext) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
        if (!canConnect)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                status = "unavailable",
                database = "postgresql"
            });
        }

        var tableCounts = new
        {
            users = await dbContext.Users.CountAsync(cancellationToken),
            products = await dbContext.Products.CountAsync(cancellationToken),
            auctions = await dbContext.Auctions.CountAsync(cancellationToken),
            bids = await dbContext.Bids.CountAsync(cancellationToken),
            auditLogs = await dbContext.AuditLogs.CountAsync(cancellationToken),
            outboxMessages = await dbContext.OutboxMessages.CountAsync(cancellationToken)
        };

        return Ok(new
        {
            status = "ok",
            database = "postgresql",
            tableCounts
        });
    }
}
