param(
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$localStateRoot = Join-Path $HOME 'Backups\kpi-system'
$driveCandidates = @(
    'G:\My Drive\kpi-system-backups',
    'G:\??? ????\kpi-system-backups',
    'G:\??? ????\kpi-system-backups'
)
$backupRoot = $localStateRoot
foreach ($candidate in $driveCandidates) {
    $parentDrivePath = Split-Path -Path $candidate -Parent
    if (Test-Path $parentDrivePath) {
        $backupRoot = $candidate
        break
    }
}
$counterPath = Join-Path $localStateRoot '.request-counter'
$backupInterval = 5
$maxRetainedArchives = 5
$excludedDirectoryNames = @('bin', 'obj', 'TestResults', '.vs', '.idea', 'node_modules', 'dist', '.vite')

try {
    if (-not (Test-Path $localStateRoot)) {
        New-Item -ItemType Directory -Path $localStateRoot -Force | Out-Null
    }
    if (-not (Test-Path $backupRoot)) {
        New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null
    }

    $currentCount = 0
    if (Test-Path $counterPath) {
        $rawCount = (Get-Content -Path $counterPath -Raw).Trim()
        [void][int]::TryParse($rawCount, [ref]$currentCount)
    }

    $nextCount = $currentCount + 1

    if ($Force -or ($nextCount -ge $backupInterval)) {
        $timestamp = Get-Date -Format 'yyyy-MM-dd_HH-mm-ss'
        $newArchiveName = "kpi-system_$timestamp.zip"
        $localArchivePath = Join-Path $localStateRoot $newArchiveName
        $targetArchivePath = Join-Path $backupRoot $newArchiveName
        $stagingDirectory = Join-Path $localStateRoot ".staging_$timestamp"

        try {
            New-Item -ItemType Directory -Path $stagingDirectory -Force | Out-Null

            $robocopyArgs = @(
                $projectRoot,
                $stagingDirectory,
                '/E',
                '/NFL',
                '/NDL',
                '/NJH',
                '/NJS',
                '/NC',
                '/NS',
                '/NP',
                '/XD'
            ) + $excludedDirectoryNames

            & robocopy @robocopyArgs | Out-Null
            if ($LASTEXITCODE -ge 8) {
                throw "Robocopy failed with exit code $LASTEXITCODE"
            }

            try {
                $runningContainer = & docker ps --filter 'name=^kpi-system-postgres$' --filter 'status=running' --format '{{.Names}}' 2>$null
                if ($runningContainer -eq 'kpi-system-postgres') {
                    $dbBackupDir = Join-Path $stagingDirectory '_backup_db'
                    New-Item -ItemType Directory -Path $dbBackupDir -Force | Out-Null
                    $dumpPath = Join-Path $dbBackupDir 'kpi_system_dump.sql'
                    & docker exec kpi-system-postgres pg_dump -U kpi_user -d kpi_system --clean --if-exists | Set-Content -Path $dumpPath -Encoding UTF8
                }
            }
            catch {
            }

            if (Test-Path $localArchivePath) {
                Remove-Item -Path $localArchivePath -Force
            }

            [System.IO.Compression.ZipFile]::CreateFromDirectory(
                $stagingDirectory,
                $localArchivePath,
                [System.IO.Compression.CompressionLevel]::Optimal,
                $false
            )

            if ((Test-Path $localArchivePath) -and ((Get-Item $localArchivePath).Length -gt 0)) {
                if ($backupRoot -ne $localStateRoot) {
                    Copy-Item -Path $localArchivePath -Destination $targetArchivePath -Force
                }

                if ((Test-Path $targetArchivePath) -and ((Get-Item $targetArchivePath).Length -gt 0)) {
                    Get-ChildItem -Path $backupRoot -Filter 'kpi-system_*.zip' -File |
                        Sort-Object -Property LastWriteTimeUtc -Descending |
                        Select-Object -Skip $maxRetainedArchives |
                        Where-Object { $_.FullName -ne $targetArchivePath } |
                        Remove-Item -Force
                    Get-ChildItem -Path $localStateRoot -Filter 'kpi-system_*.zip' -File |
                        Sort-Object -Property LastWriteTimeUtc -Descending |
                        Select-Object -Skip $maxRetainedArchives |
                        Where-Object { $_.FullName -ne $localArchivePath } |
                        Remove-Item -Force
                    Set-Content -Path $counterPath -Value '0' -NoNewline
                }
            }
        }
        finally {
            if (Test-Path $stagingDirectory) {
                Remove-Item -Path $stagingDirectory -Recurse -Force -ErrorAction SilentlyContinue
            }
        }
    }
    else {
        Set-Content -Path $counterPath -Value $nextCount.ToString() -NoNewline
    }
}
catch {
}

if (-not $Force) {
    Write-Output '{"decision":"stop"}'
}
