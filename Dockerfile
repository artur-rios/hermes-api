# syntax=docker/dockerfile:1

# Both images are pinned by version and digest, so a rebuild gets the same toolchain and runtime until someone bumps
# them on purpose. global.json is not copied in: the SDK the image carries is the one it builds with.
FROM mcr.microsoft.com/dotnet/sdk:10.0.405@sha256:20ea3ff66cb468380b277c332b64cf816a385e44179a11f43fbd9385de4b0f60 AS build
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

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16@sha256:482bca7e7729e4a3231f67968b91a9ae167943e8d9f1c9b3e8f4ec0216c3afeb AS final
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
