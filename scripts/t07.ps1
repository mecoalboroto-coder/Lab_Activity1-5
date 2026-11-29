# T07: the desktop is an HTTP client and shows fresh API data. Run one part at a time.
#   .\scripts\t07.ps1 -Part 1   desktop CLOSED: reset data, API-only read, dependency check
#   .\scripts\t07.ps1 -Part 2   desktop OPEN: change data without using the desktop
#   .\scripts\t07.ps1 -Part 3   after the UI steps: read back through the API and PostgreSQL
param([Parameter(Mandatory = $true)][ValidateSet(1, 2, 3)][int]$Part)

$api = "http://localhost:5171/api/v1"
$db = "equipment_borrowing_test"
$psql = "C:\Program Files\PostgreSQL\18\bin\psql.exe"
$root = Split-Path $PSScriptRoot -Parent
$outDir = Join-Path $root "docs\evidence"
New-Item -ItemType Directory -Force $outDir | Out-Null
$log = Join-Path $outDir "T07.txt"
$bodyIn = Join-Path $env:TEMP "t07-in.json"
$bodyOut = Join-Path $env:TEMP "t07-out.txt"
$script:failures = 0

function Log($text, $color = "Gray") {
    Write-Host $text -ForegroundColor $color
    Add-Content $log $text -Encoding utf8
}

function Check($label, $condition) {
    if ($condition) { Log "[PASS] $label" "Green" }
    else { Log "[FAIL] $label" "Red"; $script:failures++ }
}

function Call($method, $url, $expected, $json) {
    Remove-Item $bodyOut -ErrorAction SilentlyContinue
    $curlArgs = @("-sS", "-X", $method, "-o", $bodyOut, "-w", "%{http_code}")
    if ($json) {
        [IO.File]::WriteAllText($bodyIn, $json)
        $curlArgs += @("-H", "Content-Type: application/json", "--data-binary", "@$bodyIn")
    }
    $status = & curl.exe @curlArgs $url
    $body = ""
    if (Test-Path $bodyOut) { $body = [IO.File]::ReadAllText($bodyOut) }
    Log ""
    Log "$method $url"
    if ($json) { Log "Request: $json" }
    Log "Status: $status"
    Log "Body: $body"
    Check "expected status $expected" ("$status" -eq "$expected")
    if ("$status" -like "2*" -and $body) { $parsed = $body | ConvertFrom-Json; return $parsed }
}

function Snapshot($title) {
    $secure = Read-Host "PostgreSQL password" -AsSecureString
    $env:PGPASSWORD = (New-Object System.Net.NetworkCredential("", $secure)).Password
    try {
        $sql = Join-Path $env:TEMP "t07-snapshot.sql"
        [IO.File]::WriteAllText($sql, @'
SELECT "Id", "StudentNumber", "Name", "IsAllowedToBorrow" FROM "Students" ORDER BY "Id";
SELECT "Id", "Identifier", "Name", "IsAvailable" FROM "Equipment" ORDER BY "Id";
SELECT b."Id", s."StudentNumber", e."Identifier", b."Status", b."DateBorrowed", b."ExpectedReturnDate", b."ReturnedAt"
FROM "Borrowings" b JOIN "Students" s ON s."Id" = b."StudentId" JOIN "Equipment" e ON e."Id" = b."EquipmentId" ORDER BY b."Id";
'@)
        Log ""
        Log "--- PostgreSQL ($db): $title, $((Get-Date).ToString('HH:mm:ss')) ---"
        $rows = & $psql -h localhost -U postgres -d $db -v ON_ERROR_STOP=1 -f $sql
        if ($LASTEXITCODE -ne 0) { Log "Database readback failed. Check the password." "Red"; $script:failures++ }
        $rows | ForEach-Object { Log $_ }
    }
    finally {
        Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
    }
}

if ($Part -eq 1) {
    if (Get-Process "EquipmentBorrowing.Desktop" -ErrorAction SilentlyContinue) {
        Write-Host "Close the desktop app first, then run Part 1 again." -ForegroundColor Red; exit 1
    }
    "T07 run at $((Get-Date).ToString('yyyy-MM-dd HH:mm:ss zzz'))" | Set-Content $log -Encoding utf8

    $secure = Read-Host "PostgreSQL password (for the data reset)" -AsSecureString
    $env:PGPASSWORD = (New-Object System.Net.NetworkCredential("", $secure)).Password
    try {
        & $psql -h localhost -U postgres -d $db -v ON_ERROR_STOP=1 -f (Join-Path $root "scripts\reset-test-data.sql") | Out-Null
        if ($LASTEXITCODE -ne 0) { Write-Host "Reset failed. Nothing was tested." -ForegroundColor Red; exit 1 }
    }
    finally { Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue }

    Log ""
    Log "=== Part 1: API without the desktop ==="
    Log "Desktop process running: no"
    $students = Call GET "$api/students" 200
    Check "four seeded students" (@($students).Count -eq 4)

    Log ""
    Log "=== Desktop dependencies ==="
    $project = Join-Path $root "src\EquipmentBorrowing.Desktop\EquipmentBorrowing.Desktop.csproj"
    $refs = (& dotnet list $project reference) -join "`n"
    Log $refs
    Check "no reference to Domain, Application or Infrastructure" ($refs -notmatch "Domain|Application\.csproj|Infrastructure")
    $packages = (& dotnet list $project package --include-transitive) -join "`n"
    Log $packages
    Check "package list was produced" ($packages -match "Avalonia")
    Check "no EF Core or Npgsql package, direct or transitive" ($packages -notmatch "EntityFrameworkCore|Npgsql")
    $hits = Get-ChildItem (Join-Path $root "src\EquipmentBorrowing.Desktop") -Recurse -Include *.cs, *.csproj, *.axaml |
        Where-Object { $_.FullName -notmatch "\\(bin|obj)\\" } |
        Select-String -Pattern "Npgsql|DbContext|EntityFrameworkCore|Host=|Password="
    Check "no database code or connection string in desktop source" (-not $hits)
    Snapshot "before the UI steps"
}

if ($Part -eq 2) {
    Log ""
    Log "=== Part 2: changes made by an independent HTTP client, $((Get-Date).ToString('HH:mm:ss')) ==="
    $students = Call GET "$api/students" 200
    $s4 = @($students) | Where-Object { $_.studentNumber -eq "ST-400" }
    if (-not $s4) { Log "ST-400 not found. Run Part 1 first." "Red"; exit 1 }
    Call PUT "$api/students/$($s4.id)" 200 '{"studentNumber":"ST-400","fullName":"Dani Ong (changed outside)","contact":null}' | Out-Null
    Call POST "$api/equipment" 201 '{"equipmentCode":"EQ-009","name":"Webcam","description":"added outside the desktop"}' | Out-Null
}

if ($Part -eq 3) {
    Log ""
    Log "=== Part 3: readback of the changes made in the desktop, $((Get-Date).ToString('HH:mm:ss')) ==="
    $students = Call GET "$api/students" 200
    $gina = @($students) | Where-Object { $_.studentNumber -eq "ST-700" }
    Check "ST-700 was registered and renamed in the desktop" ($gina.fullName -eq "Gina Reyes-Tan")
    Check "ST-700 ends eligible" ($gina.isEligible -eq $true)
    $equipment = Call GET "$api/equipment" 200
    $monitor = @($equipment) | Where-Object { $_.equipmentCode -eq "EQ-008" }
    Check "EQ-008 was registered, renamed and is available again" ($monitor.name -eq "Monitor 24in" -and $monitor.isAvailable -eq $true)
    if ($gina) {
        $history = Call GET "$api/students/$($gina.id)/borrowings" 200
        $returned = @($history) | Where-Object { $_.equipmentCode -eq "EQ-008" }
        Check "EQ-008 loan was returned on 2026-11-10" ($returned.status -eq "Returned" -and $returned.returnedDate -eq "2026-11-10")
        $active = @(@($history) | Where-Object { $_.status -eq "Active" } | ForEach-Object { $_.equipmentCode } | Sort-Object) -join ","
        Check "multi checkout left EQ-002 and EQ-006 active" ($active -eq "EQ-002,EQ-006")
    }
    Snapshot "after the UI steps"
}

Log ""
if ($script:failures -eq 0) { Log "All T07 part $Part checks passed." "Green" }
else { Log "$($script:failures) check(s) failed in part $Part." "Red" }
