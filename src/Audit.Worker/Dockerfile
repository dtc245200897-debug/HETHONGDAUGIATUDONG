FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/Audit.Worker/Audit.Worker.csproj src/Audit.Worker/
COPY src/Auction.Contracts/Auction.Contracts.csproj src/Auction.Contracts/
COPY src/Auction.Infrastructure/Auction.Infrastructure.csproj src/Auction.Infrastructure/
RUN dotnet restore src/Audit.Worker/Audit.Worker.csproj

COPY src/Audit.Worker/ src/Audit.Worker/
COPY src/Auction.Contracts/ src/Auction.Contracts/
COPY src/Auction.Infrastructure/ src/Auction.Infrastructure/
RUN dotnet publish src/Audit.Worker/Audit.Worker.csproj --configuration Release --output /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Audit.Worker.dll"]
