# syntax=docker/dockerfile:1
# APEC Shield API image (backend prompt 09 §2). Build context: apec-shield-backend/
#   docker build -f src/ApecShield.Api/Dockerfile -t apec-shield-api .                    (API, default target)
#   docker build -f src/ApecShield.Api/Dockerfile --target migrator -t apec-shield-migrator .
# No secret is ever passed as a build argument or copied into a layer: everything comes from the environment at run
# time. Release builds have DebugType=none, and the publish step fails on *.pdb / *.map files.

ARG SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:10.0
# "-extra" = chiseled (no shell, no package manager, non-root) plus ICU and tzdata, needed for kk/ru collation,
# formatting and the Asia/Almaty college time zone.
ARG RUNTIME_IMAGE=mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra

# ---------------------------------------------------------------------------------------------------------------
FROM ${SDK_IMAGE} AS build
WORKDIR /src
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

# Project files and lock files first: the restore layer is cached until a dependency changes.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/ApecShield.Domain/ApecShield.Domain.csproj src/ApecShield.Domain/packages.lock.json src/ApecShield.Domain/
COPY src/ApecShield.Application/ApecShield.Application.csproj src/ApecShield.Application/packages.lock.json src/ApecShield.Application/
COPY src/ApecShield.Infrastructure/ApecShield.Infrastructure.csproj src/ApecShield.Infrastructure/packages.lock.json src/ApecShield.Infrastructure/
COPY src/ApecShield.Api/ApecShield.Api.csproj src/ApecShield.Api/packages.lock.json src/ApecShield.Api/
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    dotnet restore src/ApecShield.Api/ApecShield.Api.csproj --locked-mode

COPY src/ src/
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    dotnet publish src/ApecShield.Api/ApecShield.Api.csproj -c Release --no-restore -o /app/publish -p:UseAppHost=false \
 && if find /app/publish -name '*.pdb' -o -name '*.map' | grep -q .; then echo "debug symbols or source maps in the publish output"; exit 1; fi \
 && mkdir -p /data/storage /data/keys

# ---------------------------------------------------------------------------------------------------------------
# EF Core migrations bundle (`dotnet ef migrations bundle`), run by the one-shot `migrator` service as apec_migrator.
# The connection comes from APECSHIELD_MIGRATIONS_CONNECTION (ApecShieldDesignTimeDbContextFactory).
FROM build AS migrator-build
COPY .config/dotnet-tools.json .config/
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    dotnet tool restore \
 && dotnet ef migrations bundle --project src/ApecShield.Infrastructure --startup-project src/ApecShield.Api \
      --configuration Release --output /app/efbundle --force

FROM ${RUNTIME_IMAGE} AS migrator
WORKDIR /app
COPY --from=migrator-build /app/efbundle ./efbundle
USER 1654
ENTRYPOINT ["/app/efbundle"]

# ---------------------------------------------------------------------------------------------------------------
FROM ${RUNTIME_IMAGE} AS api
WORKDIR /app
# Application files stay owned by root: the app user (1654, "app") can read but never modify them.
COPY --from=build /app/publish ./
# The only writable paths (mounted as volumes): uploaded files and the Data Protection key ring.
COPY --from=build --chown=1654:1654 /data /data

ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_EnableDiagnostics=0 \
    FileStorage__RootPath=/data/storage \
    DataProtection__KeysPath=/data/keys

USER 1654
EXPOSE 8080
HEALTHCHECK --interval=15s --timeout=5s --start-period=40s --retries=3 \
    CMD ["dotnet", "/app/ApecShield.Api.dll", "--health-check"]
ENTRYPOINT ["dotnet", "/app/ApecShield.Api.dll"]
