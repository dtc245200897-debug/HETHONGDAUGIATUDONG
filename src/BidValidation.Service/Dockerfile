FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/BidValidation.Service/BidValidation.Service.csproj src/BidValidation.Service/
COPY src/Auction.Contracts/Auction.Contracts.csproj src/Auction.Contracts/
RUN dotnet restore src/BidValidation.Service/BidValidation.Service.csproj

COPY src/BidValidation.Service/ src/BidValidation.Service/
COPY src/Auction.Contracts/ src/Auction.Contracts/
RUN dotnet publish src/BidValidation.Service/BidValidation.Service.csproj --configuration Release --output /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "BidValidation.Service.dll"]
