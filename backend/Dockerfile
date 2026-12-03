# syntax=docker/dockerfile:1
# MA'AKOM backend images (build context = repository root).
#   target "api"      – HTTP API, OpenID Connect server, SignalR hub, background workers (worker container = same image)
#   target "migrator" – EF Core migrations + seed data + demo-only reset

FROM mcr.microsoft.com/dotnet/sdk:10.0.302-noble AS build
WORKDIR /src
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
COPY backend/global.json backend/Directory.Build.props backend/Directory.Packages.props backend/
COPY backend/integrations/Maakom.Integrations.Abstractions/Maakom.Integrations.Abstractions.csproj backend/integrations/Maakom.Integrations.Abstractions/
COPY backend/integrations/Maakom.Integrations.Mock/Maakom.Integrations.Mock.csproj backend/integrations/Maakom.Integrations.Mock/
COPY backend/src/Maakom.Domain.Shared/Maakom.Domain.Shared.csproj backend/src/Maakom.Domain.Shared/
COPY backend/src/Maakom.Domain/Maakom.Domain.csproj backend/src/Maakom.Domain/
COPY backend/src/Maakom.Application.Contracts/Maakom.Application.Contracts.csproj backend/src/Maakom.Application.Contracts/
COPY backend/src/Maakom.Application/Maakom.Application.csproj backend/src/Maakom.Application/
COPY backend/src/Maakom.EntityFrameworkCore/Maakom.EntityFrameworkCore.csproj backend/src/Maakom.EntityFrameworkCore/
COPY backend/src/Maakom.HttpApi.Host/Maakom.HttpApi.Host.csproj backend/src/Maakom.HttpApi.Host/
COPY backend/src/Maakom.DbMigrator/Maakom.DbMigrator.csproj backend/src/Maakom.DbMigrator/
RUN --mount=type=cache,id=maakom-nuget,target=/root/.nuget/packages \
    dotnet restore backend/src/Maakom.HttpApi.Host/Maakom.HttpApi.Host.csproj && \
    dotnet restore backend/src/Maakom.DbMigrator/Maakom.DbMigrator.csproj
COPY backend/ backend/
RUN --mount=type=cache,id=maakom-nuget,target=/root/.nuget/packages \
    dotnet publish backend/src/Maakom.HttpApi.Host/Maakom.HttpApi.Host.csproj -c Release -o /out/api --no-restore /p:UseAppHost=false && \
    dotnet publish backend/src/Maakom.DbMigrator/Maakom.DbMigrator.csproj -c Release -o /out/migrator --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble AS runtime-base
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
ENV ASPNETCORE_URLS=http://+:8080 DOTNET_RUNNING_IN_CONTAINER=true TZ=UTC
WORKDIR /app

FROM runtime-base AS api
COPY --from=build /out/api .
RUN mkdir -p /app/App_Data/keys /app/App_Data/blobs && chown -R app:app /app/App_Data
USER app
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=5s --start-period=40s --retries=12 CMD curl -fsS http://localhost:8080/health/live || exit 1
ENTRYPOINT ["dotnet", "Maakom.HttpApi.Host.dll"]

FROM runtime-base AS migrator
COPY --from=build /out/migrator .
USER app
ENTRYPOINT ["dotnet", "Maakom.DbMigrator.dll"]
CMD ["migrate"]
