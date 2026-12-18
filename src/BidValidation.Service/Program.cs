using Microsoft.AspNetCore.Server.Kestrel.Core;
using BidValidation.Service.Services;

var builder = WebApplication.CreateBuilder(args);
var grpcPort = builder.Configuration.GetValue("Grpc:Port", 8080);

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(grpcPort, listenOptions =>
        listenOptions.Protocols = HttpProtocols.Http2);
});

builder.Services.AddGrpc();

var app = builder.Build();

app.MapGrpcService<BidValidationGrpcService>();
app.MapGrpcService<EduSubmitGrpcService>();

app.Run();
