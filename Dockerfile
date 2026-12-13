# syntax=docker/dockerfile:1

# Both images are pinned by version and digest, so a rebuild gets the same toolchain and runtime until someone bumps
# them on purpose. global.json is not copied in: the SDK the image carries is the one it builds with.
FROM mcr.microsoft.com/dotnet/sdk:10.0.404@sha256:046c6df62a10abcd536338aeefa0aba0faa63d028f35250e50ef62feb2a034db AS build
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

FROM mcr.microsoft.com/dotnet/aspnet:10.0.15@sha256:8f53668f73aeeaa7a97b2306c11c982889bbb9e2f30f2054e791ebc42658aa1c AS final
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
