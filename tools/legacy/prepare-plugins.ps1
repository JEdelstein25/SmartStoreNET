<#
.SYNOPSIS
Finishes the plugin setup of a freshly installed legacy shop, the way a shop owner would in
the admin: installs the Web API plugin (the installer skips it, see sm:PluginsIgnoredDuringInstallation
in Web.config) and opens the lists of the plugins that own tables (Tax, Shipping,
ShippingByWeight, GoogleMerchantCenter). Those plugins create their tables on first use of
their data context, not on install, so tools/legacy/generate-reference-data.sql needs this first.
#>
param(
    [Parameter(Mandatory)] [string] $BaseUrl,
    [string] $EnvFile = (Join-Path $PSScriptRoot 'reference-shop.env')
)

$ErrorActionPreference = 'Stop'
$BaseUrl = $BaseUrl.TrimEnd('/')
. (Join-Path $PSScriptRoot 'shop-http.ps1')
$cfg = Read-ReferenceEnv $EnvFile

function Connect-Admin {
    $session = New-ShopSession
    $r = Send-Login $session $cfg.REFERENCE_ADMIN_EMAIL $cfg.REFERENCE_ADMIN_PASSWORD
    $cookies = $session.Jar.Keys -join ', '
    Write-Host "POST /login -> $($r.StatusCode), Location: $($r.Headers['Location']), cookies: $cookies"
    if ($r.StatusCode -ne 302) { throw "Admin sign-in failed with status $($r.StatusCode)" }
    $session
}

# GET that follows redirects and logs each one.
function Get-Page([string] $path, $session) {
    for ($hop = 0; $hop -lt 5; $hop++) {
        $r = Invoke-Shop GET $path $session
        Write-Host "GET $path -> $($r.StatusCode)"
        if ($r.StatusCode -notin 301, 302, 303, 307) { return $r }
        $location = $r.Headers['Location']
        Write-Host "  redirected to $location"
        $path = if ($location -match '^https?://[^/]+(/.*)$') { $Matches[1] } else { $location }
    }
    throw "Too many redirects from $path"
}

# Install the Web API plugin; the app restarts afterwards.
$admin = Connect-Admin
$list = Get-Page '/admin/plugin/list' $admin
$token = Get-Token $list
if (-not $token) { throw "No antiforgery token on /admin/plugin/list (status $($list.StatusCode))" }
# ExecuteTasks matches system names case-sensitively, and the plugin's descriptor spells it
# Smartstore.WebApi. It redirects to the list whether or not it installed anything, so check
# afterwards that the API answers instead of the shop's 404 page.
$r = Invoke-Shop POST '/admin/plugin/executetasks' $admin @{ pluginsToInstall = 'Smartstore.WebApi'; __RequestVerificationToken = $token }
Write-Host "POST /admin/plugin/executetasks (install Smartstore.WebApi) -> $($r.StatusCode)"
if ($r.StatusCode -ne 302) { throw 'Installing the Web API plugin failed' }
Start-Sleep -Seconds 5
Wait-Shop
$api = Invoke-Shop GET '/odata/v1/Products?$top=1' (New-ShopSession) $null @{ Accept = 'application/json' }
Write-Host "GET /odata/v1/Products (unsigned) -> $($api.StatusCode)"
if ($api.StatusCode -eq 404) { throw 'The Web API plugin is not installed: /odata/v1 answers 404' }

# Open the plugin lists, which creates the plugin tables.
$admin = Connect-Admin
$grid = @{ page = 1; size = 10; orderBy = '~'; groupBy = '~'; filter = '~' }
foreach ($path in '/Plugins/SmartStore.Tax/ByRegion/RatesList', '/Plugins/ShippingByTotal/RatesList',
    '/Plugins/ShippingByWeight/RatesList', '/Plugins/SmartStore.GoogleMerchantCenter/GoogleProductList') {
    $r = Invoke-Shop POST $path $admin $grid @{ 'X-Requested-With' = 'XMLHttpRequest' }
    Write-Host "POST $path -> $($r.StatusCode)"
    if ($r.StatusCode -ne 200) { throw "Opening $path failed: $($r.Content.Substring(0, [Math]::Min(1000, $r.Content.Length)))" }
}
