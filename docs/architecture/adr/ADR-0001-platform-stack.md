# ADR-0001 – Platform stack: .NET 10 LTS + ABP 10.7.1

**Status:** Accepted · **Date:** 2026-12-03

## Context
The brief mandates ASP.NET Core + ABP Framework, EF Core, PostgreSQL, OpenIddict, with pinned compatible versions and no commercial
licences. The build machine has .NET SDK 10.0.x only. ABP 11.0.1 targets net10/net11 but depends on Npgsql/EF Core 11 (requires .NET 11).

## Decision
Use **.NET 10 (LTS)** with **ABP 10.7.1**, EF Core 10.0.15, Npgsql 10.0.4. Use only open-source ABP modules
(Identity, OpenIddict, PermissionManagement, SettingManagement, AuditLogging, BackgroundJobs, BlobStoring.Minio, Caching.Redis,
DistributedLocking, SignalR, Swashbuckle). No ABP Commercial, no LeptonX/ABP Angular UI packages. Versions are pinned centrally in
`backend/Directory.Packages.props`; the SDK is pinned in `backend/global.json`.

## Consequences
+ LTS support window; consistent dependency graph; reproducible builds.
− ABP's MVC theme is not used, so the sign-in page and landing page are custom Razor pages (`_ViewStart` overrides) and the ABP
  MVC client-library check is disabled.
