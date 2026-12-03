<#
.SYNOPSIS  Verifies containers and public endpoints of the MA'AKOM stack. Exit code 0 = healthy.
#>
. "$PSScriptRoot/common.ps1"
$base = Get-BaseUrl
$failed = 0

Write-Step 'Containers'
$expected = 'postgres', 'redis', 'minio', 'api', 'worker', 'mock-services', 'portal', 'citizen', 'proxy'
$ps = docker compose ps --format '{{.Service}}|{{.State}}|{{.Health}}' 2>$null
foreach ($svc in $expected) {
    $line = $ps | Where-Object { $_ -like "$svc|*" } | Select-Object -First 1
    if ($line -and $line -match '\|running\|(healthy|)$') { Write-Ok "$svc running $(($line -split '\|')[2])" }
    else { Write-Bad "$svc : $line"; $failed++ }
}
$migrator = docker compose ps -a --format '{{.Service}}|{{.State}}|{{.ExitCode}}' 2>$null | Where-Object { $_ -like 'migrator|*' }
if ($migrator -match '\|exited\|0$') { Write-Ok 'migrator completed (migrations + seed)' } else { Write-Bad "migrator: $migrator"; $failed++ }

Write-Step 'Endpoints'
$checks = @(
    @{ Name = 'Landing page'; Url = "$base/"; Expect = 200 },
    @{ Name = 'API readiness (db, redis, object storage)'; Url = "$base/health/ready"; Expect = 200 },
    @{ Name = 'OpenID discovery'; Url = "$base/.well-known/openid-configuration"; Expect = 200 },
    @{ Name = 'Swagger UI'; Url = "$base/swagger/index.html"; Expect = 200 },
    @{ Name = 'Portal (Angular)'; Url = "$base/portal/"; Expect = 200 },
    @{ Name = 'Citizen app (Flutter Web)'; Url = "$base/citizen/"; Expect = 200 },
    @{ Name = 'Simulator route'; Url = "$base/simulator"; Expect = 302 },
    @{ Name = 'API rejects anonymous calls'; Url = "$base/api/app/case"; Expect = 401 }
)
foreach ($c in $checks) {
    $code = 0
    try { $code = (Invoke-WebRequest -Uri $c.Url -UseBasicParsing -TimeoutSec 15 -MaximumRedirection 0 -ErrorAction Stop).StatusCode }
    catch { if ($_.Exception.Response) { $code = [int]$_.Exception.Response.StatusCode } }
    if ($code -eq $c.Expect) { Write-Ok "$($c.Name) ($code)" } else { Write-Bad "$($c.Name): expected $($c.Expect), got $code ($($c.Url))"; $failed++ }
}

if ($failed -gt 0) { Write-Host "`n$failed check(s) failed." -ForegroundColor Red; exit 1 }
Write-Host "`nAll health checks passed." -ForegroundColor Green
exit 0
