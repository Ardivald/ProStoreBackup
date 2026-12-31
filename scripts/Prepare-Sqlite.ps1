# Подготовка официального SQLite CLI (x64) для дистрибутива ProStoreBackup.
# Контрольная сумма получена из архива, сверенного по SHA3-256 на сайте SQLite.
$ErrorActionPreference = 'Stop'
$dist = Join-Path (Split-Path -Parent $PSScriptRoot) 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
$expected = '12FCFACBA589EC810D824688074C7B5065E0F117378FC5A50A3816A9DC158B18'
$target = Join-Path $dist 'sqlite3.exe'
if ((Test-Path -LiteralPath $target) -and (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -eq $expected) {
    Write-Host "SQLite CLI уже проверен: $target"
    return
}
$zip = Join-Path $dist ('sqlite-tools-' + [Guid]::NewGuid().ToString('N') + '.zip')
$temp = Join-Path $dist ('sqlite-' + [Guid]::NewGuid().ToString('N') + '.tmp')
try {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest -UseBasicParsing -Uri 'https://sqlite.org/2026/sqlite-tools-win-x64-3550000.zip' -OutFile $zip
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        $entry = @($archive.Entries | Where-Object { $_.Name -eq 'sqlite3.exe' })
        if ($entry.Count -ne 1 -or $entry[0].Length -gt 10000000) { throw 'Неожиданное содержимое архива SQLite.' }
        $from = $entry[0].Open()
        try {
            $to = [IO.File]::Create($temp)
            try { $from.CopyTo($to) } finally { $to.Dispose() }
        } finally { $from.Dispose() }
    } finally { $archive.Dispose() }
    if ((Get-FileHash -LiteralPath $temp -Algorithm SHA256).Hash -ne $expected) { throw 'Не совпала контрольная сумма sqlite3.exe.' }
    Move-Item -LiteralPath $temp -Destination $target -Force
    Write-Host "SQLite CLI подготовлен: $target"
} finally {
    # Удаляем только конкретные временные файлы текущего запуска.
    foreach ($path in @($zip,$temp)) { if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Force } }
}
