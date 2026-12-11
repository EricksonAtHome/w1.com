# syntax=docker/dockerfile:1
# Arabic Diraco API — multi-stage production image
# Publish as: ericksonholding/arabicdiraco-api:latest
#
# Configuration is injected at runtime via environment variables.
# Do not bake secrets, API keys, or credentials into this file.

# ---------------------------------------------------------------------------
# Stage 1: Restore & publish (SDK)
# ---------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:9.0-alpine AS build
WORKDIR /src

# Copy project files first so restore is cached unless package refs change
COPY src/ArabicDiraco.Domain/ArabicDiraco.Domain.csproj src/ArabicDiraco.Domain/
COPY src/ArabicDiraco.Application/ArabicDiraco.Application.csproj src/ArabicDiraco.Application/
COPY src/ArabicDiraco.Infrastructure/ArabicDiraco.Infrastructure.csproj src/ArabicDiraco.Infrastructure/
COPY src/ArabicDiraco.Api/ArabicDiraco.Api.csproj src/ArabicDiraco.Api/

RUN dotnet restore src/ArabicDiraco.Api/ArabicDiraco.Api.csproj

COPY src/ src/

RUN dotnet publish src/ArabicDiraco.Api/ArabicDiraco.Api.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    /p:UseAppHost=false \
    /p:PublishTrimmed=false

# ---------------------------------------------------------------------------
# Stage 2: Runtime (ASP.NET, non-root)
# ---------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:9.0-alpine AS runtime

# ICU: culture-aware formatting (Npgsql / dates). wget: HEALTHCHECK.
RUN apk add --no-cache \
        icu-libs \
        icu-data-full \
        tzdata \
        wget

WORKDIR /app

ENV ASPNETCORE_URLS=http://+:5000 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_EnableDiagnostics=0 \
    DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false \
    TZ=UTC

ARG BUILD_VERSION=latest
LABEL org.opencontainers.image.title="Arabic Diraco API" \
      org.opencontainers.image.description="Arabic Diraco digital publishing and audio platform API" \
      org.opencontainers.image.version="${BUILD_VERSION}"

EXPOSE 5000

RUN mkdir -p /app/uploads/media /app/uploads/temp /app/logs /app/App_Data \
    && chown -R app:app /app

COPY --from=build --chown=app:app /app/publish .

USER app

HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
    CMD wget -q -T 3 -O /dev/null http://127.0.0.1:5000/health/live || exit 1

ENTRYPOINT ["dotnet", "ArabicDiraco.Api.dll"]
