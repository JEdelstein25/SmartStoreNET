<#
.SYNOPSIS
Starts the legacy web app in IIS Express in the background and waits until it answers,
or stops it with -Stop. Used by .github/workflows/legacy-reference.yml on Windows.
#>
param(
    [string] $SitePath,
    [int] $Port = 8080,
    [switch] $Stop
)

$ErrorActionPreference = 'Stop'

Get-Process iisexpress -ErrorAction SilentlyContinue | Stop-Process -Force
if ($Stop) {
    Start-Sleep -Seconds 2
    Write-Host 'IIS Express stopped'
    return
}

$iis = "${env:ProgramFiles}\IIS Express\iisexpress.exe"
$site = (Resolve-Path $SitePath).Path
$log = Join-Path ($env:RUNNER_TEMP ?? [IO.Path]::GetTempPath()) ("iisexpress-{0:yyyyMMddHHmmss}.log" -f (Get-Date))
Start-Process $iis -ArgumentList "/path:`"$site`"", "/port:$Port", '/clr:v4.0', '/systray:false' `
    -RedirectStandardOutput $log -RedirectStandardError "$log.err" -WindowStyle Hidden
Write-Host "IIS Express serving $site on port $Port, log $log"

# The first request compiles the views and starts the app, which takes minutes.
$deadline = (Get-Date).AddMinutes(15)
while ((Get-Date) -lt $deadline) {
    try {
        $r = Invoke-WebRequest "http://localhost:$Port/" -MaximumRedirection 0 -SkipHttpErrorCheck -TimeoutSec 600
        Write-Host "GET / -> $([int]$r.StatusCode)"
        if ([int]$r.StatusCode -lt 500) { return }
        $r.Content | Select-Object -First 1 | ForEach-Object { $_.Substring(0, [Math]::Min(2000, $_.Length)) }
    } catch {
        Write-Host "waiting: $($_.Exception.Message)"
    }
    Start-Sleep -Seconds 10
}
Get-Content $log -ErrorAction SilentlyContinue | Select-Object -Last 50
throw "The app did not answer on port $Port"
