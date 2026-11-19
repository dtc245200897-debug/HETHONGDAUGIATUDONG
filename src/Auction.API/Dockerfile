FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/Auction.API/Auction.API.csproj src/Auction.API/
COPY src/Auction.Contracts/Auction.Contracts.csproj src/Auction.Contracts/
COPY src/Auction.Infrastructure/Auction.Infrastructure.csproj src/Auction.Infrastructure/
RUN dotnet restore src/Auction.API/Auction.API.csproj

COPY src/Auction.API/ src/Auction.API/
COPY src/Auction.Contracts/ src/Auction.Contracts/
COPY src/Auction.Infrastructure/ src/Auction.Infrastructure/
RUN dotnet publish src/Auction.API/Auction.API.csproj --configuration Release --output /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Auction.API.dll"]
