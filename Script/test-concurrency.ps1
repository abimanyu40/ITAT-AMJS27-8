param(
    [string]$BaseUrl = "http://localhost:5047"
)

$ErrorActionPreference = "Stop"

function Invoke-Api {
    param(
        [string]$Method,
        [string]$Url,
        [string]$Token = "",
        [object]$Body = $null
    )

    $headers = @{}
    if ($Token) { $headers["Authorization"] = "Bearer $Token" }

    try {
        $params = @{
            Uri         = $Url
            Method      = $Method
            Headers     = $headers
            ContentType = "application/json"
            UseBasicParsing = $true
        }
        if ($null -ne $Body) {
            $params["Body"] = ($Body | ConvertTo-Json -Depth 5)
        }
        $res = Invoke-WebRequest @params
        return [PSCustomObject]@{
            StatusCode = [int]$res.StatusCode
            Body       = ($res.Content | ConvertFrom-Json)
        }
    }
    catch [System.Net.WebException] {
        $resp = $_.Exception.Response
        $code = [int]$resp.StatusCode
        $reader = New-Object System.IO.StreamReader($resp.GetResponseStream())
        $raw = $reader.ReadToEnd()
        $parsed = $null
        try { $parsed = $raw | ConvertFrom-Json } catch { $parsed = $raw }
        return [PSCustomObject]@{
            StatusCode = $code
            Body       = $parsed
        }
    }
}

Write-Host "=== 1. Login penonton1 & penonton2 ===" -ForegroundColor Cyan
$login1 = Invoke-Api -Method POST -Url "$BaseUrl/api/auth/login" -Body @{ email = "penonton1@bioskop.local"; password = "User123!" }
$login2 = Invoke-Api -Method POST -Url "$BaseUrl/api/auth/login" -Body @{ email = "penonton2@bioskop.local"; password = "User123!" }

if ($login1.StatusCode -ne 200 -or $login2.StatusCode -ne 200) {
    throw "Login gagal. Pastikan Seeder.sql sudah dijalankan."
}

$token1 = $login1.Body.data.accessToken
$token2 = $login2.Body.data.accessToken
Write-Host "Login sukses untuk penonton1 dan penonton2." -ForegroundColor Green

Write-Host "`n=== 2. Cari jadwal & 1 kursi AVAILABLE ===" -ForegroundColor Cyan
$showtimes = Invoke-Api -Method GET -Url "$BaseUrl/api/showtimes"
$showtimeId = $showtimes.Body.data[0].id
$seatsRes = Invoke-Api -Method GET -Url "$BaseUrl/api/showtimes/$showtimeId/seats" -Token $token1
$targetSeat = $seatsRes.Body.data.seats | Where-Object { $_.status -eq "AVAILABLE" } | Select-Object -First 1

if ($null -eq $targetSeat) {
    throw "Tidak ada kursi AVAILABLE di showtime $showtimeId."
}
Write-Host "Target: Showtime $showtimeId | Kursi $($targetSeat.seatCode) ($($targetSeat.id))"

Write-Host "`n=== 3. TEST 1: Kursi Rebutan (2 Request Paralel Bersamaan) ===" -ForegroundColor Cyan
$jobScript = {
    param($Url, $Token, $ShowtimeId, $SeatId, $Label)
    $headers = @{ Authorization = "Bearer $Token" }
    $body = @{ showtimeId = $ShowtimeId; seatIds = @($SeatId) } | ConvertTo-Json
    try {
        $res = Invoke-WebRequest -Uri $Url -Method POST -Headers $headers -ContentType "application/json" -Body $body -UseBasicParsing
        [PSCustomObject]@{ User = $Label; StatusCode = [int]$res.StatusCode; Content = $res.Content }
    }
    catch [System.Net.WebException] {
        $resp = $_.Exception.Response
        $reader = New-Object System.IO.StreamReader($resp.GetResponseStream())
        [PSCustomObject]@{ User = $Label; StatusCode = [int]$resp.StatusCode; Content = $reader.ReadToEnd() }
    }
}

$j1 = Start-Job -ScriptBlock $jobScript -ArgumentList "$BaseUrl/api/bookings", $token1, $showtimeId, $targetSeat.id, "penonton1"
$j2 = Start-Job -ScriptBlock $jobScript -ArgumentList "$BaseUrl/api/bookings", $token2, $showtimeId, $targetSeat.id, "penonton2"

$results = Wait-Job $j1, $j2 | Receive-Job
Remove-Job $j1, $j2

$results | ForEach-Object {
    Write-Host "[$($_.User)] HTTP $($_.StatusCode) -> $($_.Content)"
}

$count201 = @($results | Where-Object { $_.StatusCode -eq 201 }).Count
$count409 = @($results | Where-Object { $_.StatusCode -eq 409 }).Count

if ($count201 -eq 1 -and $count409 -eq 1) {
    Write-Host "PASS TEST 1: Tepat 1 berhasil (201) dan 1 ditolak bentrok (409)!" -ForegroundColor Green
} else {
    throw "FAIL TEST 1: Ekspektasi 1x201 & 1x409, hasil: $count201 x 201, $count409 x 409"
}

Write-Host "`n=== 4. TEST 2: RBAC (USER akses endpoint ADMIN harus 403) ===" -ForegroundColor Cyan
$rbacRes = Invoke-Api -Method POST -Url "$BaseUrl/api/admin/movies" -Token $token1 -Body @{
    title = "Illegal Movie"; description = "Test"; durationMinutes = 90; genre = "Test"; posterUrl = ""
}
Write-Host "[penonton1 -> POST /api/admin/movies] HTTP $($rbacRes.StatusCode)"
if ($rbacRes.StatusCode -eq 403) {
    Write-Host "PASS TEST 2: RBAC berhasil menolak USER dengan 403 Forbidden!" -ForegroundColor Green
} else {
    throw "FAIL TEST 2: Ekspektasi 403, hasil: $($rbacRes.StatusCode)"
}