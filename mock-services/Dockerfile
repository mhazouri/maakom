# syntax=docker/dockerfile:1
# MA'AKOM integration simulator (simulated external systems). Build context = repository root.
FROM mcr.microsoft.com/dotnet/sdk:10.0.302-noble AS build
WORKDIR /src
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
COPY backend/global.json backend/Directory.Build.props backend/Directory.Packages.props backend/
COPY backend/integrations/Maakom.Integrations.Abstractions/ backend/integrations/Maakom.Integrations.Abstractions/
COPY mock-services/Maakom.MockServices/ mock-services/Maakom.MockServices/
RUN --mount=type=cache,id=maakom-nuget,target=/root/.nuget/packages \
    dotnet publish mock-services/Maakom.MockServices/Maakom.MockServices.csproj -c Release -o /out /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
ENV ASPNETCORE_URLS=http://+:8090 TZ=UTC
WORKDIR /app
COPY --from=build /out .
USER app
EXPOSE 8090
HEALTHCHECK --interval=10s --timeout=5s --start-period=20s --retries=10 CMD curl -fsS http://localhost:8090/health || exit 1
ENTRYPOINT ["dotnet", "Maakom.MockServices.dll"]
