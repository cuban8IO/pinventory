# syntax=docker/dockerfile:1
# Pinventory – inventory management for electronic components
# Build:  docker build -t pinventory .
# Run:    docker run -d -p 5285:5285 -v pinventory-data:/data ghcr.io/cuban8io/pinventory:latest

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
ARG VERSION=0.0.0-local
WORKDIR /src

COPY src/Pinventory/Pinventory.csproj src/Pinventory/
RUN dotnet restore src/Pinventory/Pinventory.csproj -a $TARGETARCH

COPY CHANGELOG.md ./
COPY src/ src/
RUN dotnet publish src/Pinventory/Pinventory.csproj -c Release -a $TARGETARCH --no-restore \
        -p:Version=$VERSION -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
ARG VERSION=0.0.0-local
LABEL org.opencontainers.image.title="Pinventory" \
      org.opencontainers.image.description="Inventory management for electronic components" \
      org.opencontainers.image.url="https://pinventory.cuban8io.net" \
      org.opencontainers.image.source="https://github.com/cuban8IO/pinventory" \
      org.opencontainers.image.licenses="MIT" \
      org.opencontainers.image.version="$VERSION"

ENV ASPNETCORE_URLS=http://+:5285 \
    ASPNETCORE_ENVIRONMENT=Production \
    Pinventory__DataDirectory=/data \
    PINVENTORY_DEPLOYMENT=docker \
    DOTNET_CLI_TELEMETRY_OPTOUT=1

WORKDIR /app
COPY --from=build /app .
RUN mkdir -p /data && chown -R $APP_UID /data

USER $APP_UID
VOLUME /data
EXPOSE 5285 5286
ENTRYPOINT ["dotnet", "Pinventory.dll"]
