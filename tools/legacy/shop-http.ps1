# HTTP helpers shared by the scripts in tools/legacy/ that drive a running shop.
# Dot-source it; the caller defines $BaseUrl. Runs in PowerShell 7 on Windows or Linux.

# Reads tools/legacy/reference-shop.env into a hashtable.
function Read-ReferenceEnv([string] $path) {
    $cfg = @{}
    foreach ($line in Get-Content $path) {
        if ($line -match '^\s*([A-Z_]+)=(.*)$') { $cfg[$Matches[1]] = $Matches[2] }
    }
    $cfg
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
    $client | Add-Member -NotePropertyName Cookies -NotePropertyValue $handler.CookieContainer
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
            # Only a dropped connection (no response at all) is retried, once; HTTP error statuses are returned as they are.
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

function Get-Token($resp) {
    if ($resp.Content -match 'name="__RequestVerificationToken" type="hidden" value="([^"]+)"') { return $Matches[1] }
    if ($resp.Content -match 'value="([^"]+)"[^>]*name="__RequestVerificationToken"') { return $Matches[1] }
    $null
}

# Posts the login form; returns the response, which is a 302 on success.
function Send-Login($session, [string] $email, [string] $password) {
    $page = Invoke-Shop GET '/login' $session
    $form = @{ Email = $email; Username = $email; UsernameOrEmail = $email; Password = $password; RememberMe = 'false' }
    $token = Get-Token $page
    if ($token) { $form['__RequestVerificationToken'] = $token }
    Invoke-Shop POST '/login' $session $form
}

# Waits until the shop answers below 500, such as after an app restart.
function Wait-Shop([int] $minutes = 10) {
    $session = New-ShopSession
    $deadline = (Get-Date).AddMinutes($minutes)
    while ((Get-Date) -lt $deadline) {
        try { $r = Invoke-Shop GET '/' $session; if ($r.StatusCode -lt 500) { return } } catch { }
        Start-Sleep -Seconds 5
    }
    throw "The shop at $BaseUrl did not answer within $minutes minutes"
}
