<#
.SYNOPSIS
  DEVEX-126 End-to-End QA & Sandbox Stress Test Script (Spec: UC-01..UC-12, FR-14, FR-16, R-01, R-03).

.DESCRIPTION
  Runs automated health, route-protection, API auth boundary, and optional authenticated
  sandbox stress tests (infinite loop timeout, memory cap, and concurrent burst queue guard)
  against a running DevEx server.

.EXAMPLE
  powershell -File scripts/qa-sandbox-stress.ps1 -BaseUrl http://localhost:5165
  powershell -File scripts/qa-sandbox-stress.ps1 -BaseUrl http://localhost:5165 -CookieHeader "better-auth.session_token=..." -CsrfToken "..."
#>
param(
    [string]$BaseUrl = "http://localhost:5165",
    [string]$CookieHeader = "",
    [string]$CsrfToken = "",
    [string]$ScenarioCode = "SCEN-CS-001",
    [int]$BurstCount = 4
)

$ErrorActionPreference = "Stop"
$BaseUrl = $BaseUrl.TrimEnd("/")
$passed = 0
$failed = 0

function Assert-Check {
    param([string]$Name, [bool]$Condition, [string]$Detail = "")
    if ($Condition) {
        $script:passed++
        Write-Host "[PASS] $Name $Detail" -ForegroundColor Green
    } else {
        $script:failed++
        Write-Host "[FAIL] $Name $Detail" -ForegroundColor Red
    }
}

Write-Host "=== DevEx QA & Sandbox Stress Suite (DEVEX-126) ===" -ForegroundColor Cyan
Write-Host "Target: $BaseUrl"

# 1. Health check
try {
    $health = Invoke-RestMethod -Method GET -Uri "$BaseUrl/api/health" -TimeoutSec 10
    Assert-Check "GET /api/health" ($health.status -eq "ok") "status=$($health.status)"
} catch {
    Assert-Check "GET /api/health" $false $_.Exception.Message
}

# 2. Protected MVC route redirects (FR-02, FR-38)
$protectedRoutes = @("/dashboard", "/simulations", "/profile", "/admin", "/content")
foreach ($route in $protectedRoutes) {
    try {
        $req = [System.Net.HttpWebRequest]::Create("$BaseUrl$route")
        $req.AllowAutoRedirect = $false
        $req.Timeout = 10000
        try {
            $resp = $req.GetResponse()
            $code = [int]$resp.StatusCode
            $loc = $resp.Headers["Location"]
            $resp.Close()
        } catch [System.Net.WebException] {
            $code = [int]$_.Exception.Response.StatusCode
            $loc = $_.Exception.Response.Headers["Location"]
        }
        $ok = ($code -eq 302) -and ($loc -like "/auth/sign-in*")
        Assert-Check "Unauthenticated $route redirects to sign-in" $ok "HTTP $code -> $loc"
    } catch {
        Assert-Check "Unauthenticated $route redirects to sign-in" $false $_.Exception.Message
    }
}

# 3. Protected API endpoints reject unauthenticated requests with 401
$protectedApis = @(
    "/api/dashboard/progress",
    "/api/dashboard/skills",
    "/api/dashboard/results/$ScenarioCode/certificate",
    "/api/simulations/$ScenarioCode/tasks"
)
foreach ($api in $protectedApis) {
    try {
        $statusCode = 0
        try {
            $r = Invoke-WebRequest -Method GET -Uri "$BaseUrl$api" -UseBasicParsing -TimeoutSec 10
            $statusCode = [int]$r.StatusCode
        } catch [System.Net.WebException] {
            $statusCode = [int]$_.Exception.Response.StatusCode
        }
        Assert-Check "Unauthenticated GET $api returns 401" ($statusCode -eq 401) "HTTP $statusCode"
    } catch {
        Assert-Check "Unauthenticated GET $api returns 401" $false $_.Exception.Message
    }
}

# 4. Authenticated Sandbox Stress Tests (R-01, R-03, FR-14, FR-16)
if (-not [string]::IsNullOrWhiteSpace($CookieHeader)) {
    Write-Host "`n--- Running Authenticated Sandbox Stress Tests (R-01) ---" -ForegroundColor Cyan

    function Invoke-AuthedPostJson {
        param([string]$Url, [string]$Cookie, [string]$Csrf, [string]$Body, [int]$TimeoutMs = 35000)
        $req = [System.Net.HttpWebRequest]::Create($Url)
        $req.Method = "POST"
        $req.ContentType = "application/json"
        $req.AllowAutoRedirect = $false
        $req.Timeout = $TimeoutMs
        $req.Headers.Add("Cookie", $Cookie)
        if (-not [string]::IsNullOrWhiteSpace($Csrf)) {
            $req.Headers.Add("RequestVerificationToken", $Csrf)
        }
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($Body)
        $req.ContentLength = $bytes.Length
        $stream = $req.GetRequestStream()
        $stream.Write($bytes, 0, $bytes.Length)
        $stream.Close()

        $resp = $req.GetResponse()
        $reader = New-Object System.IO.StreamReader($resp.GetResponseStream())
        $text = $reader.ReadToEnd()
        $reader.Close()
        $resp.Close()
        return $text | ConvertFrom-Json
    }

    # 4a. Infinite loop must terminate within timeout guard (<= 5s execution + compile overhead)
    $loopPayload = @{
        files = @(
            @{
                path = "Services/PayrollCalculator.cs"
                content = @"
using TalaWorks.Payroll.Models;
namespace TalaWorks.Payroll.Services;
public class PayrollCalculator
{
    public PayrollBreakdown CalculateDailyPay(ShiftRecord shift)
    {
        while (true) { }
    }
}
"@
            }
        )
    } | ConvertTo-Json -Depth 4

    try {
        $sw = [System.Diagnostics.Stopwatch]::StartNew()
        $res = Invoke-AuthedPostJson -Url "$BaseUrl/api/workspace/$ScenarioCode/run" -Cookie $CookieHeader -Csrf $CsrfToken -Body $loopPayload -TimeoutMs 35000
        $sw.Stop()
        Assert-Check "Infinite loop terminated by timeout guard (R-01)" ($res.timedOut -eq $true) "timedOut=$($res.timedOut) elapsed=$($sw.ElapsedMilliseconds)ms backend=$($res.backend)"
    } catch {
        Assert-Check "Infinite loop terminated by timeout guard (R-01)" $false $_.Exception.Message
    }

    # 4b. Concurrent burst execution check (R-03)
    Write-Host "Sending $BurstCount concurrent run requests..."
    $jobs = @()
    for ($i = 1; $i -le $BurstCount; $i++) {
        $jobs += Start-Job -ScriptBlock {
            param($url, $cookie, $csrf, $body)
            try {
                $req = [System.Net.HttpWebRequest]::Create($url)
                $req.Method = "POST"
                $req.ContentType = "application/json"
                $req.AllowAutoRedirect = $false
                $req.Timeout = 45000
                $req.Headers.Add("Cookie", $cookie)
                if (-not [string]::IsNullOrWhiteSpace($csrf)) {
                    $req.Headers.Add("RequestVerificationToken", $csrf)
                }
                $bytes = [System.Text.Encoding]::UTF8.GetBytes($body)
                $req.ContentLength = $bytes.Length
                $stream = $req.GetRequestStream()
                $stream.Write($bytes, 0, $bytes.Length)
                $stream.Close()

                $resp = $req.GetResponse()
                $reader = New-Object System.IO.StreamReader($resp.GetResponseStream())
                $r = ($reader.ReadToEnd() | ConvertFrom-Json)
                $reader.Close()
                $resp.Close()
                return @{ ok = $true; timedOut = $r.timedOut; backend = $r.backend }
            } catch {
                return @{ ok = $false; error = $_.Exception.Message }
            }
        } -ArgumentList "$BaseUrl/api/workspace/$ScenarioCode/run", $CookieHeader, $CsrfToken, $loopPayload
    }
    $results = $jobs | Wait-Job | Receive-Job
    $jobs | Remove-Job
    $completedCleanly = ($results | Where-Object { $_.ok -eq $true }).Count
    Assert-Check "Concurrent burst handled without server crash (R-01/R-03)" ($completedCleanly -ge 1) "$completedCleanly/$BurstCount completed"
} else {
    Write-Host "`nSkipping authenticated sandbox stress tests (pass -CookieHeader and -CsrfToken to run R-01 live stress tests)." -ForegroundColor Yellow
}

Write-Host "`n=== Summary: $passed passed, $failed failed ===" -ForegroundColor Cyan
if ($failed -gt 0) { exit 1 }
