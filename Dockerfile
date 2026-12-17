# syntax=docker/dockerfile:1

# Both images are pinned by version and digest, so a rebuild gets the same toolchain and runtime until someone bumps
# them on purpose. global.json is not copied in: the SDK the image carries is the one it builds with.
FROM mcr.microsoft.com/dotnet/sdk:10.0.405@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd AS build
WORKDIR /source

# Restored on their own so the package layer survives a source-only change. Restore cannot evaluate the project
# without the central package versions and the shared build settings.
COPY Directory.Packages.props Directory.Build.shared.props ./
COPY src/Directory.Build.props src/
COPY src/ArturRios.Hermes.WebApi/ArturRios.Hermes.WebApi.csproj src/ArturRios.Hermes.WebApi/
RUN dotnet restore src/ArturRios.Hermes.WebApi/ArturRios.Hermes.WebApi.csproj

COPY src/ src/
RUN dotnet publish src/ArturRios.Hermes.WebApi/ArturRios.Hermes.WebApi.csproj \
        --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16@sha256:e4f02c02f087efd118ac2d279306df7ef2c686945dd9e42e53a5666564830cd7 AS final
WORKDIR /app

# For the container health check alone: the runtime image ships neither curl nor wget.
RUN apt-get update \
    && apt-get install --yes --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app .

USER $APP_UID

# 8080 is the API. 9464 is the Prometheus scrape, answered only on connections that arrive on it, and never published.
ENV ASPNETCORE_HTTP_PORTS=8080;9464
EXPOSE 8080 9464

ENTRYPOINT ["dotnet", "ArturRios.Hermes.WebApi.dll"]
