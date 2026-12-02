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

. (Join-Path $PSScriptRoot 'shop-http.ps1')

# Fixed sign-ins of the reference shop.
$cfg = Read-ReferenceEnv $EnvFile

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

function Record([string] $name, [string] $path, $session, [string] $sessionName, [string] $method = 'GET', $form = $null, $headers = @{}) {
    $resp = Invoke-Shop $method $path $session $form $headers
    Save-Response $name $method $path $resp $sessionName
    $resp
}

function Sign-In($session, [string] $email, [string] $password, [string] $sessionName) {
    $resp = Send-Login $session $email $password
    Save-Response "login-$sessionName" POST '/login' $resp $sessionName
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
Record 'admin-tax-rates' '/admin/plugin/configureprovider?systemName=Tax.CountryStateZip' $admin 'admin' | Out-Null
foreach ($rates in @(
        @{ name = 'tax-rates'; data = '/Plugins/SmartStore.Tax/ByRegion/RatesList' },
        @{ name = 'shipping-by-total-rates'; data = '/Plugins/ShippingByTotal/RatesList' },
        @{ name = 'shipping-by-weight-rates'; data = '/Plugins/ShippingByWeight/RatesList' },
        @{ name = 'google-products'; data = '/Plugins/SmartStore.GoogleMerchantCenter/GoogleProductList' })) {
    Record "admin-$($rates.name)-grid" $rates.data $admin 'admin' POST $grid @{ 'X-Requested-With' = 'XMLHttpRequest' } | Out-Null
}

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
        # Response shapes and query semantics that integrations parse: case of names, counts,
        # dates, null values, @odata annotations, paging and error payloads.
        @{ name = 'api-shape-lowercase-set'; path = '/odata/v1/countries?$top=2&$orderby=Id&$select=Id' },
        @{ name = 'api-shape-lowercase-property'; path = '/odata/v1/Countries?$top=2&$orderby=id&$select=id,twoLetterIsoCode' },
        @{ name = 'api-shape-lowercase-function'; path = '/odata/v1/Countries?$top=2&$orderby=Id&$select=Id&$filter=startswith(TwoLetterIsoCode,''D'')' },
        @{ name = 'api-shape-count'; path = '/odata/v1/Countries?$top=2&$orderby=Id&$select=Id&$count=true' },
        @{ name = 'api-shape-count-segment'; path = '/odata/v1/Countries/$count' },
        @{ name = 'api-shape-inlinecount'; path = '/odata/v1/Countries?$top=2&$orderby=Id&$select=Id&$inlinecount=allpages' },
        @{ name = 'api-shape-nextlink'; path = '/odata/v1/Countries?$orderby=Id&$select=Id' },
        @{ name = 'api-shape-dates'; path = '/odata/v1/Customers?$top=3&$orderby=Id&$select=Id,CreatedOnUtc,LastLoginDateUtc,LastActivityDateUtc&$filter=CreatedOnUtc gt 2000-01-01T00:00:00Z' },
        @{ name = 'api-shape-date-offset'; path = '/odata/v1/Customers?$top=3&$orderby=Id&$select=Id,CreatedOnUtc&$filter=CreatedOnUtc gt 2000-01-01T02:00:00%2B02:00' },
        @{ name = 'api-shape-date-function'; path = '/odata/v1/Customers?$top=3&$orderby=Id&$select=Id,CreatedOnUtc&$filter=year(CreatedOnUtc) ge 2000' },
        @{ name = 'api-shape-nulls'; path = "/odata/v1/Products($ProductId)?`$select=Id,AvailableStartDateTimeUtc,ManufacturerPartNumber,Gtin,CountryOfOriginId" },
        @{ name = 'api-shape-property'; path = "/odata/v1/Products($ProductId)/Sku" },
        @{ name = 'api-shape-metadata-full'; path = "/odata/v1/Products($ProductId)?`$select=Id,Sku&`$format=application/json;odata.metadata=full" },
        @{ name = 'api-shape-metadata-none'; path = '/odata/v1/Countries?$top=2&$orderby=Id&$select=Id&$format=application/json;odata.metadata=none' },
        @{ name = 'api-shape-expand'; path = "/odata/v1/Products($ProductId)?`$select=Id&`$expand=ProductCategories(`$select=Id,CategoryId)" },
        @{ name = 'api-shape-service-document'; path = '/odata/v1/' },
        @{ name = 'api-shape-error-not-found'; path = '/odata/v1/Products(999999999)' },
        @{ name = 'api-shape-error-unknown-property'; path = '/odata/v1/Products?$filter=NoSuchProperty eq 1' },
        @{ name = 'api-shape-error-syntax'; path = '/odata/v1/Products?$filter=Name eq' },
        @{ name = 'api-shape-error-max-top'; path = '/odata/v1/Products?$top=100000' },
        @{ name = 'api-shape-error-unknown-set'; path = '/odata/v1/NoSuchSet' },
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
