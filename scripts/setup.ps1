<#
.SYNOPSIS  Prepares the MA'AKOM evaluation environment: checks prerequisites and generates local secrets in .env.
.EXAMPLE   powershell -ExecutionPolicy Bypass -File scripts/setup.ps1
#>
param([switch]$Force)
. "$PSScriptRoot/common.ps1"

Write-Step 'Checking prerequisites'
Assert-Docker
Write-Ok ("Docker " + (docker version --format '{{.Server.Version}}'))
Write-Ok ((docker compose version) -join ' ')

$envFile = Join-Path $RepoRoot '.env'
if ((Test-Path $envFile) -and -not $Force) {
    Write-Ok '.env already exists (use -Force to regenerate secrets; this invalidates existing data volumes)'
} else {
    Write-Step 'Generating local secrets in .env'
    $demoPassword = 'Mk-' + (New-RandomSecret 10) + '!9a'
    $content = Get-Content (Join-Path $RepoRoot '.env.example') | ForEach-Object {
        switch -Regex ($_) {
            '^MAAKOM_DEMO_PASSWORD=' { "MAAKOM_DEMO_PASSWORD=$demoPassword"; break }
            '^POSTGRES_PASSWORD=' { "POSTGRES_PASSWORD=$(New-RandomSecret 28)"; break }
            '^REDIS_PASSWORD=' { "REDIS_PASSWORD=$(New-RandomSecret 28)"; break }
            '^MINIO_ROOT_PASSWORD=' { "MINIO_ROOT_PASSWORD=$(New-RandomSecret 28)"; break }
            '^MAAKOM_WEBHOOK_SECRET=' { "MAAKOM_WEBHOOK_SECRET=$(New-RandomSecret 40)"; break }
            '^MOCK_SERVICES_API_KEY=' { "MOCK_SERVICES_API_KEY=$(New-RandomSecret 32)"; break }
            '^MAAKOM_CERT_PASSPHRASE=' { "MAAKOM_CERT_PASSPHRASE=$(New-RandomSecret 32)"; break }
            '^MAAKOM_TEST_CLIENT_SECRET=' { "MAAKOM_TEST_CLIENT_SECRET=$(New-RandomSecret 32)"; break }
            default { $_ }
        }
    }
    Set-Content -Path $envFile -Value $content -Encoding ascii
    Write-Ok ".env created. Demo password for all accounts: $demoPassword"
    Write-Host '     (also shown on the evaluation landing page http://localhost:8080 in demo mode)'
}

Write-Step 'Next step'
Write-Host '  powershell -ExecutionPolicy Bypass -File scripts/start.ps1'
