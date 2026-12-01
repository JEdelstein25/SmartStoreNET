<#
.SYNOPSIS
Records HTTP responses of a shop running on the reference database, as a baseline to
compare the legacy app with the new app on the same data.

.DESCRIPTION
Requests storefront pages anonymously, then signs in as a synthetic customer, fills a cart
and walks the checkout steps, then signs in as the admin for the admin lists and grids, and
finally reads the Web API (signed with the admin's HMAC keys). Each response is saved under
OutDir as NNN-name.body with its status and selected headers in index.json. Redirects are
recorded, not followed. The script only needs a base URL, so it runs against either app;
values that change on every run (timestamps, tokens, IDs of new rows) are left for the
comparison to ignore.

Runs in PowerShell 7 on Windows or Linux.
#>
param(
    [Parameter(Mandatory)] [string] $BaseUrl,
    [Parameter(Mandatory)] [string] $OutDir,
    # SEO slugs and IDs of sample entities; the workflow reads them from the database.
    [Parameter(Mandatory)] [string] $ProductSlug,
    [Parameter(Mandatory)] [int] $ProductId,
    [Parameter(Mandatory)] [string] $CategorySlug,
    [string] $EnvFile = (Join-Path $PSScriptRoot 'reference-shop.env')
)

$ErrorActionPreference = 'Stop'
$BaseUrl = $BaseUrl.TrimEnd('/')

# Fixed sign-ins of the reference shop.
$cfg = @{}
Get-Content $EnvFile | Where-Object { $_ -match '^\s*([A-Z_]+)=(.*)$' } | ForEach-Object {
    $null = $_ -match '^\s*([A-Z_]+)=(.*)$'; $cfg[$Matches[1]] = $Matches[2]
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$script:index = [System.Collections.Generic.List[object]]::new()
$script:n = 0
$keepHeaders = 'Content-Type', 'Location', 'Cache-Control', 'Content-Disposition',
    'SmartStore-Net-Api-HmacResultId', 'SmartStore-Net-Api-HmacResultDesc', 'SmartStore-Net-Api-MaxTop'

function Save-Response([string] $name, [string] $method, [string] $path, $resp, [string] $session) {
    $script:n++
    $file = '{0:D3}-{1}.body' -f $script:n, $name
    [System.IO.File]::WriteAllBytes((Join-Path $OutDir $file), $resp.Bytes)
    $headers = [ordered]@{}
    foreach ($h in $keepHeaders) {
        if ($resp.Headers.ContainsKey($h)) { $headers[$h] = ($resp.Headers[$h] -join ', ') }
    }
    $script:index.Add([ordered]@{
        name = $name; session = $session; method = $method; path = $path
        status = [int]$resp.StatusCode; headers = $headers; body = $file
    })
    Write-Host ('{0,3} {1,-4} {2} -> {3}' -f $script:n, $method, $path, [int]$resp.StatusCode)
}

# A cookie session that does not follow redirects. HttpClient, because Invoke-WebRequest
# -MaximumRedirection 0 throws on a 302 instead of returning it.
function New-ShopSession {
    $handler = [System.Net.Http.HttpClientHandler]::new()
    $handler.AllowAutoRedirect = $false
    $handler.UseCookies = $true
    $handler.CookieContainer = [System.Net.CookieContainer]::new()
    $client = [System.Net.Http.HttpClient]::new($handler)
    $client.Timeout = [TimeSpan]::FromSeconds(300)
    $client
}

function Invoke-Shop([string] $method, [string] $path, $session, $form = $null, $headers = @{}) {
    for ($attempt = 1; ; $attempt++) {
        $req = [System.Net.Http.HttpRequestMessage]::new([System.Net.Http.HttpMethod]::new($method), "$BaseUrl$path")
        foreach ($k in $headers.Keys) { $null = $req.Headers.TryAddWithoutValidation($k, [string]$headers[$k]) }
        if ($form) {
            $pairs = [System.Collections.Generic.List[System.Collections.Generic.KeyValuePair[string, string]]]::new()
            foreach ($k in $form.Keys) { $pairs.Add([System.Collections.Generic.KeyValuePair[string, string]]::new($k, [string]$form[$k])) }
            $req.Content = [System.Net.Http.FormUrlEncodedContent]::new($pairs)
        }
        try { $resp = $session.SendAsync($req).GetAwaiter().GetResult(); break }
        catch {
            # Only a dropped connection (no response at all) is retried, once; HTTP error statuses are recorded as they are.
            if ($attempt -ge 2) { throw }
            Write-Host "retrying $method $path after: $($_.Exception.InnerException.Message)"
            Start-Sleep -Seconds 2
        }
    }
    $bytes = $resp.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult()
    $h = @{}
    foreach ($x in $resp.Headers) { $h[$x.Key] = $x.Value -join ', ' }
    foreach ($x in $resp.Content.Headers) { $h[$x.Key] = $x.Value -join ', ' }
    [pscustomobject]@{
        StatusCode = [int]$resp.StatusCode; Headers = $h; Bytes = $bytes
        Content = [Text.Encoding]::UTF8.GetString($bytes)
    }
}

function Record([string] $name, [string] $path, $session, [string] $sessionName, [string] $method = 'GET', $form = $null, $headers = @{}) {
    $resp = Invoke-Shop $method $path $session $form $headers
    Save-Response $name $method $path $resp $sessionName
    $resp
}

function Get-Token($resp) {
    if ($resp.Content -match 'name="__RequestVerificationToken" type="hidden" value="([^"]+)"') { return $Matches[1] }
    if ($resp.Content -match 'value="([^"]+)"[^>]*name="__RequestVerificationToken"') { return $Matches[1] }
    $null
}

function Sign-In($session, [string] $email, [string] $password, [string] $sessionName) {
    $page = Invoke-Shop GET '/login' $session
    $form = @{ Email = $email; Username = $email; UsernameOrEmail = $email; Password = $password; RememberMe = 'false' }
    $token = Get-Token $page
    if ($token) { $form['__RequestVerificationToken'] = $token }
    $resp = Record "login-$sessionName" '/login' $session $sessionName POST $form
    if ([int]$resp.StatusCode -ne 302) { throw "Sign-in as $email failed with status $([int]$resp.StatusCode)" }
}

# --- Anonymous storefront -------------------------------------------------------------
$anon = New-ShopSession
Record 'home' '/' $anon 'anonymous' | Out-Null
Record 'category' "/$CategorySlug" $anon 'anonymous' | Out-Null
Record 'product' "/$ProductSlug" $anon 'anonymous' | Out-Null
Record 'search' '/search/?q=shirt' $anon 'anonymous' | Out-Null
Record 'login-page' '/login' $anon 'anonymous' | Out-Null
Record 'register-page' '/register' $anon 'anonymous' | Out-Null
Record 'cart-empty' '/cart' $anon 'anonymous' | Out-Null
Record 'checkout-anonymous' '/checkout' $anon 'anonymous' | Out-Null
Record 'admin-anonymous' '/admin' $anon 'anonymous' | Out-Null
Record 'not-found' '/this-page-does-not-exist' $anon 'anonymous' | Out-Null

# --- Customer: cart and checkout steps ---------------------------------------------------
$customer = New-ShopSession
Sign-In $customer 'customer0001@example.com' $cfg.REFERENCE_CUSTOMER_PASSWORD 'customer'
Record 'customer-info' '/customer/info' $customer 'customer' | Out-Null
Record 'customer-orders' '/customer/orders' $customer 'customer' | Out-Null
Record 'customer-addresses' '/customer/addresses' $customer 'customer' | Out-Null
Record 'cart-add' "/cart/addproductsimple/$ProductId" $customer 'customer' POST @{ shoppingCartTypeId = 1; forceredirection = 'false' } | Out-Null
Record 'cart' '/cart' $customer 'customer' | Out-Null
Record 'checkout' '/checkout' $customer 'customer' | Out-Null
Record 'checkout-billing' '/checkout/billingaddress' $customer 'customer' | Out-Null
Record 'checkout-shipping-address' '/checkout/shippingaddress' $customer 'customer' | Out-Null
Record 'checkout-shipping-method' '/checkout/shippingmethod' $customer 'customer' | Out-Null
Record 'checkout-payment-method' '/checkout/paymentmethod' $customer 'customer' | Out-Null
Record 'checkout-confirm' '/checkout/confirm' $customer 'customer' | Out-Null

# --- Admin: lists and grid data ----------------------------------------------------------
$admin = New-ShopSession
Sign-In $admin $cfg.REFERENCE_ADMIN_EMAIL $cfg.REFERENCE_ADMIN_PASSWORD 'admin'
$grid = @{ page = 1; size = 50; orderBy = '~'; groupBy = '~'; filter = '~' }
Record 'admin-home' '/admin' $admin 'admin' | Out-Null
foreach ($list in @(
        @{ name = 'customers'; page = '/admin/customer/list'; data = '/admin/customer/customerlist' },
        @{ name = 'products'; page = '/admin/product/list'; data = '/admin/product/productlist' },
        @{ name = 'orders'; page = '/admin/order/list'; data = '/admin/order/orderlist' },
        @{ name = 'categories'; page = '/admin/category/list'; data = '/admin/category/list' },
        @{ name = 'manufacturers'; page = '/admin/manufacturer/list'; data = '/admin/manufacturer/list' })) {
    Record "admin-$($list.name)" $list.page $admin 'admin' | Out-Null
    Record "admin-$($list.name)-grid" $list.data $admin 'admin' POST $grid @{ 'X-Requested-With' = 'XMLHttpRequest' } | Out-Null
}
Record 'admin-plugins' '/admin/plugin/list' $admin 'admin' | Out-Null
Record 'admin-tax-rates' '/admin/plugins/configure?systemName=SmartStore.Tax' $admin 'admin' | Out-Null

# --- Web API reads (HMAC signed as the admin) --------------------------------------------
$api = New-ShopSession
$hmac = [System.Security.Cryptography.HMACSHA256]::new([Text.Encoding]::UTF8.GetBytes($cfg.REFERENCE_API_SECRET_KEY))
$publicKey = $cfg.REFERENCE_API_PUBLIC_KEY
foreach ($read in @(
        @{ name = 'api-products'; path = '/odata/v1/Products?$top=5&$orderby=Id' },
        @{ name = 'api-product'; path = "/odata/v1/Products($ProductId)" },
        @{ name = 'api-categories'; path = '/odata/v1/Categories?$top=5&$orderby=Id' },
        @{ name = 'api-customers'; path = '/odata/v1/Customers?$top=5&$orderby=Id&$filter=startswith(Email,''customer'')' },
        @{ name = 'api-orders'; path = '/odata/v1/Orders?$top=5&$orderby=Id&$expand=OrderItems' },
        @{ name = 'api-countries'; path = '/odata/v1/Countries?$top=3&$orderby=Id' },
        @{ name = 'api-unsigned'; path = '/odata/v1/Products?$top=1'; unsigned = $true })) {
    $headers = @{ Accept = 'application/json' }
    if (-not $read.unsigned) {
        # Same message the legacy WebApiAuthenticateAttribute rebuilds: method, content MD5,
        # accept, decoded lower-case URL, timestamp and public key, joined by newlines.
        $timestamp = [DateTime]::UtcNow.ToString('o')
        $message = @('get', '', 'application/json', [Uri]::UnescapeDataString("$BaseUrl$($read.path)").ToLowerInvariant(),
            $timestamp, $publicKey.ToLowerInvariant()) -join "`n"
        $signature = [Convert]::ToBase64String($hmac.ComputeHash([Text.Encoding]::UTF8.GetBytes($message)))
        $headers['Authorization'] = "SmNetHmac1 $signature"
        $headers['SmartStore-Net-Api-PublicKey'] = $publicKey
        $headers['SmartStore-Net-Api-Date'] = $timestamp
        # The API refuses a timestamp equal to the previous request's.
        Start-Sleep -Milliseconds 20
    }
    Record $read.name $read.path $api 'api' GET $null $headers | Out-Null
}

$summary = [ordered]@{
    baseUrl = $BaseUrl; recordedAtUtc = [DateTime]::UtcNow.ToString('o')
    productSlug = $ProductSlug; productId = $ProductId; categorySlug = $CategorySlug
    responses = $script:index
}
$summary | ConvertTo-Json -Depth 6 | Set-Content -Encoding utf8 (Join-Path $OutDir 'index.json')
Write-Host "Recorded $($script:index.Count) responses in $OutDir"
