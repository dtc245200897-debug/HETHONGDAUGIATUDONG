using Auction.API.Dtos;
using Auction.API.Services;
using Microsoft.AspNetCore.Mvc;

namespace Auction.API.Controllers;

[ApiController]
[Route("api/auctions")]
[Produces("application/json")]
public sealed class AuctionsController(IAuctionService auctionService) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<AuctionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<AuctionResponse>> Create(
        [FromBody] CreateAuctionRequest request,
        CancellationToken cancellationToken)
    {
        var auction = await auctionService.CreateAuctionAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = auction.Id }, auction);
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<AuctionSummaryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<IReadOnlyList<AuctionSummaryResponse>>> GetAll(
        [FromQuery] string? status,
        CancellationToken cancellationToken)
    {
        return Ok(await auctionService.GetAuctionsAsync(status, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<AuctionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<AuctionResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var auction = await auctionService.GetAuctionAsync(id, cancellationToken);
        return auction is null ? NotFound(new ApiErrorResponse(404, "Auction was not found.")) : Ok(auction);
    }

    [HttpPost("{id:guid}/bids")]
    [ProducesResponseType<BidResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<BidResponse>> PlaceBid(
        Guid id,
        [FromBody] CreateBidRequest request,
        CancellationToken cancellationToken)
    {
        var bid = await auctionService.PlaceBidAsync(id, request, cancellationToken);
        return CreatedAtAction(
            nameof(GetBids),
            new { id },
            bid);
    }

    [HttpGet("{id:guid}/bids")]
    [ProducesResponseType<IReadOnlyList<BidResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<IReadOnlyList<BidResponse>>> GetBids(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await auctionService.GetBidsAsync(id, cancellationToken));
    }
}
