using Auction.Hub.Hubs;
using Auction.Hub.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSignalR();
builder.Services.AddCors(options =>
{
    var allowedOrigins = builder.Configuration
        .GetSection("Cors:AllowedOrigins")
        .Get<string[]>() ?? [];
    options.AddPolicy("SignalR", policy =>
    {
        if (allowedOrigins.Length == 0)
        {
            throw new InvalidOperationException(
                "Configure at least one Cors:AllowedOrigins value for the Auction Hub.");
        }

        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});
builder.Services.AddHostedService<BidEventConsumerService>();

var app = builder.Build();

app.UseCors("SignalR");
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapHub<AuctionHub>("/hubs/auctions");

app.Run();
