<#
.SYNOPSIS
Creates a Google Merchant Center export profile in the admin with its default settings, runs it,
and copies the feed it writes to OutFile. Works against the legacy app and the new host alike, so
their feeds for the same database can be diffed (#233).
#>
param(
    [Parameter(Mandatory)] [string] $BaseUrl,
    # The web app's folder. The export writes into App_Data/Tenants/Default/ExportProfiles and its
    # initial public deployment copies the feed to Exchange, after which the profile folder is cleaned.
    [Parameter(Mandatory)] [string] $SiteRoot,
    [Parameter(Mandatory)] [string] $OutFile,
    [string] $EnvFile = (Join-Path $PSScriptRoot 'reference-shop.env'),
    [int] $TimeoutMinutes = 15
)

$ErrorActionPreference = 'Stop'
$BaseUrl = $BaseUrl.TrimEnd('/')
. (Join-Path $PSScriptRoot 'shop-http.ps1')
$cfg = Read-ReferenceEnv $EnvFile

$admin = New-ShopSession
$admin.Jar['CookieConsent'] = 'x'
$r = Send-Login $admin $cfg.REFERENCE_ADMIN_EMAIL $cfg.REFERENCE_ADMIN_PASSWORD
Write-Host "POST /login -> $($r.StatusCode)"
if ($r.StatusCode -ne 302) { throw "Admin sign-in failed with status $($r.StatusCode)" }

$list = Invoke-Shop GET '/admin/export/list' $admin
Write-Host "GET /admin/export/list -> $($list.StatusCode)"
$token = Get-Token $list
if (-not $token) { throw 'No antiforgery token on /admin/export/list' }

$r = Invoke-Shop POST '/admin/export/create' $admin @{ ProviderSystemName = 'Feeds.GoogleMerchantCenterProductXml'; __RequestVerificationToken = $token }
$location = $r.Headers['Location']
Write-Host "POST /admin/export/create -> $($r.StatusCode), Location: $location"
if ($location -notmatch '/edit/(\d+)') { throw "Export profile was not created" }
$id = $Matches[1]

$edit = Invoke-Shop GET "/admin/export/edit/$id" $admin
Write-Host "GET /admin/export/edit/$id -> $($edit.StatusCode)"
$token = Get-Token $edit
$started = Get-Date
$r = Invoke-Shop POST "/admin/export/execute/$id" $admin @{ __RequestVerificationToken = $token } @{ Referer = "$BaseUrl/admin/export/edit/$id" }
Write-Host "POST /admin/export/execute/$id -> $($r.StatusCode)"

$folders = @((Join-Path $SiteRoot 'Exchange'), (Join-Path $SiteRoot 'App_Data/Tenants/Default/ExportProfiles'))
$deadline = $started.AddMinutes($TimeoutMinutes)
while ((Get-Date) -lt $deadline) {
    Start-Sleep -Seconds 5
    $file = Get-ChildItem -Recurse -File $folders -Include *.xml -ErrorAction SilentlyContinue |
        Where-Object { $_.LastWriteTime -ge $started.AddSeconds(-5) } | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    # The exporter writes into a temp folder and moves the finished file; wait until the size settles.
    if ($file) {
        $size = $file.Length; Start-Sleep -Seconds 5; $file.Refresh()
        if ($file.Length -eq $size -and $size -gt 0) {
            Copy-Item $file.FullName $OutFile
            Write-Host "Feed $($file.FullName) ($size bytes) copied to $OutFile"
            Get-ChildItem -Recurse -File $folders -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "  $($_.FullName) $($_.Length)" }
            exit 0
        }
    }
}
Get-ChildItem -Recurse $folders -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "  $($_.FullName)" }
throw "No feed appeared under $($folders -join ', ') within $TimeoutMinutes minutes"
