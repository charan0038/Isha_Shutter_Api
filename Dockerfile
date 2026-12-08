FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY IshaShutter.Api/IshaShutter.Api.csproj IshaShutter.Api/
RUN dotnet restore IshaShutter.Api/IshaShutter.Api.csproj

COPY IshaShutter.Api/ IshaShutter.Api/
RUN dotnet publish IshaShutter.Api/IshaShutter.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

COPY --from=build /app/publish .
RUN mkdir -p /app/wwwroot/uploads

EXPOSE 8080
ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-8080} dotnet IshaShutter.Api.dll"]
