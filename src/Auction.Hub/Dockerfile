FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/Auction.Hub/Auction.Hub.csproj src/Auction.Hub/
COPY src/Auction.Contracts/Auction.Contracts.csproj src/Auction.Contracts/
RUN dotnet restore src/Auction.Hub/Auction.Hub.csproj

COPY src/Auction.Hub/ src/Auction.Hub/
COPY src/Auction.Contracts/ src/Auction.Contracts/
RUN dotnet publish src/Auction.Hub/Auction.Hub.csproj --configuration Release --output /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Auction.Hub.dll"]
