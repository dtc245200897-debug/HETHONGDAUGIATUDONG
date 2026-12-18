using Auction.Contracts.BidValidation.V1;
using Auction.API.Data;
using Auction.API.Dtos;
using Auction.API.GraphQL;
using Auction.API.Messaging;
using Auction.API.Middleware;
using Auction.API.Repositories;
using Auction.API.Services;
using Auction.Contracts.EduSubmit.V1;
using Auction.Infrastructure.Persistence;
using HotChocolate;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var message = string.Join(
                " ",
                context.ModelState.Values
                    .SelectMany(value => value.Errors)
                    .Select(error => error.ErrorMessage));
            return new BadRequestObjectResult(
                new ApiErrorResponse(StatusCodes.Status400BadRequest, message));
        };
    });
builder.Services.AddCors(options =>
{
    var allowedOrigins = builder.Configuration
        .GetSection("Cors:AllowedOrigins")
        .Get<string[]>() ?? [];
    options.AddPolicy("AuctionApi", policy =>
    {
        if (allowedOrigins.Length == 0)
        {
            throw new InvalidOperationException(
                "Configure at least one Cors:AllowedOrigins value for Auction.API.");
        }

        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
    options.SwaggerDoc("v1", new Microsoft.OpenApi.OpenApiInfo
    {
        Title = "OnlineAuction API",
        Version = "v1"
    }));
var connectionString = builder.Configuration.GetConnectionString("AuctionDatabase")
    ?? throw new InvalidOperationException(
        "Connection string 'AuctionDatabase' is required.");
builder.Services.AddDbContext<AuctionDbContext>(options =>
    options.UseNpgsql(connectionString));
builder.Services.AddGrpcClient<BidValidation.BidValidationClient>(options =>
{
    var address = builder.Configuration["Services:BidValidation:Address"]
        ?? throw new InvalidOperationException(
            "Configuration value 'Services:BidValidation:Address' is required.");
    options.Address = new Uri(address);
});
builder.Services.AddGrpcClient<EduSubmit.EduSubmitClient>(options =>
{
    var address = builder.Configuration["Services:EduSubmit:Address"]
        ?? builder.Configuration["Services:BidValidation:Address"]
        ?? throw new InvalidOperationException(
            "Configuration value 'Services:EduSubmit:Address' is required.");
    options.Address = new Uri(address);
});
builder.Services.AddScoped<IAuctionRepository, AuctionRepository>();
builder.Services.AddScoped<IAuctionService, AuctionService>();
builder.Services.AddHostedService<OutboxPublisherService>();
builder.Services.AddHostedService<AuctionCloserService>();
builder.Services
    .AddGraphQLServer()
    .AddQueryType<EduSubmitQuery>();

var app = builder.Build();
app.UseMiddleware<ApiExceptionMiddleware>();
app.UseCors("AuctionApi");

if (app.Environment.IsDevelopment())
{
    await using var scope = app.Services.CreateAsyncScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<AuctionDbContext>();
    await dbContext.Database.MigrateAsync();
    await DevelopmentDataSeeder.SeedAsync(dbContext);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();
app.MapGraphQL("/graphql");

app.Run();
