FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY reliable-messaging-masstransit.slnx ./
COPY src/ReliableMessaging.Api/ReliableMessaging.Api.csproj src/ReliableMessaging.Api/
RUN dotnet restore src/ReliableMessaging.Api/ReliableMessaging.Api.csproj
COPY src/ReliableMessaging.Api/ src/ReliableMessaging.Api/
RUN dotnet publish src/ReliableMessaging.Api/ReliableMessaging.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
EXPOSE 8080
ENTRYPOINT ["dotnet", "ReliableMessaging.Api.dll"]
