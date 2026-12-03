<#
.SYNOPSIS  Backs up the PostgreSQL database and the object-storage volume into ./backups (local demo backup).
#>
. "$PSScriptRoot/common.ps1"
Assert-Docker
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$dir = Join-Path $RepoRoot 'backups'
New-Item -ItemType Directory -Force $dir | Out-Null

Write-Step 'Database dump'
$dump = Join-Path $dir "maakom-db-$stamp.sql"
docker compose exec -T postgres pg_dump -U maakom -d maakom --no-owner | Set-Content -Path $dump -Encoding utf8
if ($LASTEXITCODE -ne 0) { Write-Bad 'pg_dump failed'; exit 1 }
Write-Ok $dump

Write-Step 'Object storage (documents)'
docker run --rm -v maakom_miniodata:/data:ro -v "${dir}:/backup" alpine:latest tar czf "/backup/maakom-objects-$stamp.tar.gz" -C /data .
if ($LASTEXITCODE -ne 0) { Write-Bad 'object storage backup failed'; exit 1 }
Write-Ok (Join-Path $dir "maakom-objects-$stamp.tar.gz")
Write-Host 'Restore: psql < dump into an empty database; untar the archive into the minio volume.'
