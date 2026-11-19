using Audit.Worker;
using Auction.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = Host.CreateApplicationBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("AuctionDatabase")
    ?? throw new InvalidOperationException(
        "Connection string 'AuctionDatabase' is required.");
builder.Services.AddDbContext<AuctionDbContext>(options =>
    options.UseNpgsql(connectionString));
builder.Services.AddHostedService<AuditWorker>();

var host = builder.Build();
host.Run();
