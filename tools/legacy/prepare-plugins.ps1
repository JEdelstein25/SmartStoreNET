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

# Signs in as the admin and opens an admin page. Right after a start, the app grants role
# permissions in a startup task, so the admin may still be refused for a while; retry then.
function Open-AdminPage([string] $path) {
    for ($try = 1; $try -le 4; $try++) {
        $session = Connect-Admin
        $page = Get-Page $path $session
        # The admin page carries an antiforgery token; the login page it redirects to does not.
        if (Get-Token $page) { return @($session, $page) }
        Write-Host "  refused (attempt $try), retrying in 15 seconds"
        Start-Sleep -Seconds 15
    }
    throw "The admin was not let into $path"
}

# Install the Web API plugin; the app restarts afterwards.
$admin, $list = Open-AdminPage '/admin/plugin/list'
$token = Get-Token $list
if (-not $token) { throw "No antiforgery token on /admin/plugin/list (status $($list.StatusCode))" }
$r = Invoke-Shop POST '/admin/plugin/executetasks' $admin @{ pluginsToInstall = 'SmartStore.WebApi'; __RequestVerificationToken = $token }
Write-Host "POST /admin/plugin/executetasks (install SmartStore.WebApi) -> $($r.StatusCode)"
if ($r.StatusCode -ne 302) { throw 'Installing the Web API plugin failed' }
Start-Sleep -Seconds 5
Wait-Shop

# Open the plugin lists, which creates the plugin tables.
$admin = Connect-Admin
$grid = @{ page = 1; size = 10; orderBy = '~'; groupBy = '~'; filter = '~' }
foreach ($path in '/Plugins/SmartStore.Tax/ByRegion/RatesList', '/Plugins/ShippingByTotal/RatesList',
    '/Plugins/ShippingByWeight/RatesList', '/Plugins/SmartStore.GoogleMerchantCenter/GoogleProductList') {
    $r = Invoke-Shop POST $path $admin $grid @{ 'X-Requested-With' = 'XMLHttpRequest' }
    Write-Host "POST $path -> $($r.StatusCode)"
    if ($r.StatusCode -ne 200) { throw "Opening $path failed: $($r.Content.Substring(0, [Math]::Min(1000, $r.Content.Length)))" }
}
