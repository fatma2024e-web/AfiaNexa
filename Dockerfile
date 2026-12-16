# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY ["MediLink.csproj", "./"]
RUN dotnet restore "MediLink.csproj"

COPY . .
RUN dotnet publish "MediLink.csproj" -c "$BUILD_CONFIGURATION" -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Clear default ASPNETCORE_HTTP_PORTS=8080 so Render's dynamic PORT controls Kestrel cleanly
ENV ASPNETCORE_HTTP_PORTS="" \
    ASPNETCORE_ENVIRONMENT=Production

COPY --from=build /app/publish .
RUN chown -R ${APP_UID:-app}:${APP_UID:-app} /app

USER $APP_UID
EXPOSE 8080

ENTRYPOINT ["sh", "-c", "export ASPNETCORE_URLS=\"http://0.0.0.0:${PORT:-8080}\"; exec dotnet MediLink.dll"]
