param(
    [Parameter(Mandatory = $true)][string]$BaseUrl,
    [string]$Email = "",
    [int[]]$Levels = @(10, 50, 100),
    [int]$Repeats = 5,
    [string]$OutCsv = "C:\dev\olcum-sonuclari.csv"
)

$ErrorActionPreference = "Stop"
$BaseUrl = $BaseUrl.TrimEnd("/")

# Guvenlik: sertifika denetimi yalnizca yerel gelistirme adresi icin gevsetilir
if ($BaseUrl -notmatch "^https://(localhost|127\.0\.0\.1)(:\d+)?$") {
    throw "BaseUrl yalnizca https://localhost:<port> olabilir."
}

$common = @{ UseBasicParsing = $true }
if ($PSVersionTable.PSVersion.Major -ge 6) {
    $common["SkipCertificateCheck"] = $true
}
else {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    if (-not ("TrustAllPolicy" -as [type])) {
        Add-Type @"
using System.Net;
using System.Security.Cryptography.X509Certificates;
public class TrustAllPolicy : ICertificatePolicy {
    public bool CheckValidationResult(ServicePoint sp, X509Certificate cert, WebRequest req, int problem) { return true; }
}
"@
    }
    [Net.ServicePointManager]::CertificatePolicy = New-Object TrustAllPolicy
}

# ---- Giris ----
if ($Email -eq "") { $Email = Read-Host "Yonetici e-postasi" }
$secure = Read-Host "Parola" -AsSecureString
$bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
try { $plain = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr) }
finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr) }

$loginBody = @{ email = $Email; password = $plain } | ConvertTo-Json
$login = Invoke-RestMethod @common -Uri "$BaseUrl/api/auth/login" -Method Post -ContentType "application/json" -Body $loginBody
$plain = $null
$headers = @{ Authorization = "Bearer $($login.token)" }
Write-Host "Giris basarili." -ForegroundColor Green

# ---- Yardimcilar ----
function Measure-List {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $resp = Invoke-WebRequest @common -Uri "$BaseUrl/api/kayitlar" -Headers $headers -Method Get
    $sw.Stop()
    $srv = [double](@($resp.Headers["X-Dogrulama-Suresi-Ms"])[0])
        $parsed = $resp.Content | ConvertFrom-Json
    $count = ($parsed | Measure-Object).Count
    [pscustomobject]@{ Server = $srv; Total = $sw.Elapsed.TotalMilliseconds; Count = $count }
}

function Get-Stat([double[]]$values) {
    $s = @($values | Sort-Object)
    $n = $s.Count
    if ($n % 2 -eq 1) { $med = $s[($n - 1) / 2] } else { $med = ($s[$n / 2 - 1] + $s[$n / 2]) / 2 }
    [pscustomobject]@{
        Ort = ($values | Measure-Object -Average).Average
        Med = $med
        Min = $s[0]
        Max = $s[$n - 1]
    }
}

# ---- Olcum ----
$createTimes = New-Object System.Collections.Generic.List[double]
$rows = @()
$seq = 0

foreach ($level in ($Levels | Sort-Object)) {
    $current = (Measure-List).Count
    if ($current -gt $level) {
        Write-Warning "Toplam kayit zaten $current (> $level). $level seviyesi atlandi."
        continue
    }

    $need = $level - $current
    Write-Host "Seviye $level : $need kayit eklenecek (mevcut $current)..." -ForegroundColor Cyan

    for ($i = 0; $i -lt $need; $i++) {
        $seq++
        $body = @{
            ad        = ("Olcum-{0:D4}" -f $seq)
            departman = "Olcum"
            tutar     = [math]::Round((Get-Random -Minimum 100 -Maximum 5000) / 10, 1)
        } | ConvertTo-Json

        $sw = [Diagnostics.Stopwatch]::StartNew()
        Invoke-WebRequest @common -Uri "$BaseUrl/api/kayitlar" -Headers $headers -Method Post `
            -ContentType "application/json" -Body $body | Out-Null
        $sw.Stop()
        $createTimes.Add($sw.Elapsed.TotalMilliseconds)
    }

    Measure-List | Out-Null   # isinma turu, olcume dahil edilmez
    $srvTimes = @()
    $totTimes = @()
    $count = 0
    for ($k = 0; $k -lt $Repeats; $k++) {
        $m = Measure-List
        $srvTimes += $m.Server
        $totTimes += $m.Total
        $count = $m.Count
        Start-Sleep -Milliseconds 300
    }

    $srv = Get-Stat $srvTimes
    $tot = Get-Stat $totTimes
    $rows += [pscustomobject]@{
        KayitSayisi          = $count
        Dogrulama_ms_Ort     = [math]::Round($srv.Ort, 1)
        Dogrulama_ms_Min     = [math]::Round($srv.Min, 1)
        Dogrulama_ms_Max     = [math]::Round($srv.Max, 1)
        KayitBasina_ms       = [math]::Round($srv.Ort / [math]::Max($count, 1), 2)
        ToplamIstek_ms_Ort   = [math]::Round($tot.Ort, 1)
    }
}

Write-Host ""
Write-Host "=== Dogrulama suresi (GET /api/kayitlar, $Repeats tekrar) ===" -ForegroundColor Yellow
$rows | Format-Table -AutoSize

if ($createTimes.Count -gt 0) {
    $c = Get-Stat $createTimes.ToArray()
    Write-Host "=== Kayit ekleme: SQL + zincire muhurleme + geri okuma ($($createTimes.Count) istek) ===" -ForegroundColor Yellow
    [pscustomobject]@{
        Istek  = $createTimes.Count
        Ort_ms = [math]::Round($c.Ort, 1)
        Med_ms = [math]::Round($c.Med, 1)
        Min_ms = [math]::Round($c.Min, 1)
        Max_ms = [math]::Round($c.Max, 1)
    } | Format-Table -AutoSize
}

$rows | Export-Csv -Path $OutCsv -NoTypeInformation -Encoding UTF8
Write-Host "Sonuclar kaydedildi: $OutCsv" -ForegroundColor Green
Write-Host "Temizlik: 'Olcum' departmani icin toplu silme talebi acip 3 yoneticiyle onaylayin (SQL'den DELETE yapmayin)." -ForegroundColor Yellow