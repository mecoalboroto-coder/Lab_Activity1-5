# T08: unreachable API versus server/database error, then recovery. Run one step at a time.
#   .\scripts\t08.ps1 -Step Setup      API running normally: reset data and save one record
#   .\scripts\t08.ps1 -Step Down       API stopped
#   .\scripts\t08.ps1 -Step BadDb      API running with an invalid database connection
#   .\scripts\t08.ps1 -Step Restored   API restarted with the correct connection
param([Parameter(Mandatory = $true)][ValidateSet("Setup", "Down", "BadDb", "Restored")][string]$Step)

$api = "http://localhost:5171/api/v1"
$db = "equipment_borrowing_test"
$psql = "C:\Program Files\PostgreSQL\18\bin\psql.exe"
$root = Split-Path $PSScriptRoot -Parent
$outDir = Join-Path $root "docs\evidence"
New-Item -ItemType Directory -Force $outDir | Out-Null
$log = Join-Path $outDir "T08.txt"
$apiLogRaw = Join-Path $env:TEMP "t08-api-log.txt"
$apiLog = Join-Path $outDir "T08-api-log.txt"
$bodyIn = Join-Path $env:TEMP "t08-in.json"
$bodyOut = Join-Path $env:TEMP "t08-out.txt"
$errOut = Join-Path $env:TEMP "t08-err.txt"
$script:failures = 0

function Log($text, $color = "Gray") {
    Write-Host $text -ForegroundColor $color
    Add-Content $log $text -Encoding utf8
}

function Check($label, $condition) {
    if ($condition) { Log "[PASS] $label" "Green" }
    else { Log "[FAIL] $label" "Red"; $script:failures++ }
}

# Status "000" means no HTTP response was received at all.
function Call($method, $url, $expected, $json) {
    Remove-Item $bodyOut, $errOut -ErrorAction SilentlyContinue
    $curlArgs = @("-sS", "--max-time", "30", "--stderr", $errOut, "-X", $method, "-o", $bodyOut, "-w", "%{http_code}")
    if ($json) {
        [IO.File]::WriteAllText($bodyIn, $json)
        $curlArgs += @("-H", "Content-Type: application/json", "--data-binary", "@$bodyIn")
    }
    $status = & curl.exe @curlArgs $url
    $exit = $LASTEXITCODE
    $body = ""
    if (Test-Path $bodyOut) { $body = [IO.File]::ReadAllText($bodyOut) }
    Log ""
    Log "$method $url"
    if ($json) { Log "Request: $json" }
    Log "Status: $status (curl exit code $exit)"
    if (Test-Path $errOut) {
        $transport = ([IO.File]::ReadAllText($errOut)).Trim()
        if ($transport) { Log "Transport error: $transport" }
    }
    Log "Body: $body"
    Check "expected status $expected" ("$status" -eq "$expected")
    $script:lastBody = $body
    if ("$status" -like "2*" -and $body) { $parsed = $body | ConvertFrom-Json; return $parsed }
}

function SafeBody() {
    Check "error body has only a safe code and message" ($script:lastBody -match '"code"' -and $script:lastBody -notmatch "Npgsql|Exception|StackTrace|Password|Host=|5999|\s+at\s+\w+\.")
}

function AskPassword() {
    $secure = Read-Host "PostgreSQL password (for the database readback)" -AsSecureString
    $env:PGPASSWORD = (New-Object System.Net.NetworkCredential("", $secure)).Password
    & $psql -h localhost -U postgres -d $db -c "SELECT 1" | Out-Null
    if ($LASTEXITCODE -ne 0) {
        Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
        Write-Host "Cannot connect to PostgreSQL. Check the password and run this step again." -ForegroundColor Red
        exit 1
    }
}

function Snapshot($title) {
    $sql = Join-Path $env:TEMP "t08-snapshot.sql"
    [IO.File]::WriteAllText($sql, 'SELECT "Id", "StudentNumber", "Name" FROM "Students" ORDER BY "Id"; SELECT COUNT(*) AS equipment FROM "Equipment"; SELECT COUNT(*) AS borrowings FROM "Borrowings";')
    Log ""
    Log "--- PostgreSQL ($db): $title, $((Get-Date).ToString('HH:mm:ss')) ---"
    & $psql -h localhost -U postgres -d $db -v ON_ERROR_STOP=1 -f $sql | ForEach-Object { Log $_ }
}

try {
    if ($Step -eq "Setup") {
        "T08 run at $((Get-Date).ToString('yyyy-MM-dd HH:mm:ss zzz'))" | Set-Content $log -Encoding utf8
        AskPassword
        & $psql -h localhost -U postgres -d $db -v ON_ERROR_STOP=1 -f (Join-Path $root "scripts\reset-test-data.sql") | Out-Null
        if ($LASTEXITCODE -ne 0) { Write-Host "Reset failed. Nothing was tested." -ForegroundColor Red; exit 1 }
        Log ""
        Log "=== Setup: save one record while everything works ==="
        Call POST "$api/students" 201 '{"studentNumber":"ST-800","fullName":"Saved Before Outage","contact":null}' | Out-Null
        Snapshot "before the outage"
    }

    if ($Step -eq "Down") {
        Log ""
        Log "=== Step 1: API stopped, $((Get-Date).ToString('HH:mm:ss')) ==="
        Call GET "$api/students" "000" | Out-Null
        Call POST "$api/students" "000" '{"studentNumber":"ST-801","fullName":"Sent While Down","contact":null}' | Out-Null
        AskPassword
        Snapshot "while the API is stopped"
    }

    if ($Step -eq "BadDb") {
        Log ""
        Log "=== Step 2: API running with an invalid database connection, $((Get-Date).ToString('HH:mm:ss')) ==="
        foreach ($path in "students", "equipment", "borrowings") {
            Call GET "$api/$path" 500 | Out-Null
            SafeBody
        }
        Call POST "$api/students" 500 '{"studentNumber":"ST-801","fullName":"Sent With Bad Database","contact":null}' | Out-Null
        SafeBody
        AskPassword
        Snapshot "during the database error"
    }

    if ($Step -eq "Restored") {
        Log ""
        Log "=== Step 3: correct configuration restored and processes restarted, $((Get-Date).ToString('HH:mm:ss')) ==="
        $students = Call GET "$api/students" 200
        Check "record saved before the outage is still there" (@($students | Where-Object { $_.studentNumber -eq "ST-800" }).Count -eq 1)
        Check "no failed registration was saved" (@($students).Count -eq 5)
        AskPassword
        Snapshot "after recovery"

        if (Test-Path $apiLogRaw) {
            $text = (Get-Content $apiLogRaw) -join "`r`n"
            Log ""
            Check "API log from the database error was captured" ($text -match "fail|warn")
            $leaked = ($text -match "not-a-real-password|Password=") -or $text.Contains($env:PGPASSWORD)
            Check "API log contains no password or connection string" (-not $leaked)
            if (-not $leaked) { $text | Set-Content $apiLog -Encoding utf8; Log "Saved to docs/evidence/T08-api-log.txt" }
        }
        else { Check "API log file found" $false }
        Check "test record contains no password" (-not ([IO.File]::ReadAllText($log)).Contains($env:PGPASSWORD))
    }

    Log ""
    if ($script:failures -eq 0) { Log "All T08 $Step checks passed." "Green" }
    else { Log "$($script:failures) check(s) failed in step $Step." "Red" }
}
finally {
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
}
