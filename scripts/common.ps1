# Shared helpers for the MA'AKOM PowerShell scripts (Windows PowerShell 5.1+ / PowerShell 7).
$ErrorActionPreference = 'Stop'
$Script:RepoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $Script:RepoRoot

function Write-Step([string]$Message) { Write-Host "==> $Message" -ForegroundColor Cyan }
function Write-Ok([string]$Message) { Write-Host "  [OK] $Message" -ForegroundColor Green }
function Write-Bad([string]$Message) { Write-Host "  [FAIL] $Message" -ForegroundColor Red }

function Get-EnvValue([string]$Name, [string]$Default = '') {
    $envFile = Join-Path $Script:RepoRoot '.env'
    if (Test-Path $envFile) {
        foreach ($line in Get-Content $envFile) {
            if ($line -match "^\s*$Name\s*=\s*(.*)\s*$") { return $Matches[1].Trim('"') }
        }
    }
    return $Default
}

function Get-BaseUrl { return (Get-EnvValue 'MAAKOM_PUBLIC_URL' 'http://localhost:8080').TrimEnd('/') }

function Assert-Docker {
    try { docker version --format '{{.Server.Version}}' | Out-Null } catch { throw 'Docker is not running. Start Docker Desktop and retry.' }
    docker compose version | Out-Null
}

function New-RandomSecret([int]$Length = 24) {
    $chars = 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789'.ToCharArray()
    $bytes = New-Object byte[] $Length
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    return -join ($bytes | ForEach-Object { $chars[$_ % $chars.Length] })
}

function Wait-Http([string]$Url, [int]$TimeoutSeconds = 300) {
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        try {
            $r = Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 5 -MaximumRedirection 0 -ErrorAction Stop
            if ($r.StatusCode -lt 500) { return $true }
        } catch {
            if ($_.Exception.Response -and [int]$_.Exception.Response.StatusCode -lt 500) { return $true }
        }
        Start-Sleep -Seconds 3
    }
    return $false
}
