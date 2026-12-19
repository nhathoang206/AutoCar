param(
    [string]$Api = 'http://localhost:5180',
    [string]$VerifyApi = '',
    [string]$Code = 'SUPABASE-DEMO-01',
    [int]$CarModelId = 0,
    [string]$ImagePath = '',
    [PSCredential]$Credential,
    [switch]$VerifyOnly
)
$ErrorActionPreference = 'Stop'
$Api = $Api.TrimEnd('/')
if (-not $VerifyApi) { $VerifyApi = $Api }
$VerifyApi = $VerifyApi.TrimEnd('/')

function Request-Json([string]$Base, [string]$Method, [string]$Path, $Body = $null, [string]$Token = '') {
    $request = @{ Uri = "$Base$Path"; Method = $Method; UseBasicParsing = $true; TimeoutSec = 60 }
    if ($Token) { $request.Headers = @{ Authorization = "Bearer $Token" } }
    if ($null -ne $Body) {
        $request.Body = [Text.Encoding]::UTF8.GetBytes((ConvertTo-Json $Body -Depth 10))
        $request.ContentType = 'application/json; charset=utf-8'
    }
    try { $response = Invoke-WebRequest @request }
    catch {
        $failure = $_
        $status = if ($failure.Exception.Response) { [int]$failure.Exception.Response.StatusCode } else { 'unavailable' }
        $detail = ''
        $errorBody = $failure.ErrorDetails.Message
        if (-not $errorBody -and $failure.Exception.Response -and $failure.Exception.Response.PSObject.Methods['GetResponseStream']) {
            $reader = [IO.StreamReader]::new($failure.Exception.Response.GetResponseStream())
            try { $errorBody = $reader.ReadToEnd() } finally { $reader.Dispose() }
        }
        if ($errorBody) {
            try {
                $problem = ConvertFrom-Json $errorBody
                $detail = $problem.title
                if ($problem.errors) { $detail += ' ' + (ConvertTo-Json $problem.errors -Compress -Depth 5) }
            } catch { $detail = 'See API health and server diagnostics.' }
        }
        throw "$Method $Path failed (HTTP $status). $detail"
    }
    if ($response.Content) { return ConvertFrom-Json $response.Content }
}

foreach ($base in @($Api, $VerifyApi) | Select-Object -Unique) {
    $health = Request-Json $base GET '/health/database'
    if ($health.provider -ne 'PostgreSQL' -or $health.status -ne 'connected') {
        throw "API $base must be connected to PostgreSQL before this demo."
    }
}
$query = '/api/cars?search=' + [Uri]::EscapeDataString($Code) + '&pageSize=100'
$existing = Request-Json $Api GET $query
$car = @($existing.items | Where-Object { $_.code -eq $Code }) | Select-Object -First 1
if (-not $car -and $VerifyOnly) { throw "Sample $Code was not found. Create it on the first computer first." }
if (-not $car) {
    if (-not $Credential) { $Credential = Get-Credential -UserName 'admin' -Message 'Enter the existing AutoCar Admin account' }
    if (-not $Credential) { throw 'An Admin account is required.' }
    $session = $null
    try {
        $session = Request-Json $Api POST '/api/auth/login' @{ email = $Credential.UserName; password = $Credential.GetNetworkCredential().Password }
        if ($session.user.roles -notcontains 'Admin') { throw 'This account does not have the Admin role.' }
        $models = Request-Json $Api GET '/api/car-models'
        $model = if ($CarModelId) { $models | Where-Object { $_.id -eq $CarModelId } | Select-Object -First 1 }
                 else { $models | Where-Object { $_.brand -eq 'Toyota' -and $_.name -eq 'Vios' } | Select-Object -First 1 }
        if (-not $model -and -not $CarModelId) { $model = $models | Select-Object -First 1 }
        if (-not $model) { throw 'No matching car model exists.' }
        $images = @()
        if ($ImagePath) {
            Add-Type -AssemblyName System.Net.Http
            $resolvedImage = (Resolve-Path -LiteralPath $ImagePath).Path
            $mime = switch ([IO.Path]::GetExtension($resolvedImage).ToLowerInvariant()) {
                '.webp' { 'image/webp' } '.png' { 'image/png' } '.jpg' { 'image/jpeg' } '.jpeg' { 'image/jpeg' }
                default { throw 'Use a WebP, PNG or JPEG image.' }
            }
            $handler = [Net.Http.HttpClientHandler]::new()
            $handler.AllowAutoRedirect = $false
            $client = [Net.Http.HttpClient]::new($handler)
            $multipart = [Net.Http.MultipartFormDataContent]::new()
            try {
                $client.DefaultRequestHeaders.Authorization = [Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer', $session.accessToken)
                $content = [Net.Http.StreamContent]::new([IO.File]::OpenRead($resolvedImage))
                $content.Headers.ContentType = [Net.Http.Headers.MediaTypeHeaderValue]::new($mime)
                $multipart.Add($content, 'file', [IO.Path]::GetFileName($resolvedImage))
                $upload = $client.PostAsync("$Api/api/uploads", $multipart).GetAwaiter().GetResult()
                try {
                    if ([int]$upload.StatusCode -ne 201) { throw "Image upload failed (HTTP $([int]$upload.StatusCode))." }
                    $image = ConvertFrom-Json ($upload.Content.ReadAsStringAsync().GetAwaiter().GetResult())
                    $images = @($image.url)
                } finally { $upload.Dispose() }
            } finally { $multipart.Dispose(); $client.Dispose() }
        }
        $body = @{
            carModelId = [int]$model.id; code = $Code; name = 'Supabase demo'; year = 2026
            price = 600000000; stock = 1; seats = 5; fuel = 'Xang'; transmission = 'Tu dong'
            bodyStyle = 'Sedan'; isVisible = $true; isFeatured = $false; images = $images
            description = 'Xe mau kiem tra dong bo Supabase qua REST API.'
        }
        $car = Request-Json $Api POST '/api/cars' $body $session.accessToken
        Write-Host "Created sample car: ID=$($car.id), code=$($car.code)"
    } finally {
        if ($session) { Request-Json $Api POST '/api/auth/logout' $null $session.accessToken | Out-Null }
        $session = $null
    }
} else {
    Write-Host "Using existing sample: ID=$($car.id), code=$($car.code)"
}
$read = Request-Json $VerifyApi GET "/api/cars/$($car.id)"
if ($read.id -ne $car.id -or $read.code -ne $Code -or $read.carModelId -ne $car.carModelId -or $read.name -ne $car.name -or $read.price -ne $car.price -or $read.stock -ne $car.stock -or ($read.images -join '|') -ne ($car.images -join '|')) {
    throw 'The second API returned different car data.'
}
$imageVerified = $null
if ($read.images.Count -gt 0) {
    $publicImage = Invoke-WebRequest "$VerifyApi$($read.images[0])" -UseBasicParsing -TimeoutSec 60
    if ($publicImage.StatusCode -ne 200 -or $publicImage.Headers['Content-Type'] -notlike 'image/*') {
        throw 'The image could not be loaded through the second API.'
    }
    $imageVerified = $true
}
[pscustomobject]@{
    Id = $read.id; Code = $read.code; Price = $read.price; Stock = $read.stock
    Image = $read.images | Select-Object -First 1; CreatedAtApi = $Api; VerifiedAtApi = $VerifyApi
    Verified = $true; ImageVerified = $imageVerified
}
