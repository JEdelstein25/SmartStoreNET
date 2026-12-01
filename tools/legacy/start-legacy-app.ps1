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
# The Actions runner ends processes a step started when the step finishes; it finds them by
# this variable, so clear it to keep IIS Express running for the later steps.
$env:RUNNER_TRACKING_ID = ''
$log = Join-Path ($env:RUNNER_TEMP ?? [IO.Path]::GetTempPath()) ("iisexpress-{0:yyyyMMddHHmmss}.log" -f (Get-Date))
Start-Process $iis -ArgumentList "/path:`"$site`"", "/port:$Port", '/clr:v4.0', '/systray:false' `
    -RedirectStandardOutput $log -RedirectStandardError "$log.err" -WindowStyle Hidden
Write-Host "IIS Express serving $site on port $Port, log $log"

# The first request compiles the views and starts the app, which takes minutes.
$deadline = (Get-Date).AddMinutes(15)
while ((Get-Date) -lt $deadline) {
    # curl, because Invoke-WebRequest -MaximumRedirection 0 throws on the app's 302 to /install.
    $code = & curl.exe -s -o NUL -w '%{http_code}' --max-time 600 "http://localhost:$Port/"
    Write-Host "GET / -> $code"
    if ($code -match '^[1-4]\d\d$') { return }
    Start-Sleep -Seconds 10
}
Get-Content $log -ErrorAction SilentlyContinue | Select-Object -Last 50
throw "The app did not answer on port $Port"
